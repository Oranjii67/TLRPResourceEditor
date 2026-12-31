using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor
{
    /// <summary>
    /// Expanded mass BR import/export for enemy unions (P4), as CSV so it can be edited in Excel.
    /// One line per unit (or per union with unit = "all"):
    ///   union, unit, monster, br_min, br_max, br2_from_player_br, br2_min, br2_max,
    ///   br3_from_player_br, br3_min, br3_max, bonus_min, bonus_max, max_br
    /// union = id shown in the Enemies list (0, 5, 10, ...); unit = 1-5 or "all".
    /// Value cells: blank = unchanged, "N" = set, "+N"/"-N" = relative to the current value. Range 0-255.
    /// The old *.br.py format (one range for all three) is still handled by MassImportParser.
    /// </summary>
    internal static class MassBrCsv
    {
        private static readonly string[] Columns =
        {
            "union", "unit", "monster", "br_min", "br_max", "br2_from_player_br", "br2_min", "br2_max",
            "br3_from_player_br", "br3_min", "br3_max", "bonus_min", "bonus_max", "max_br"
        };

        private static readonly Dictionary<string, Func<MonsterFormation, int>> Getters = new Dictionary<string, Func<MonsterFormation, int>>
        {
            { "br_min", u => u.BRMin1 }, { "br_max", u => u.BRMax1 },
            { "br2_from_player_br", u => u.BR2PlayerBR }, { "br2_min", u => u.BRMin2 }, { "br2_max", u => u.BRMax2 },
            { "br3_from_player_br", u => u.BR3PlayerBR }, { "br3_min", u => u.BRMin3 }, { "br3_max", u => u.BRMax3 },
            { "bonus_min", u => u.BRAddLevelMin }, { "bonus_max", u => u.BRAddLevelMax }, { "max_br", u => u.BRMaxLevel },
        };

        private static readonly Dictionary<string, Action<MonsterFormation, int>> Setters = new Dictionary<string, Action<MonsterFormation, int>>
        {
            { "br_min", (u, v) => u.BRMin1 = v }, { "br_max", (u, v) => u.BRMax1 = v },
            { "br2_from_player_br", (u, v) => u.BR2PlayerBR = v }, { "br2_min", (u, v) => u.BRMin2 = v }, { "br2_max", (u, v) => u.BRMax2 = v },
            { "br3_from_player_br", (u, v) => u.BR3PlayerBR = v }, { "br3_min", (u, v) => u.BRMin3 = v }, { "br3_max", (u, v) => u.BRMax3 = v },
            { "bonus_min", (u, v) => u.BRAddLevelMin = v }, { "bonus_max", (u, v) => u.BRAddLevelMax = v }, { "max_br", (u, v) => u.BRMaxLevel = v },
        };

        /// <summary>Writes every enemy union unit with its current values (including mod edits).</summary>
        public static int ExportTemplate(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Columns));
            var count = 0;
            foreach (var union in MonsterFormation.MonsterFormations)
            {
                foreach (var unit in union.SubFormations)
                {
                    var values = Columns.Skip(3).Select(c => Getters[c](unit).ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine(string.Join(",", new[] { union.Id.ToString(), (unit.Id % 5 + 1).ToString(), Csv(unit.Name) }.Concat(values)));
                    count++;
                }
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            return count;
        }

        public class Result
        {
            public int Lines;
            public int UnitsChanged;
            public List<string> Errors = new List<string>();
        }

        public static Result Import(string path)
        {
            var result = new Result();
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0)
            {
                result.Errors.Add("The file is empty.");
                return result;
            }

            // Header decides which columns are present (any order; unknown columns ignored).
            var header = SplitCsv(lines[0]).Select(h => h.Trim().ToLowerInvariant()).ToList();
            int unionCol = header.IndexOf("union"), unitCol = header.IndexOf("unit");
            if (unionCol < 0)
            {
                result.Errors.Add("Line 1: the header must contain a 'union' column (and usually 'unit', 'br_min', ...).");
                return result;
            }
            var valueCols = header.Select((name, idx) => new { name, idx }).Where(c => Setters.ContainsKey(c.name)).ToList();

            for (var n = 1; n < lines.Length; n++)
            {
                var line = lines[n];
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                    continue;
                var cells = SplitCsv(line);
                string Cell(int i) => i >= 0 && i < cells.Count ? cells[i].Trim() : "";
                var where = $"Line {n + 1}";

                int unionId;
                if (!int.TryParse(Cell(unionCol), out unionId) || unionId < 0 || unionId % 5 != 0 || unionId / 5 >= MonsterFormation.MonsterFormations.Count)
                {
                    result.Errors.Add($"{where}: '{Cell(unionCol)}' is not a union id from the Enemies list (0, 5, 10, ...).");
                    continue;
                }
                var union = MonsterFormation.MonsterFormations[unionId / 5];

                List<MonsterFormation> targets;
                var unitText = Cell(unitCol).ToLowerInvariant();
                if (unitText == "" || unitText == "all" || unitText == "*")
                    targets = union.SubFormations.ToList();
                else
                {
                    int slot;
                    if (!int.TryParse(unitText, out slot) || slot < 1 || slot > 5)
                    {
                        result.Errors.Add($"{where}: unit must be 1-5 or 'all', not '{Cell(unitCol)}'.");
                        continue;
                    }
                    targets = union.SubFormations.Where(u => u.Id % 5 == slot - 1).ToList();
                    if (targets.Count == 0)
                    {
                        result.Errors.Add($"{where}: union {unionId} has no unit {slot}.");
                        continue;
                    }
                }

                // Validate the whole line first, then apply.
                var edits = new List<Tuple<string, string>>();
                var bad = false;
                foreach (var c in valueCols)
                {
                    var text = Cell(c.idx);
                    if (text == "")
                        continue;
                    int dummy;
                    if (!int.TryParse(text.TrimStart('+'), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out dummy))
                    {
                        result.Errors.Add($"{where}: {c.name} = '{text}' is not a number (use N, +N or -N, or leave it blank).");
                        bad = true;
                    }
                    edits.Add(Tuple.Create(c.name, text));
                }
                if (bad || edits.Count == 0)
                    continue;

                foreach (var unit in targets)
                {
                    foreach (var e in edits)
                    {
                        var relative = e.Item2.StartsWith("+") || e.Item2.StartsWith("-");
                        var number = int.Parse(e.Item2.TrimStart('+'), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                        var value = relative ? Getters[e.Item1](unit) + number : number;
                        value = value < 0 ? 0 : (value > 255 ? 255 : value);
                        if (Getters[e.Item1](unit) != value)
                            Setters[e.Item1](unit, value);
                    }
                    result.UnitsChanged++;
                }
                result.Lines++;
            }
            return result;
        }

        private static List<string> SplitCsv(string line)
        {
            var cells = new List<string>();
            var sb = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var ch = line[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (ch == '"') quoted = false;
                    else sb.Append(ch);
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',' || ch == ';' || ch == '\t') { cells.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            cells.Add(sb.ToString());
            return cells;
        }

        private static string Csv(string s)
        {
            s = s ?? "";
            return s.IndexOfAny(new[] { ',', '"', ';' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }
}
