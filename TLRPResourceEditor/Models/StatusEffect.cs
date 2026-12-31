using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Tables 85 (battle_status_union) and 87 (battle_status_unit): 64 rows x 80 bytes each.
    ///   +0 km_namen (int16, index into the status name table: unit rows use 1-64, union rows 65-128), +2 km_help (int16), +8 km_count (byte) = duration in turns (0 = no fixed duration),
    ///   +60.. behaviour flags (see Behaviour below; from pollyzoid's tabledump).
    /// Offsets verified in all six language files (same language delta as the other tables).
    /// </summary>
    [ImplementPropertyChanged]
    public class StatusEffect
    {
        public const int RowSize = 80;
        public const int RowCount = 64;
        private const int ODuration = 8;

        public static ObservableCollection<StatusEffect> UnionStatuses { get; } = new ObservableCollection<StatusEffect>();
        public static ObservableCollection<StatusEffect> UnitStatuses { get; } = new ObservableCollection<StatusEffect>();

        private readonly TableType table;
        private int duration;

        private StatusEffect(TableType table, int row)
        {
            this.table = table;
            Row = row;
        }

        public int Row { get; }
        public bool IsUnion => table == TableType.battle_status_union;
        public int NameId { get; private set; }
        public int HelpId { get; private set; }
        public string Name { get; private set; }
        public string Behaviour { get; private set; }
        public bool HasDuration => duration > 0;

        /// <summary>km_count: how many turns the status lasts. 0 = until removed by something else.</summary>
        public int Duration
        {
            get { return duration; }
            set
            {
                duration = value < 0 ? 0 : (value > 255 ? 255 : value);
                Changesets.Instance.UpdateTableEntry($"Change {(IsUnion ? "union" : "unit")} status {Row} ({Name}) duration", table, Row * RowSize + ODuration, (byte)duration);
            }
        }

        public override string ToString() => $"[{Row}] {Name}";

        public static void LoadData(MemoryStream stream)
        {
            Load(stream, TableType.battle_status_union, UnionStatuses, UnionBehaviour);
            Load(stream, TableType.battle_status_unit, UnitStatuses, UnitBehaviour);
        }

        private static void Load(MemoryStream stream, TableType table, ObservableCollection<StatusEffect> list, Dictionary<int, string> behaviour)
        {
            list.Clear();
            var c = Changesets.Instance;
            for (var i = 0; i < RowCount; i++)
            {
                var o = i * RowSize;
                string how;
                var nameId = c.ReadTableInt16(stream, table, o);
                var s = new StatusEffect(table, i)
                {
                    NameId = nameId,
                    HelpId = c.ReadTableInt16(stream, table, o + 2),
                    duration = c.ReadTableByte(stream, table, o + ODuration),
                    Name = GameWords.Text(GameWords.Statuses, nameId) ?? "(unnamed status " + i + ")",
                    Behaviour = behaviour.TryGetValue(i, out how) ? how : "",
                };
                list.Add(s);
            }
        }

        // What the row's flags do (unit_act_off, actx5, offset_minus_damage, ...).
        private static readonly Dictionary<int, string> UnitBehaviour = new Dictionary<int, string>
        {
            { 1, "cannot act, no counter-reactions" }, { 2, "cannot act, no counter-reactions" },
            { 5, "cannot act this turn" }, { 8, "80% chance a hit is fatal" },
            { 9, "9-turn status (effect by script)" }, { 10, "9-turn status (effect by script)" },
            { 11, "9-turn status (effect by script)" }, { 12, "9-turn status (effect by script)" },
            { 20, "acts 5 times" }, { 21, "physical attacks pass through" }, { 23, "mystic attacks pass through" },
            { 31, "takes 50% less damage" },
        };

        private static readonly Dictionary<int, string> UnionBehaviour = new Dictionary<int, string>
        {
            { 1, "cannot act" }, { 3, "formation change, no vanguard" },
            { 13, "target change 2, every hit fatal" }, { 19, "union_logic_come_target" }, { 20, "union_logic_no_lockup" },
            { 22, "STR/INT/SPD +3" }, { 23, "+5, ATK/DEF/guard +3, crit +20%, damage +10%" }, { 24, "+10, ATK/DEF/guard +8, crit +40%, damage +30%" },
            { 25, "STR/INT/SPD -2" }, { 26, "-4, ATK/DEF/guard -4, crit -10%, damage taken +30%" }, { 27, "-6, ATK/DEF/guard -8, crit -20%, damage taken +50%" },
            { 43, "AP charge +30" }, { 44, "AP charge -30" }, { 45, "STR +15" }, { 46, "STR -15" }, { 47, "INT +15" }, { 48, "INT -15" },
            { 49, "SPD +15" }, { 50, "SPD -15" }, { 51, "ATK +15" }, { 52, "ATK -15" }, { 53, "DEF +15" }, { 54, "DEF -15" },
            { 55, "guard +15" }, { 56, "guard -15" },
        };
    }
}
