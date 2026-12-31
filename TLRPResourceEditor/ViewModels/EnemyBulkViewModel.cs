using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>One number of one enemy or unit.</summary>
    internal class BulkValue
    {
        public TableType Table;
        public int Offset, Length;
        public Func<int> Get;
        public Action<int> Set;
        public bool IsLimit; // Max BR: changed along, but not shown as a value
    }

    /// <summary>A line of the "Change many" page.</summary>
    public class BulkStat : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private int _way, low, high;
        private bool any;
        private double _value = 1;

        public string Name { get; internal set; }
        public string Hint { get; internal set; }
        internal int Min, Max;
        internal Action Touched;

        public string[] Ways { get; } = { "no change", "multiply by", "add", "set to" };
        public int Way
        {
            get { return _way; }
            set
            {
                if (value < 0 || value == _way) return;
                _way = value;
                _value = value == 1 ? 1.5 : value == 2 ? 10 : value == 3 ? low : 1;
                Notify("Way", "Value", "Step", "IsUsed", "After");
                Touched?.Invoke();
            }
        }
        /// <summary>The number to multiply by, add (can be below 0) or set.</summary>
        public double Value
        {
            get { return _value; }
            set
            {
                if (value == _value) return;
                _value = value;
                Notify("Value", "After");
            }
        }
        public double Step => _way == 1 ? 0.1 : 1;
        public bool IsUsed => _way > 0;

        public string Now => Text(low, high);
        public string After => IsUsed ? Text(Change(low), Change(high)) : "";
        private string Text(int a, int b) => !any ? "" : a == b ? a.ToString("N0") : $"{a:N0} \u2013 {b:N0}";

        internal int Change(int v)
        {
            var r = _way == 1 ? v * _value : _way == 2 ? v + _value : _way == 3 ? _value : v;
            return (int)Math.Max(Min, Math.Min(Max, Math.Round(r, MidpointRounding.AwayFromZero)));
        }

        internal void Show(List<int> values)
        {
            any = values.Count > 0;
            low = any ? values.Min() : 0;
            high = any ? values.Max() : 0;
            Notify("Now", "After");
        }
    }

    /// <summary>Changes the stats of a whole group, of every enemy of a name, or of all enemies in the list.</summary>
    public class EnemyBulkViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private class Field
        {
            public int Offset, Length;
            public Func<Monster, int> Get;
            public Action<Monster, int> Set;
        }

        private static Field F(int offset, int length, Func<Monster, int> get, Action<Monster, int> set) => new Field { Offset = offset, Length = length, Get = get, Set = set };

        private readonly EnemyBrowserViewModel browser;
        private readonly BulkStat rank;
        private readonly Dictionary<BulkStat, Field[]> fields = new Dictionary<BulkStat, Field[]>();
        private List<KeyValuePair<BulkValue, int>> undo = new List<KeyValuePair<BulkValue, int>>();
        private int scope;

        public EnemyBulkViewModel(EnemyBrowserViewModel browser)
        {
            this.browser = browser;
            rank = Add("Battle rank (BR)", "All BR ranges of the units and their Max BR. The bonus BR stays.", 1, 255);
            Add("HP", "At the base rank; the game adds more with the BR.", 1, 9999999, F(12, 4, m => m.HPBase, (m, v) => m.HPBase = v));
            Add("AP", "", 0, 999999, F(16, 4, m => m.APBase, (m, v) => m.APBase = v));
            Add("AP per turn", "", 0, 255, F(20, 1, m => m.APCharge, (m, v) => m.APCharge = v));
            Add("Strength", "", 1, 255, F(21, 1, m => m.StrBase, (m, v) => m.StrBase = v));
            Add("Intellect", "", 1, 255, F(22, 1, m => m.IntBase, (m, v) => m.IntBase = v));
            Add("Speed", "", 1, 255, F(23, 1, m => m.SpdBase, (m, v) => m.SpdBase = v));
            Add("Unique", "", 1, 255, F(26, 1, m => m.UniqueBase, (m, v) => m.UniqueBase = v));
            Add("Tension", "", 1, 255, F(27, 1, m => m.TensionBase, (m, v) => m.TensionBase = v));
            Add("All nine defenses", "Slash, bludgeon, maul, pierce, flame, thunder, frost, acid, venom: 0-100 each.", 0, 100,
                F(92, 1, m => m.SlashDefense, (m, v) => m.SlashDefense = v), F(93, 1, m => m.BludgeonDefense, (m, v) => m.BludgeonDefense = v),
                F(94, 1, m => m.MaulDefense, (m, v) => m.MaulDefense = v), F(95, 1, m => m.PierceDefense, (m, v) => m.PierceDefense = v),
                F(96, 1, m => m.FlameDefense, (m, v) => m.FlameDefense = v), F(97, 1, m => m.ThunderDefense, (m, v) => m.ThunderDefense = v),
                F(98, 1, m => m.FrostDefense, (m, v) => m.FrostDefense = v), F(99, 1, m => m.AcidDefense, (m, v) => m.AcidDefense = v),
                F(100, 1, m => m.VenomDefense, (m, v) => m.VenomDefense = v));
            Add("Gold dropped", "", 0, 65535, F(140, 2, m => m.GoldDrop, (m, v) => m.GoldDrop = v));

            Apply = new RelayCommand(p => ChangeAll(), p => Stats.Any(s => s.IsUsed) && browser.Group != null);
            Undo = new RelayCommand(p => TakeBack(), p => undo.Count > 0);
            Reset = new RelayCommand(p => PutBack(), p => browser.Group != null);
            browser.Changed += () => { Result = ""; Refresh(); };
        }

        private BulkStat Add(string name, string hint, int min, int max, params Field[] of)
        {
            var s = new BulkStat { Name = name, Hint = hint == "" ? null : hint, Min = min, Max = max, Touched = () => { Result = ""; Notify("Result"); } };
            fields[s] = of;
            Stats.Add(s);
            return s;
        }

        public List<BulkStat> Stats { get; } = new List<BulkStat>();
        public ICommand Apply { get; }
        public ICommand Undo { get; }
        public ICommand Reset { get; }
        public string Result { get; private set; } = "";

        // ---- which enemies ----
        public bool IsGroup { get { return scope == 0; } set { if (value) Pick(0); } }
        public bool IsKind { get { return scope == 1; } set { if (value) Pick(1); } }
        public bool IsList { get { return scope == 2; } set { if (value) Pick(2); } }
        private void Pick(int n)
        {
            if (scope == n) return;
            scope = n;
            Result = "";
            Refresh();
        }

        public string GroupText => browser.Group == null ? "This group" : $"This group only: {browser.Group.Title}";
        public string KindText => browser.Kind == null ? "This enemy everywhere" : $"Every {browser.Kind.Name}: {browser.Kind.CountText}";
        public string ListText => string.IsNullOrWhiteSpace(browser.Filter) ? $"Every enemy in the game: {browser.Kinds.Count} enemies" : $"Every enemy found by the search on the left: {browser.Kinds.Count}";
        public string ApplyText
        {
            get
            {
                var n = Groups().Count;
                return n == 1 ? "Change this group" : $"Change {n:N0} groups";
            }
        }
        /// <summary>Stats belong to an enemy entry that several groups can share.</summary>
        public string Note { get; private set; } = "";

        private List<MonsterFormation> Units()
        {
            if (browser.Group == null) return new List<MonsterFormation>();
            var units = scope == 0 ? browser.Group.Group.SubFormations.Where(u => u.Monster != null) : scope == 1 ? browser.Kind.Units : browser.Kinds.SelectMany(k => k.Units);
            return units.Distinct().ToList();
        }

        private List<MonsterFormation> Groups()
        {
            if (browser.Group == null) return new List<MonsterFormation>();
            return scope == 0 ? new List<MonsterFormation> { browser.Group.Group } : scope == 1 ? browser.Kind.Groups : browser.Kinds.SelectMany(k => k.Groups).Distinct().ToList();
        }

        private static IEnumerable<BulkValue> RankValues(MonsterFormation u, bool all)
        {
            Func<int, Func<int>, Action<int>, BulkValue> v = (o, get, set) => new BulkValue { Table = TableType.entry_monster_union, Offset = u.Offset + o, Length = 1, Get = get, Set = set };
            yield return v(28, () => u.BRMin1, x => u.BRMin1 = x);
            yield return v(29, () => u.BRMax1, x => u.BRMax1 = x);
            // ranges that are not used are 0; Max BR 0 and 255 = no limit
            if (all || u.BRMax2 > 0)
            {
                yield return v(34, () => u.BRMin2, x => u.BRMin2 = x);
                yield return v(35, () => u.BRMax2, x => u.BRMax2 = x);
            }
            if (all || u.BRMax3 > 0)
            {
                yield return v(40, () => u.BRMin3, x => u.BRMin3 = x);
                yield return v(41, () => u.BRMax3, x => u.BRMax3 = x);
            }
            if (all || u.BRMaxLevel > 0 && u.BRMaxLevel < 255)
            {
                var limit = v(43, () => u.BRMaxLevel, x => u.BRMaxLevel = x);
                limit.IsLimit = true;
                yield return limit;
            }
        }

        private IEnumerable<BulkValue> Values(BulkStat s, List<MonsterFormation> units, bool all = false)
        {
            if (s == rank) return units.SelectMany(u => RankValues(u, all));
            return units.Select(u => u.Monster).Distinct().SelectMany(m => fields[s].Select(f =>
                new BulkValue { Table = TableType.unit_battle_monster, Offset = m.Offset + f.Offset, Length = f.Length, Get = () => f.Get(m), Set = x => f.Set(m, x) }));
        }

        /// <summary>Shows what the picked enemies have now.</summary>
        internal void Refresh()
        {
            var units = Units();
            foreach (var s in Stats) s.Show(Values(s, units).Where(v => !v.IsLimit).Select(v => v.Get()).ToList());

            var enemies = new HashSet<Monster>(units.Select(u => u.Monster));
            var inside = new HashSet<MonsterFormation>(Groups());
            var others = enemies.Count == 0 ? 0 : MonsterFormation.MonsterFormations.Count(g => !inside.Contains(g) && g.SubFormations.Any(u => enemies.Contains(u.Monster)));
            Note = others == 0 ? "" : $"{others} other group{(others == 1 ? " uses" : "s use")} the same enemies: everything except the battle rank changes there too.";
            Notify("IsGroup", "IsKind", "IsList", "GroupText", "KindText", "ListText", "ApplyText", "Note", "Result");
        }

        private void ChangeAll()
        {
            var units = Units();
            var used = Stats.Where(s => s.IsUsed).ToList();
            // everything is worked out first, so that no number is changed twice
            var plan = used.SelectMany(s => Values(s, units).Select(v => new { Value = v, Old = v.Get(), New = s.Change(v.Get()) })).Where(p => p.Old != p.New).ToList();
            undo = plan.Select(p => new KeyValuePair<BulkValue, int>(p.Value, p.Old)).ToList();
            Write(plan.Select(p => new KeyValuePair<BulkValue, int>(p.Value, p.New)));
            var text = string.Join(", ", used.Select(s => s.Name));
            foreach (var s in used) s.Way = 0;
            Result = plan.Count == 0 ? "Nothing to change: the values are the same." : $"Done: {text} ({plan.Count:N0} numbers). Click 'Apply to game' when you are finished.";
            Refresh();
            browser.Refresh();
        }

        private static void Write(IEnumerable<KeyValuePair<BulkValue, int>> values)
        {
            Changesets.Instance.StartBatch(); // one message at the end instead of one per number
            try
            {
                foreach (var v in values) v.Key.Set(v.Value);
            }
            finally
            {
                Changesets.Instance.StopBatch();
            }
        }

        private void TakeBack()
        {
            Write(undo);
            Result = "The last change was taken back.";
            undo = new List<KeyValuePair<BulkValue, int>>();
            Refresh();
            browser.Refresh();
        }

        /// <summary>The numbers from the game file, for the lines of this page.</summary>
        private void PutBack()
        {
            var file = File.ReadAllBytes(Files.BattleFile);
            var units = Units();
            undo = new List<KeyValuePair<BulkValue, int>>();
            var back = new List<KeyValuePair<BulkValue, int>>();
            foreach (var v in Stats.SelectMany(s => Values(s, units, true)).ToList())
            {
                var at = Files.TableOffsets[(int)v.Table] + v.Offset;
                int old = v.Get(), first = v.Length == 1 ? file[at] : v.Length == 2 ? BitConverter.ToUInt16(file, at) : BitConverter.ToInt32(file, at);
                if (old == first) continue;
                undo.Add(new KeyValuePair<BulkValue, int>(v, old));
                back.Add(new KeyValuePair<BulkValue, int>(v, first));
            }
            Write(back);
            // no longer marked as changed if nothing else was changed either
            using (var stream = new MemoryStream(file, false))
            {
                Func<TableType, int, int, bool> same = (table, offset, length) =>
                    Changesets.Instance.ReadTableBytes(stream, table, offset, length).SequenceEqual(new ArraySegment<byte>(file, Files.TableOffsets[(int)table] + offset, length));
                foreach (var m in units.Select(u => u.Monster).Distinct()) m.IsModified = !same(TableType.unit_battle_monster, m.Offset, 208);
                foreach (var g in Groups())
                {
                    foreach (var u in g.SubFormations) u.IsModified = !same(TableType.entry_monster_union, u.Offset + 26, 20);
                    g.IsModified = g.SubFormations.Any(u => u.isModified);
                }
            }
            Result = undo.Count == 0 ? "These numbers already are the original ones." : $"{undo.Count:N0} numbers are back to the original.";
            Refresh();
            browser.Refresh();
        }
    }
}
