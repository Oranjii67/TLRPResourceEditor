using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Table 124 (entry_party_set): the unions the game adds to your party for story events and quests
    /// (guest unions). 355 rows of 12 bytes; each row is one unit slot:
    ///   +0  km_union_type  (int16)
    ///   +2  km_check_num   (byte)  number of rows in this party set, only set on its first row
    ///   +3  km_union_id    (byte)  which union of the set (1, 2, ...)
    ///   +4  km_namen       (int16)
    ///   +6  km_union_jin   (int16) formation, -1 = none/default
    ///   +8  km_unit_id     (byte)  slot 1-5
    ///   +10 km_guest_label (int16) row in table 260 (unit_battle_pc), -1 = empty slot
    /// Layout from pollyzoid's tabledump; verified against PLAN_BTL_DT_*.upk.
    /// </summary>
    [ImplementPropertyChanged]
    public class PartySet
    {
        public const int RowSize = 12;
        public const int RowCount = 355;

        // Developer labels of the party sets, in table order (from the tabledump; they are not in the game file).
        private static readonly string[] Labels =
        {
            "Event_00", "Event_01", "Event_02", "Event_03", "Event_04", "Event_05", "Event_06", "Event_07", "Event_08",
            "Event_GUEST_EV0310_001", "Event_GUEST_EV0720_001",
            "quest_guest_01", "quest_guest_02", "quest_guest_03", "quest_guest_04", "quest_guest_05", "quest_guest_07",
            "quest_guest", "quest_guest", "quest_guest_08", "quest_guest", "quest_guest", "quest_guest",
            "BF_GUEST_QE0090_001", "quest_guest", "BF_GUEST_QE0060_001", "quest_guest", "quest_guest", "quest_guest",
            "add_unit_EV0830_001", "add_unit_QE0290_001", "add_unit_QE0310_001", "add_unit_QE0330_001",
            "WADA_001", "WADA_002", "WADA_003", "TDBG_MEMTEST", "HDBG_DATA00", "TDBG_MEMTEST_02"
        };

        public static ObservableCollection<PartySet> PartySets { get; set; } = new ObservableCollection<PartySet>();

        public int Index { get; set; }
        public string Label { get; set; }
        public bool IsDebug { get; set; }
        public ObservableCollection<GuestUnion> Unions { get; set; } = new ObservableCollection<GuestUnion>();

        /// <summary>Label plus the leading character of each union, e.g. "quest_guest_02 - Violet".</summary>
        public string DisplayName
        {
            get
            {
                var leaders = Unions.Select(u => u.Slots.FirstOrDefault()?.Unit?.Name).Where(n => n != null).Distinct();
                var text = $"[{Index}] {Label}";
                var who = string.Join(", ", leaders);
                if (who.Length > 0)
                    text += " - " + who;
                return IsDebug ? text + " (debug)" : text;
            }
        }

        public override string ToString() => DisplayName;

        public static void LoadData()
        {
            PartySets.Clear();
            var c = Changesets.Instance;
            const TableType t = TableType.entry_party_set;

            using (var stream = new MemoryStream(File.ReadAllBytes(Files.BattleFile), writable: false))
            {
                var row = 0;
                var setIndex = 0;
                while (row < RowCount)
                {
                    int count = c.ReadTableByte(stream, t, row * RowSize + 2);
                    if (count <= 0)
                        count = 1;
                    if (row + count > RowCount)
                        count = RowCount - row;

                    var label = setIndex < Labels.Length ? Labels[setIndex] : "party_set";
                    var set = new PartySet
                    {
                        Index = setIndex,
                        Label = label,
                        IsDebug = label.StartsWith("WADA") || label.StartsWith("TDBG") || label.StartsWith("HDBG"),
                    };

                    for (var r = row; r < row + count; r++)
                    {
                        var o = r * RowSize;
                        int unionId = c.ReadTableByte(stream, t, o + 3);
                        int formation = c.ReadTableInt16(stream, t, o + 6);
                        int slotNumber = c.ReadTableByte(stream, t, o + 8);
                        int unitRow = c.ReadTableInt16(stream, t, o + 10);

                        var union = set.Unions.FirstOrDefault(u => u.UnionId == unionId);
                        if (union == null)
                        {
                            union = new GuestUnion(set, unionId, formation);
                            set.Unions.Add(union);
                        }
                        union.RowOffsets.Add(o);

                        if (unitRow >= 0 && unitRow < Unit.Units.Count)
                            union.Slots.Add(new GuestSlot { SlotNumber = slotNumber, Unit = Unit.Units[unitRow] });
                    }

                    // Sets without any unit are padding; keep the list short.
                    if (set.Unions.Any(u => u.Slots.Count > 0))
                        PartySets.Add(set);

                    row += count;
                    setIndex++;
                }
            }
        }
    }

    [ImplementPropertyChanged]
    public class GuestUnion
    {
        private int formation;

        public GuestUnion(PartySet owner, int unionId, int formation)
        {
            Owner = owner;
            UnionId = unionId;
            this.formation = formation;
        }

        public PartySet Owner { get; }
        public int UnionId { get; }

        /// <summary>Offsets (inside table 124) of every row belonging to this union.</summary>
        public System.Collections.Generic.List<int> RowOffsets { get; } = new System.Collections.Generic.List<int>();

        public ObservableCollection<GuestSlot> Slots { get; } = new ObservableCollection<GuestSlot>();

        /// <summary>km_union_jin: formation id (-1 = none). Written to every row of the union.</summary>
        public int Formation
        {
            get { return formation; }
            set
            {
                formation = value;
                foreach (var o in RowOffsets)
                    Changesets.Instance.UpdateTableEntry($"Change Guest Union {Owner.Label} U{UnionId} formation", TableType.entry_party_set, o + 6, (short)value);
            }
        }

        public string DisplayName => $"Union {UnionId}  ({Slots.Count} units)";

        public override string ToString() => DisplayName;
    }

    [ImplementPropertyChanged]
    public class GuestSlot
    {
        public int SlotNumber { get; set; }
        public Unit Unit { get; set; }

        /// <summary>True when the slot points at a recruitable character, so edits also change that character elsewhere.</summary>
        public bool IsShared => Unit != null && !Unit.IsGuestOnly;

        public override string ToString() => $"Slot {SlotNumber}: {Unit}";
    }
}
