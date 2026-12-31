using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Where an enemy group (row of table 123) is used. Roaming monsters: the maps' monster lists. All others: the row's label in the game file,
    /// e.g. QE0060_003_BTL_01 = quest, EV0310_001_BTL = story, "@" = no label. Labels: 5 per row, 8 bytes each (name number, suffix), right before the rows.
    /// </summary>
    internal static class GroupPlaces
    {
        private const int Rows = 2739;
        private static string[] labels = new string[0];
        private static Dictionary<int, string> places = new Dictionary<int, string>();
        private static Dictionary<string, string> maps = new Dictionary<string, string>();

        /// <summary>Raised after the lists were read again.</summary>
        public static event Action Changed;

        /// <summary>Never throws: without places the groups are still listed.</summary>
        public static void Load()
        {
            try { labels = ReadLabels(File.ReadAllBytes(Files.BattleFile)); }
            catch (Exception) { labels = new string[0]; }
            var found = new Dictionary<int, List<KeyValuePair<string, string>>>();
            var names = new Dictionary<string, string>();
            try { MiniMaps.Load(); }
            catch (Exception) { }
            foreach (var file in Files.MapFiles ?? new List<MapFiles>())
            {
                try
                {
                    names[Path.GetFileName(file.MapFile).Substring(0, 3).ToUpperInvariant()] = file.MapName;
                    var set = new EnemySet(File.ReadAllBytes(file.MapFile));
                    foreach (var row in set.Rows)
                    {
                        var group = BitConverter.ToInt32(row, 16);
                        List<KeyValuePair<string, string>> list;
                        if (!found.TryGetValue(group, out list)) found[group] = list = new List<KeyValuePair<string, string>>();
                        var level = set.Text(BitConverter.ToInt32(row, 0));
                        string area = null;
                        try { area = MiniMaps.NameOf(level); }
                        catch (Exception) { }
                        list.Add(new KeyValuePair<string, string>(file.MapName, area));
                    }
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is IndexOutOfRangeException) { }
            }
            maps = names;
            places = found.ToDictionary(f => f.Key, f => string.Join("; ", f.Value.GroupBy(p => p.Key).Select(m =>
            {
                var areas = m.Select(p => p.Value).Where(a => a != null).Distinct().ToList();
                return areas.Count == 0 ? m.Key : m.Key + ": " + string.Join(", ", areas);
            })));
            Changed?.Invoke();
        }

        private static string[] ReadLabels(byte[] d)
        {
            int s = 16 + BitConverter.ToInt32(d, 12), count = BitConverter.ToInt32(d, s + 4), p = BitConverter.ToInt32(d, s + 8);
            var names = new string[count];
            for (var i = 0; i < count; i++)
            {
                var n = BitConverter.ToInt32(d, p);
                names[i] = n > 0 ? Encoding.ASCII.GetString(d, p + 4, n - 1) : "";
                p += 12 + (n > 0 ? n : -2 * n);
            }
            var start = Files.TableOffsets[123] - 8 * 5 * Rows;
            return Enumerable.Range(0, Rows).Select(i => BitConverter.ToInt32(d, start + 40 * i)).Select(n => n >= 0 && n < count ? names[n] : "").ToArray();
        }

        /// <summary>In words, for the group with this id (5 x row).</summary>
        public static string Of(int id)
        {
            string r;
            if (places.TryGetValue(id, out r)) return r;
            var label = id / 5 < labels.Length ? labels[id / 5] : "";
            var code = Regex.Match(label, "^(QE|EV)[0-9]{4}");
            if (code.Success) return (code.Groups[1].Value == "QE" ? "Quest battle " : "Story battle ") + code.Value;
            if (label.StartsWith("DLC")) return "Extra content (DLC)";
            if (label.StartsWith("summons")) return "Summoned in battle";
            if (label.Contains("DBG") || label.StartsWith("WADA")) return "Test group of the developers";
            if (label.Length > 4 && label[3] == '_' && maps.TryGetValue(label.Substring(0, 3), out r)) return r + ", but not placed on the map";
            if (label.StartsWith("uniq_mons") || label.StartsWith("mons_") || label.StartsWith("magic_square")) return "General entry, no place given";
            return "No place given, maybe unused";
        }
    }

    /// <summary>All groups in which an enemy of this name fights.</summary>
    public class EnemyKind
    {
        public string Name { get; private set; }
        public int Look { get; private set; }
        public List<MonsterFormation> Groups { get; } = new List<MonsterFormation>();
        public string CountText => Groups.Count == 1 ? "1 group" : Groups.Count + " groups";
        public string SearchText { get; private set; }
        public override string ToString() => $"{Name} ({CountText})";

        internal IEnumerable<MonsterFormation> Units => Groups.SelectMany(g => g.SubFormations).Where(u => u.Monster != null && u.Monster.Name == Name);

        /// <summary>In the order in which the game lists them.</summary>
        internal static List<EnemyKind> All()
        {
            var r = new List<EnemyKind>();
            var known = new Dictionary<string, EnemyKind>();
            foreach (var g in MonsterFormation.MonsterFormations)
                foreach (var u in g.SubFormations.Where(u => u.Monster != null).GroupBy(u => u.Monster.Name).Select(u => u.First()))
                {
                    EnemyKind k;
                    if (!known.TryGetValue(u.Monster.Name, out k)) r.Add(known[u.Monster.Name] = k = new EnemyKind { Name = u.Monster.Name, Look = u.Monster.Look });
                    k.Groups.Add(g);
                }
            foreach (var k in r) k.SearchText = (k.Name + " " + string.Join(" ", k.Groups.Select(g => GroupPlaces.Of(g.Id)).Distinct())).ToLower();
            return r;
        }
    }
}
