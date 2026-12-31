using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    public enum ArtKind { Combat, Mystic, Item }

    /// <summary>One battle action (table 72 battle_action_data, 164 bytes per row).</summary>
    public class ArtAction
    {
        public int Id { get; set; }
        public string Name { get; set; }
        /// <summary>km_growth_category (+44): 1-7 wield styles, 14-20 mystic schools, 21-26 item types.</summary>
        public int Category { get; set; }
        /// <summary>km_eq_category (+14): -1 any weapon, 0 Sword ... 5 Staff.</summary>
        public int WeaponType { get; set; }

        public string Display => WeaponType >= 0 && WeaponType < StartingArts.WeaponTypeNames.Length
            ? $"{Name} ({StartingArts.WeaponTypeNames[WeaponType]})"
            : Name;

        public override string ToString() => Display;
    }

    /// <summary>
    /// The arts a character starts with. Tables 255 (unit_action_arts, 40-byte rows, 16 slots),
    /// 256 (unit_action_item, 24-byte rows, 8 slots), 257 (unit_action_magic, 24-byte rows, 8 slots):
    ///   +0 km_preset_skill_type (set id), +2/+3 BR min/max, +4 km_check_num (row count, on the first row of a set),
    ///   +6 km_growth_category, +8 action ids (int16, -1 = empty).
    /// A character (table 260) points to one set per kind: +106 combat, +108 mystic, +110 item.
    /// Layout verified against pollyzoid's tabledump; offsets of 72/255/256 found in PLAN_BTL_DT_US.upk.
    /// </summary>
    public static class StartingArts
    {
        public static readonly string[] WeaponTypeNames = { "Sword", "Katana", "Axe", "Mace", "Spear", "Staff" };

        private static readonly Dictionary<int, string> CategoryNames = new Dictionary<int, string>
        {
            { 1, "One-Handed" }, { 2, "Power Grip" }, { 3, "Dual Wield" }, { 4, "Two-Handed" },
            { 5, "Quad Wield" }, { 6, "Dual Power Grip" }, { 7, "Dual Two-Handed" },
            { 14, "Invocations" }, { 15, "Evocations" }, { 16, "Hexes" }, { 17, "Remedies" },
            { 18, "Psionics" }, { 19, "Wards" }, { 20, "Arcana" },
            { 21, "Herbs" }, { 22, "Potions" }, { 23, "Lotions" }, { 24, "Explosives" }, { 25, "Shards" }, { 26, "Traps" },
        };

        /// <summary>Empty placeholder sets shared by most generic characters; editing them is blocked.</summary>
        private static readonly Dictionary<ArtKind, int[]> NullSets = new Dictionary<ArtKind, int[]>
        {
            { ArtKind.Combat, new[] { 0, 1 } }, { ArtKind.Mystic, new[] { 98 } }, { ArtKind.Item, new[] { 165 } },
        };

        private const int ActionCount = 2760;
        private const int ActionRowSize = 164;

        public static List<ArtAction> Actions { get; } = new List<ArtAction>();
        public static Dictionary<int, List<ArtAction>> ActionsByCategory { get; } = new Dictionary<int, List<ArtAction>>();
        public static List<ArtSet> Sets { get; } = new List<ArtSet>();
        public static bool NamesFound { get; private set; }

        public static string CategoryName(int category)
        {
            string name;
            return CategoryNames.TryGetValue(category, out name) ? name : "Category " + category;
        }

        public static TableType TableOf(ArtKind kind) =>
            kind == ArtKind.Combat ? TableType.unit_action_arts : kind == ArtKind.Mystic ? TableType.unit_action_magic : TableType.unit_action_item;

        public static int RowSizeOf(ArtKind kind) => kind == ArtKind.Combat ? 40 : 24;
        public static int RowCountOf(ArtKind kind) => kind == ArtKind.Combat ? 413 : kind == ArtKind.Mystic ? 518 : 456;
        public static int SlotsOf(ArtKind kind) => (RowSizeOf(kind) - 8) / 2;

        public static bool IsNullSet(ArtKind kind, int id) => NullSets[kind].Contains(id);

        public static ArtSet Find(ArtKind kind, int id) => Sets.FirstOrDefault(s => s.Kind == kind && s.Id == id);

        public static string ActionName(int id)
        {
            if (id < 0) return "(empty)";
            return id < Actions.Count ? Actions[id].Display : "Art #" + id;
        }

        public static void LoadData(MemoryStream stream)
        {
            var c = Changesets.Instance;
            var data = stream.ToArray();

            // ---- action names (word table "Actions", found by its dummy label so every language works) ----
            var names = ReadWordTable(data, "Actions");
            NamesFound = names != null;

            Actions.Clear();
            ActionsByCategory.Clear();
            for (var i = 0; i < ActionCount; i++)
            {
                var o = i * ActionRowSize;
                var namen = c.ReadTableInt16(stream, TableType.battle_action_data, o);
                var action = new ArtAction
                {
                    Id = i,
                    Name = names != null && namen >= 0 && namen < names.Count && names[namen].Length > 0 ? names[namen] : "Art #" + i,
                    WeaponType = c.ReadTableInt16(stream, TableType.battle_action_data, o + 14),
                    Category = c.ReadTableInt16(stream, TableType.battle_action_data, o + 44),
                };
                Actions.Add(action);
                List<ArtAction> list;
                if (!ActionsByCategory.TryGetValue(action.Category, out list))
                    ActionsByCategory[action.Category] = list = new List<ArtAction>();
                list.Add(action);
            }

            // ---- art sets ----
            Sets.Clear();
            foreach (ArtKind kind in Enum.GetValues(typeof(ArtKind)))
            {
                var table = TableOf(kind);
                var size = RowSizeOf(kind);
                var slots = SlotsOf(kind);
                ArtSet current = null;
                for (var r = 0; r < RowCountOf(kind); r++)
                {
                    var o = r * size;
                    var setId = c.ReadTableInt16(stream, table, o);
                    var rowCount = c.ReadTableByte(stream, table, o + 4);
                    if (rowCount > 0 || current == null || current.Id != setId)
                    {
                        current = new ArtSet(kind, setId);
                        Sets.Add(current);
                    }
                    var row = new ArtCategoryRow(current, o, c.ReadTableInt16(stream, table, o + 6), slots);
                    for (var s = 0; s < slots; s++)
                        row.Slots[s] = c.ReadTableInt16(stream, table, o + 8 + 2 * s);
                    row.RefreshFilled();
                    current.Rows.Add(row);
                }
            }
        }

        /// <summary>Readable name of a changed byte in tables 255-257, for the CSV export.</summary>
        public static string Describe(ArtKind kind, int tableOffset)
        {
            var size = RowSizeOf(kind);
            var rowOffset = tableOffset - tableOffset % size;
            var row = Sets.Where(s => s.Kind == kind).SelectMany(s => s.Rows).FirstOrDefault(x => x.Offset == rowOffset);
            if (row == null) return null;
            var b = tableOffset % size;
            var field = b >= 8 ? "starting art " + ((b - 8) / 2 + 1) : "byte " + b;
            return $"{kind} art set of {row.Set.UsersText}, {row.CategoryName}: {field}";
        }

        // ---- word tables: entries are int32 length + UTF-16 text, then 0x96 bytes; the first entry is "<label> dummy" ----
        private static readonly Regex Junk = new Regex("[-⃿＠￿]");

        internal static List<string> ReadWordTable(byte[] data, string label)
        {
            var pattern = Encoding.Unicode.GetBytes("＠" + label + " dummy\uE01C"); // not "... dummy help", which is the help-text table
            var hit = IndexOf(data, pattern);
            if (hit < 0) return null;
            var start = -1;
            for (var back = 0; back < 16; back += 2)
            {
                var s = hit - back - 4;
                if (s < 0) break;
                var len = BitConverter.ToInt32(data, s);
                if (len > 0 && len < 400 && s + 4 + len > hit + pattern.Length) { start = s; break; }
            }
            if (start < 0) return null;

            var result = new List<string>();
            var o = start;
            for (var i = 0; i < 8000 && o + 4 < data.Length; i++)
            {
                var len = BitConverter.ToInt32(data, o);
                if (len < 0 || len > 4000 || o + 4 + len > data.Length) break;
                result.Add(Junk.Replace(Encoding.Unicode.GetString(data, o + 4, len), "").Trim('\0', ' '));
                o += len + 0x96;
            }
            return result;
        }

        private static int IndexOf(byte[] data, byte[] pattern)
        {
            for (var i = 0; i <= data.Length - pattern.Length; i++)
            {
                if (data[i] != pattern[0]) continue;
                var ok = true;
                for (var j = 1; j < pattern.Length && ok; j++)
                    ok = data[i + j] == pattern[j];
                if (ok) return i;
            }
            return -1;
        }
    }

    /// <summary>One starting-art set (a group of consecutive rows sharing a set id).</summary>
    public class ArtSet
    {
        public ArtSet(ArtKind kind, int id)
        {
            Kind = kind;
            Id = id;
        }

        public ArtKind Kind { get; }
        public int Id { get; }
        public List<ArtCategoryRow> Rows { get; } = new List<ArtCategoryRow>();

        public bool IsLocked => StartingArts.IsNullSet(Kind, Id);

        public List<Unit> Users => Unit.Units.Where(u => u.ArtSetId(Kind) == Id).ToList();

        /// <summary>"Emma Honeywell", "Mercenary +16 more", or "unused set 12".</summary>
        public string UsersText
        {
            get
            {
                var names = Users.Select(u => u.Name).Distinct().ToList();
                if (names.Count == 0) return "unused set " + Id;
                return names.Count == 1 ? names[0] : $"{names[0]} +{names.Count - 1} more";
            }
        }

        public string Summary
        {
            get
            {
                var arts = Rows.SelectMany(r => r.Filled).Select(f => f.Name).ToList();
                return arts.Count == 0 ? "no arts" : string.Join(", ", arts.Take(4)) + (arts.Count > 4 ? ", ..." : "");
            }
        }

        /// <summary>Text for the "use set" dropdown.</summary>
        public string Display => IsLocked ? $"#{Id}  (empty placeholder set)" : $"#{Id}  {UsersText}: {Summary}";

        public override string ToString() => Display;
    }

    /// <summary>One category (wield style / school / item type) inside a set, with its art slots.</summary>
    public class ArtCategoryRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public ArtCategoryRow(ArtSet set, int offset, int category, int slotCount)
        {
            Set = set;
            Offset = offset;
            Category = category;
            Slots = new int[slotCount];
        }

        public ArtSet Set { get; }
        public int Offset { get; }
        public int Category { get; }
        public int[] Slots { get; }
        public string CategoryName => StartingArts.CategoryName(Category);
        public ObservableCollection<ArtSlotView> Filled { get; } = new ObservableCollection<ArtSlotView>();

        public List<ArtAction> Choices
        {
            get
            {
                List<ArtAction> list;
                return StartingArts.ActionsByCategory.TryGetValue(Category, out list) ? list : new List<ArtAction>();
            }
        }

        public bool IsFull => Filled.Count >= Slots.Length;
        public bool CanAdd => !Set.IsLocked && !IsFull && Choices.Count > 0;
        public string Header => $"{CategoryName}   ({Filled.Count} of {Slots.Length})";

        public void RefreshFilled()
        {
            Filled.Clear();
            for (var i = 0; i < Slots.Length; i++)
                if (Slots[i] >= 0)
                    Filled.Add(new ArtSlotView(this, i));
            Notify(nameof(IsFull));
            Notify(nameof(CanAdd));
            Notify(nameof(Header));
        }

        /// <summary>Adds the first (lowest) art of this category; the user then picks the one they want.</summary>
        public void Add()
        {
            if (!CanAdd) return;
            var list = Slots.Where(x => x >= 0).ToList();
            list.Add(Choices[0].Id);
            WriteList(list);
        }

        public void RemoveAt(int slot)
        {
            if (Set.IsLocked) return;
            var list = Slots.Where((x, i) => x >= 0 && i != slot).ToList();
            WriteList(list);
        }

        public void SetAt(int slot, int actionId)
        {
            if (Set.IsLocked || slot < 0 || slot >= Slots.Length) return;
            WriteSlot(slot, actionId);
        }

        /// <summary>Writes the arts packed at the front of the row (no gaps), -1 after them.</summary>
        private void WriteList(List<int> arts)
        {
            for (var i = 0; i < Slots.Length; i++)
            {
                var value = i < arts.Count ? arts[i] : -1;
                if (Slots[i] != value)
                    WriteSlot(i, value);
            }
            RefreshFilled();
        }

        private void WriteSlot(int slot, int value)
        {
            Slots[slot] = value;
            Changesets.Instance.UpdateTableEntry($"Starting art {Set.Kind} set {Set.Id} {CategoryName} slot {slot + 1}",
                StartingArts.TableOf(Set.Kind), Offset + 8 + 2 * slot, (short)value);
        }

        private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>One filled art slot, as shown in the editor (art picker + remove button).</summary>
    public class ArtSlotView : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public ArtSlotView(ArtCategoryRow row, int slot)
        {
            Row = row;
            Slot = slot;
        }

        public ArtCategoryRow Row { get; }
        public int Slot { get; }
        public bool IsEditable => !Row.Set.IsLocked;
        public string Name => StartingArts.ActionName(Row.Slots[Slot]);

        public ArtAction SelectedAction
        {
            get
            {
                var id = Row.Slots[Slot];
                return id >= 0 && id < StartingArts.Actions.Count ? StartingArts.Actions[id] : null;
            }
            set
            {
                if (value == null) return;
                Row.SetAt(Slot, value.Id);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedAction)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            }
        }
    }
}
