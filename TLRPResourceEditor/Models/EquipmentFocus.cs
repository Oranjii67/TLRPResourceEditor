using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Table 95 (define_battle_sys_aim_eq), one 4-byte row: how equipment requests behave.
    /// </summary>
    public class AimSettings : System.ComponentModel.INotifyPropertyChanged
    {
        /// <summary>Single instance; reloaded in place so bindings stay valid.</summary>
        public static AimSettings Instance { get; } = new AimSettings();

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        private void Notify(string name) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));

        private int forcedChangeEq, needBattleCount, phyShift, mgcShift;

        /// <summary>km_forced_change_eq</summary>
        public int ForcedChangeEq  { get { return forcedChangeEq; }  set { forcedChangeEq = Set(0, value); Notify(nameof(ForcedChangeEq)); } }
        /// <summary>km_need_btl_count: battles needed between equipment requests (the request cooldown).</summary>
        public int NeedBattleCount { get { return needBattleCount; } set { needBattleCount = Set(1, value); Notify(nameof(NeedBattleCount)); } }
        /// <summary>km_phy_shift</summary>
        public int PhyShift        { get { return phyShift; }        set { phyShift = Set(2, value); Notify(nameof(PhyShift)); } }
        /// <summary>km_mgc_shift</summary>
        public int MgcShift        { get { return mgcShift; }        set { mgcShift = Set(3, value); Notify(nameof(MgcShift)); } }

        private static int Set(int offset, int value)
        {
            value = value < 0 ? 0 : (value > 255 ? 255 : value);
            Changesets.Instance.UpdateTableEntry("Change equipment request setting @" + offset, TableType.define_battle_sys_aim_eq, offset, (byte)value);
            return value;
        }

        public static void LoadData(MemoryStream stream)
        {
            var c = Changesets.Instance;
            const TableType t = TableType.define_battle_sys_aim_eq;
            var i = Instance;
            i.forcedChangeEq = c.ReadTableByte(stream, t, 0);
            i.needBattleCount = c.ReadTableByte(stream, t, 1);
            i.phyShift = c.ReadTableByte(stream, t, 2);
            i.mgcShift = c.ReadTableByte(stream, t, 3);
            foreach (var n in new[] { nameof(ForcedChangeEq), nameof(NeedBattleCount), nameof(PhyShift), nameof(MgcShift) })
                i.Notify(n);
        }
    }

    /// <summary>
    /// Table 266 (unit_growth_aim_weapon): equipment focus paths. 903 rows x 100 bytes:
    ///   +0 km_type (1 balanced, 2 physical, 3 mystic), +1..3 padding,
    ///   +4 + 6*k: step k (0-15) = int16 battle rank, int16 main-hand equipment id, int16 off-hand id (-1 = none).
    /// Paths come in groups of three consecutive rows (one per focus type); a character's km_aim_weapon
    /// (table 260, +214) is the first row of its group. Verified against PLAN_BTL_DT_*.upk.
    /// </summary>
    [ImplementPropertyChanged]
    public class AimPathRow
    {
        public const int RowSize = 100;
        public const int RowCount = 903;
        public const int StepCount = 16;

        public static List<AimPathRow> Rows { get; } = new List<AimPathRow>();

        public int Index { get; set; }
        public int Type { get; set; }
        public string TypeName => Type == 1 ? "Balanced" : Type == 2 ? "Combat" : Type == 3 ? "Mystic" : "Type " + Type;
        public ObservableCollection<AimStep> Steps { get; } = new ObservableCollection<AimStep>();

        public override string ToString() => $"{TypeName} (row {Index})";

        public static void LoadData(MemoryStream stream)
        {
            Rows.Clear();
            var c = Changesets.Instance;
            const TableType t = TableType.unit_growth_aim_weapon;
            for (var i = 0; i < RowCount; i++)
            {
                var o = i * RowSize;
                var row = new AimPathRow { Index = i, Type = c.ReadTableByte(stream, t, o) };
                for (var k = 0; k < StepCount; k++)
                {
                    var s = o + 4 + 6 * k;
                    row.Steps.Add(new AimStep(s, k + 1)
                    {
                        battleRank = c.ReadTableInt16(stream, t, s),
                        mainId = c.ReadTableInt16(stream, t, s + 2),
                        subId = c.ReadTableInt16(stream, t, s + 4),
                    });
                }
                Rows.Add(row);
            }
        }

        /// <summary>The three focus rows starting at a character's km_aim_weapon.</summary>
        public static List<AimPathRow> PathFor(int firstRow)
        {
            var result = new List<AimPathRow>();
            if (firstRow < 0 || firstRow >= Rows.Count)
                return result;
            for (var i = firstRow; i < Rows.Count && i < firstRow + 3; i++)
            {
                if (i > firstRow && Rows[i].Type <= Rows[i - 1].Type)
                    break; // next path starts
                result.Add(Rows[i]);
            }
            return result;
        }
    }

    [ImplementPropertyChanged]
    public class AimStep
    {
        private readonly int offset;
        internal int battleRank, mainId, subId;

        public AimStep(int offset, int number)
        {
            this.offset = offset;
            Number = number;
        }

        public int Number { get; }

        /// <summary>Battle rank at which this step's equipment is requested (-1 = unused step).</summary>
        public int BattleRank { get { return battleRank; } set { battleRank = Write(0, value, "BR"); } }
        public int MainId     { get { return mainId; }     set { mainId = Write(2, value, "main"); } }
        public int SubId      { get { return subId; }      set { subId = Write(4, value, "off-hand"); } }

        /// <summary>True for steps with BR -1 (never asked).</summary>
        public bool IsUnused => BattleRank < 0;

        public string MainName => EquipmentName(MainId);
        public string SubName => EquipmentName(SubId);

        private int Write(int field, int value, string what)
        {
            if (value < -1) value = -1;
            if (value > short.MaxValue) value = short.MaxValue;
            Changesets.Instance.UpdateTableEntry($"Change focus path step {Number} {what} @{offset + field}", TableType.unit_growth_aim_weapon, offset + field, (short)value);
            return value;
        }

        internal static string EquipmentName(int id)
        {
            if (id < 0)
                return "(none)";
            return id < Equipment.Equipments.Count ? Equipment.Equipments[id].ToString() : "[" + id + "] ?";
        }
    }
}
