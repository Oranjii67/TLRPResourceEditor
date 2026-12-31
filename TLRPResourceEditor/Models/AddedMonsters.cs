using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>A monster as it appears on a map: model, enemy group and behaviour, taken from one of the game's own rows.</summary>
    public class FieldMonster
    {
        internal byte[] Row;
        public int Group { get; internal set; }
        public string Model { get; internal set; }
        internal string[] Behaviour; // spawn, roam, action, trigger
        public string Name { get; internal set; }
        public string SeenOn { get; internal set; }
        public string Display => $"{Name}  [{Group}]";
        /// <summary>Face and model of the group's first unit.</summary>
        public int Look
        {
            get
            {
                var g = Group / 5;
                return Group >= 0 && g < MonsterFormation.MonsterFormations.Count ? MonsterFormation.MonsterFormations[g].Look : -1;
            }
        }
        public string SearchText { get; internal set; }
        public override string ToString() => Display;
    }

    /// <summary>A monster added to an area.</summary>
    public class AddedMonster
    {
        public FieldMonster Monster { get; internal set; }
        public int Look => Monster.Look;
        public int Id { get; internal set; }
        internal Spot Place;
        /// <summary>Story progress from which it appears (0 = always).</summary>
        public int Progress { get; internal set; }
        /// <summary>Chance in % to be there when the area is entered.</summary>
        public int Chance { get; internal set; }
        /// <summary>Seconds until it comes back after a battle.</summary>
        public int Respawn { get; internal set; }
        public string Display => $"{Monster.Name}  ({Chance}%{(Progress > 0 ? ", from progress " + Progress : "")}, back after {Respawn} s)";
        public override string ToString() => Display;
    }

    /// <summary>A monster that can appear at one of the game's own markers.</summary>
    public class SpotMonster
    {
        internal int Row;
        internal FieldMonster Original;
        public int MarkerId { get; internal set; }
        public FieldMonster Monster { get; internal set; }
        /// <summary>The condition in words.</summary>
        public string When { get; internal set; }
        /// <summary>Spawns under rare, quest or story rules.</summary>
        public bool IsSpecial { get; internal set; }
        public bool IsChanged => Monster.Group != Original.Group || Monster.Model != Original.Model;
        public int Look => Monster.Look;
        public string Title => Monster.Display + (IsSpecial ? "  - rare or quest" : "") + (IsChanged ? $"  (was {Original.Name})" : "");
        public override string ToString() => Title;
    }

    /// <summary>One area (level) of a map.</summary>
    public class FieldArea
    {
        public FieldMap Map { get; internal set; }
        public string Level { get; internal set; }
        public string Name { get; internal set; }
        public List<AddedMonster> Added { get; } = new List<AddedMonster>();
        /// <summary>What the game itself puts at its markers, in the order in which it checks them.</summary>
        public List<SpotMonster> Spots { get; } = new List<SpotMonster>();
        internal string File => Path.Combine(Files.CookedPCPath, "MAP", "FIELD", Level.Substring(0, 3), Level + ".tlr");
        internal int ChangeCount => Added.Count + Spots.Count(s => s.IsChanged);
        public override string ToString() => Name + (ChangeCount > 0 ? $"  ({ChangeCount} changed)" : "");
    }

    public class FieldMap
    {
        public string Name { get; internal set; }
        internal string File;
        public List<FieldArea> Areas { get; } = new List<FieldArea>();
        public override string ToString() => Name + (Areas.Any(a => a.ChangeCount > 0) ? $"  ({Areas.Sum(a => a.ChangeCount)} changed)" : "");
    }

    /// <summary>
    /// Adds roaming monsters to maps. winmm.dll only changes battle tables, so this writes the game's map files:
    /// a marker in the level (LevelPackage) and a row in the map's monster list (EnemySet). The originals are kept as "*.backup".
    /// Added markers use the ids 163-193, which no level of the game uses; that is also how they are recognised again.
    /// </summary>
    internal static class AddedMonsters
    {
        public const int FirstId = 163, LastId = 193;
        private const int OArea = 0, OCondition = 4, OId = 8, OModel = 12, OGroup = 16, OName = 20, OBehaviour = 40, OSize = 61, ORespawn = 66;
        private static readonly int[] StateColumns = { 32, 33, 34, 35, 36, 37, 38, 58, 59, 60, 68 };
        private static readonly byte[] StateDefaults = { 1, 1, 1, 0, 1, 0, 0, 0, 0, 0, 0 };

        public static List<FieldMap> Maps { get; private set; } = new List<FieldMap>();
        /// <summary>Every monster the game itself puts on a map.</summary>
        public static List<FieldMonster> Monsters { get; private set; } = new List<FieldMonster>();
        /// <summary>Files that could not be read.</summary>
        public static List<string> Problems { get; } = new List<string>();

        private static string BackupOf(string file) => file + ".backup";
        private static byte[] Original(string file) => File.ReadAllBytes(File.Exists(BackupOf(file)) ? BackupOf(file) : file);
        private static bool IsAdded(byte[] row) => BitConverter.ToInt32(row, OId) >= FirstId && BitConverter.ToInt32(row, OId) <= LastId;

        private static string[] NormalLike(string[] behaviour)
        {
            var lift = behaviour[1].Contains("Lift") ? "_Lift_0" : "_0"; // flying monsters
            return new[] { "Spawn_Basic_0", "Roam_Basic" + lift, "Action_Basic" + lift, "Trigger_Basic" + lift };
        }

        private static bool IsNormal(string[] behaviour) => behaviour.All(b => b.Contains("_Basic_"));

        public static void Load()
        {
            Problems.Clear();
            var names = new Dictionary<int, string>();
            foreach (var f in MonsterFormation.MonsterFormations) names[f.Id] = f.Name;
            var maps = new List<FieldMap>();
            var monsters = new Dictionary<string, FieldMonster>();
            MiniMaps.Load();
            foreach (var file in Files.MapFiles)
            {
                try
                {
                    var set = new EnemySet(File.ReadAllBytes(file.MapFile));
                    var original = new EnemySet(Original(file.MapFile));
                    var number = -1;
                    var map = new FieldMap { Name = file.MapName, File = file.MapFile };
                    foreach (var row in set.Rows)
                    {
                        var level = set.Text(BitConverter.ToInt32(row, OArea));
                        var area = map.Areas.FirstOrDefault(a => a.Level == level);
                        if (area == null) map.Areas.Add(area = new FieldArea { Map = map, Level = level, Name = MiniMaps.NameOf(level) });
                        var m = Read(set, row, names, file.MapName);
                        if (!IsAdded(row))
                        {
                            number++;
                            var first = Read(original, original.Rows[number], names, file.MapName);
                            area.Spots.Add(new SpotMonster
                            {
                                Row = number, MarkerId = BitConverter.ToInt32(row, OId), Monster = m, Original = first, IsSpecial = !IsNormal(first.Behaviour),
                                When = Describe(set.Conditions, BitConverter.ToInt32(row, OCondition), 0),
                            });
                            m = first; // the list of monsters is made from the unchanged game
                            FieldMonster known;
                            var key = m.Group + m.Model;
                            if (!monsters.TryGetValue(key, out known)) monsters[key] = m;
                            else
                            {
                                if (!known.SeenOn.Contains(file.MapName)) known.SeenOn += ", " + file.MapName;
                                if (!IsNormal(known.Behaviour) && IsNormal(m.Behaviour)) { known.Row = m.Row; known.Behaviour = m.Behaviour; }
                            }
                            continue;
                        }
                        int progress, chance;
                        ReadCondition(set.Conditions, BitConverter.ToInt32(row, OCondition), out progress, out chance);
                        area.Added.Add(new AddedMonster { Monster = m, Id = BitConverter.ToInt32(row, OId), Progress = progress, Chance = chance, Respawn = BitConverter.ToUInt16(row, ORespawn) });
                    }
                    map.Areas.Sort((a, b) => string.CompareOrdinal(a.Level, b.Level));
                    var doubles = map.Areas.GroupBy(a => a.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                    foreach (var area in map.Areas)
                    {
                        var code = area.Level.Split('_')[1];
                        if (area.Name == null) area.Name = map.Areas.Count == 1 ? "Whole map" : "Area " + code;
                        else if (doubles.Contains(area.Name)) area.Name += $" ({code})";
                    }
                    foreach (var area in map.Areas.Where(a => a.Added.Count > 0))
                    {
                        var markers = new LevelPackage(File.ReadAllBytes(area.File)).Markers;
                        area.Added.RemoveAll(a => !markers.TryGetValue(a.Id, out a.Place));
                    }
                    maps.Add(map);
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is IndexOutOfRangeException)
                {
                    Problems.Add($"{file.MapName}: {e.Message}");
                }
            }
            foreach (var m in monsters.Values) m.SearchText = (m.Display + " " + m.SeenOn).ToLower();
            Maps = maps;
            Monsters = monsters.Values.OrderBy(m => m.Name).ThenBy(m => m.Group).ToList();
        }

        private static FieldMonster Read(EnemySet set, byte[] row, Dictionary<int, string> names, string map)
        {
            var group = BitConverter.ToInt32(row, OGroup);
            string name;
            return new FieldMonster
            {
                Row = row,
                Group = group,
                Model = set.Text(BitConverter.ToInt32(row, OModel)),
                Behaviour = Enumerable.Range(0, 4).Select(i => set.Text(BitConverter.ToInt32(row, OBehaviour + 4 * i))).ToArray(),
                Name = names.TryGetValue(group, out name) && !string.IsNullOrEmpty(name) ? name : "Enemy group " + group,
                SeenOn = map,
            };
        }

        /// <summary>The level as the game shipped it.</summary>
        public static LevelPackage OpenLevel(FieldArea area) => new LevelPackage(Original(area.File));

        public static int FreeId(FieldArea area) => Enumerable.Range(FirstId, LastId - FirstId + 1).FirstOrDefault(i => area.Added.All(a => a.Id != i));

        /// <summary>Writes the files of a map. Everything is built and read back before the first file is touched.</summary>
        public static void Save(FieldMap map)
        {
            var output = new Dictionary<string, byte[]>();
            foreach (var area in map.Areas)
            {
                if (area.Added.Count == 0)
                {
                    if (File.Exists(BackupOf(area.File))) output[area.File] = Original(area.File);
                    continue;
                }
                var level = OpenLevel(area);
                var bytes = level.WithMarkers(area.Added.Select(a => new KeyValuePair<int, Spot>(a.Id, a.Place)));
                var check = new LevelPackage(bytes);
                if (check.Markers.Count != level.Markers.Count + area.Added.Count || check.PathPoints.Count != level.PathPoints.Count || area.Added.Any(a => check.Markers[a.Id].DistanceTo(a.Place) > 0.01))
                    throw new InvalidDataException($"{area.Level} could not be rebuilt safely, so nothing was saved.");
                output[area.File] = bytes;
            }
            var list = BuildList(map);
            var again = new EnemySet(list);
            if (again.Rows.Count(IsAdded) != map.Areas.Sum(a => a.Added.Count) || again.Rows.Count(r => !IsAdded(r)) != map.Areas.Sum(a => a.Spots.Count))
                throw new InvalidDataException("The monster list could not be rebuilt safely, so nothing was saved.");
            output[map.File] = list;

            foreach (var o in output)
            {
                if (File.ReadAllBytes(o.Key).SequenceEqual(o.Value)) continue; // nothing new in this file
                if (!File.Exists(BackupOf(o.Key))) File.Copy(o.Key, BackupOf(o.Key));
                var attributes = File.GetAttributes(o.Key);
                if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(o.Key, attributes & ~FileAttributes.ReadOnly);
                File.WriteAllBytes(o.Key, o.Value);
            }
        }

        /// <summary>The original list with the changed spots, plus the current additions.</summary>
        private static byte[] BuildList(FieldMap map)
        {
            var now = new EnemySet(File.ReadAllBytes(map.File));
            var original = new EnemySet(Original(map.File));
            var rows = original.Rows.Select(r => (byte[])r.Clone()).ToList();
            var texts = now.Texts.Take(original.Texts.Length).ToList();
            var conditions = now.Conditions.Take(original.Conditions.Length).ToList();
            var known = new Dictionary<string, int>();
            foreach (var r in original.Rows)
                foreach (var o in new[] { OArea, OModel, OBehaviour, OBehaviour + 4, OBehaviour + 8, OBehaviour + 12 })
                    known[original.Text(BitConverter.ToInt32(r, o))] = BitConverter.ToInt32(r, o);
            Func<string, int> text = s =>
            {
                int at;
                if (known.TryGetValue(s, out at)) return at;
                known[s] = at = texts.Count;
                texts.AddRange(Encoding.ASCII.GetBytes(s + "\0"));
                return at;
            };
            foreach (var spot in map.Areas.SelectMany(a => a.Spots).Where(s => s.IsChanged))
            {
                var row = rows[spot.Row];
                var m = spot.Monster;
                Set(row, OModel, text(m.Model));
                Set(row, OGroup, m.Group);
                Array.Copy(m.Row, OName, row, OName, 4);
                row[OSize] = m.Row[OSize];
                if (spot.IsSpecial) continue; // keeps its own rules
                var behaviour = IsNormal(m.Behaviour) ? m.Behaviour : NormalLike(m.Behaviour);
                for (var i = 0; i < 4; i++) Set(row, OBehaviour + 4 * i, text(behaviour[i]));
            }
            foreach (var area in map.Areas)
                foreach (var a in area.Added)
                {
                    var row = (byte[])a.Monster.Row.Clone();
                    var behaviour = a.Monster.Behaviour;
                    if (!IsNormal(behaviour))
                    {
                        // rare, quest and special monsters depend on flags and scripted paths: give them the normal behaviour
                        behaviour = NormalLike(behaviour);
                        for (var i = 0; i < StateColumns.Length; i++) row[StateColumns[i]] = StateDefaults[i];
                    }
                    Set(row, OArea, text(area.Level));
                    Set(row, OId, a.Id);
                    Set(row, OModel, text(a.Monster.Model));
                    Set(row, OGroup, a.Monster.Group);
                    for (var i = 0; i < 4; i++) Set(row, OBehaviour + 4 * i, text(behaviour[i]));
                    BitConverter.GetBytes((ushort)a.Respawn).CopyTo(row, ORespawn);
                    Set(row, OCondition, conditions.Count);
                    conditions.AddRange(Condition(a));
                    rows.Add(row);
                }
            while (texts.Count % 16 != 0) texts.Add(0);
            return now.Build(rows, texts.ToArray(), conditions.ToArray());
        }

        private static void Set(byte[] data, int position, int value) => BitConverter.GetBytes(value).CopyTo(data, position);

        // ---- conditions: a tree of 8-byte nodes {operation, left, right, kind, value}; 7 and, 4 >=, 5 <, 9 variable, 10 number ----
        // variable kind 0, number 0 = story progress; kind 6, numbers 136-138 = random 0-99, drawn when the map is entered
        private static IEnumerable<byte> Node(int op, int left, int right, int kind, int value) =>
            new[] { (byte)op, (byte)left, (byte)right, (byte)kind }.Concat(BitConverter.GetBytes(value));

        private static List<byte> Condition(AddedMonster a)
        {
            var b = new List<byte>();
            if (a.Chance < 100) b.AddRange(Node(7, 1, 4, 0, 0));
            var n = b.Count / 8;
            b.AddRange(Node(4, n + 1, n + 2, 0, 0));
            b.AddRange(Node(9, 0, 0, 0, 0));
            b.AddRange(Node(10, 0, 0, 0, a.Progress));
            if (a.Chance < 100)
            {
                b.AddRange(Node(5, 5, 6, 0, 0));
                b.AddRange(Node(9, 0, 0, 6, 136 + a.Id % 3));
                b.AddRange(Node(10, 0, 0, 0, a.Chance));
            }
            return b;
        }

        /// <summary>A condition in words, e.g. "from story progress 1300, roll B under 70".</summary>
        private static string Describe(byte[] c, int o, int node)
        {
            var at = o + 8 * node;
            int op = c[at], left = c[at + 1], right = c[at + 2];
            if (op == 7) return Describe(c, o, left) + ", " + Describe(c, o, right);
            if (op == 8) return "(" + Describe(c, o, left) + " or " + Describe(c, o, right) + ")";
            int kind = c[o + 8 * left + 3], number = BitConverter.ToInt32(c, o + 8 * left + 4), value = BitConverter.ToInt32(c, o + 8 * right + 4);
            if (kind == 0 && number == 0)
                return op == 4 ? (value <= 0 ? "always" : "from story progress " + value) : op == 5 ? "until story progress " + value : op == 3 ? "after story progress " + value : op == 6 ? "up to story progress " + value : "at story progress " + value;
            if (number >= 136 && number <= 138)
            {
                var roll = "roll " + (char)('A' + number - 136);
                return op == 5 ? $"{roll} under {value}" : op == 6 ? $"{roll} up to {value}" : op == 3 ? $"{roll} over {value}" : op == 4 ? $"{roll} {value} or more" : $"{roll} is {value}";
            }
            if (op == 1 && value <= 1) return $"flag {number} {(value == 1 ? "on" : "off")}";
            return $"flag {number} {(op == 1 ? "is" : op == 3 ? "over" : op == 4 ? "at least" : op == 5 ? "under" : "up to")} {value}";
        }

        private static void ReadCondition(byte[] c, int o, out int progress, out int chance)
        {
            var both = c[o] == 7;
            progress = BitConverter.ToInt32(c, o + (both ? 24 : 16) + 4);
            chance = both ? BitConverter.ToInt32(c, o + 48 + 4) : 100;
        }
    }
}
