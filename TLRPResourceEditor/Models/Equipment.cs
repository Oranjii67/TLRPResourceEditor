using System;
using System.Collections.ObjectModel;
using System.IO;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Table 127 (equipment_data): 1515 weapons/shields/accessories, 128 bytes each.
    /// Every offset below was matched column-by-column against pollyzoid's tabledump for all 1515 rows
    /// (e.g. Broadsword [98]: ATK 19, MYS 19, DEF 5, M.DEF 6 – same as in-game).
    /// Edits go through the change list (winmm.dll); the old version wrote straight into the .upk
    /// and read some fields from the wrong place.
    /// </summary>
    [ImplementPropertyChanged]
    public class Equipment
    {
        public const int RowSize = 128;
        public const int Count = 1515;

        public static ObservableCollection<Equipment> Equipments { get; set; } = new ObservableCollection<Equipment>();

        // Byte offsets inside a row
        private const int ONameId = 0, OSortId = 18, OPrice = 20, OSell = 24, OBreakCost = 28, ONoSell = 32, ONoBreak = 33;
        private const int OCategory = 36, OAttribute = 38, OImpress = 40, OElements = 44, OSetStatus = 48;
        private const int OCt = 56, OAtk = 57, OMys = 58, ODef = 59, OMDef = 60, OEva = 61, OMEva = 62;
        private const int OCritOn = 63, OCritSuccess = 64, OCritDefOn = 65, OCritDefSuccess = 66;
        private const int ORank = 109, ONotAim = 110;

        public static void LoadData()
        {
            Equipments.Clear();
            var c = Changesets.Instance;
            const TableType t = TableType.equipment_data;
            using (var s = new MemoryStream(File.ReadAllBytes(Files.BattleFile), writable: false))
            {
                for (var i = 0; i < Count; i++)
                {
                    var o = i * RowSize;
                    int nameId = c.ReadTableInt16(s, t, o + ONameId);
                    Equipments.Add(new Equipment(o)
                    {
                        Id = i,
                        NameString = nameId >= 0 && nameId < Names.ItemNames.Count ? Names.ItemNames[nameId] : "[" + i + "] ?",
                        SortId = c.ReadTableUInt16(s, t, o + OSortId),
                        Category = c.ReadTableInt16(s, t, o + OCategory),
                        price = (int)c.ReadTableUInt32(s, t, o + OPrice),
                        sell = (int)c.ReadTableUInt32(s, t, o + OSell),
                        breakCost = (int)c.ReadTableUInt32(s, t, o + OBreakCost),
                        noSell = c.ReadTableByte(s, t, o + ONoSell) != 0,
                        noBreak = c.ReadTableByte(s, t, o + ONoBreak) != 0,
                        attribute = c.ReadTableInt16(s, t, o + OAttribute),
                        impress = c.ReadTableInt16(s, t, o + OImpress),
                        elements = c.ReadTableUInt16(s, t, o + OElements),
                        setStatus = c.ReadTableInt16(s, t, o + OSetStatus),
                        ct = c.ReadTableByte(s, t, o + OCt),
                        atk = c.ReadTableByte(s, t, o + OAtk),
                        mys = c.ReadTableByte(s, t, o + OMys),
                        def = c.ReadTableByte(s, t, o + ODef),
                        mdef = c.ReadTableByte(s, t, o + OMDef),
                        eva = c.ReadTableByte(s, t, o + OEva),
                        meva = c.ReadTableByte(s, t, o + OMEva),
                        critOn = c.ReadTableByte(s, t, o + OCritOn),
                        critSuccess = c.ReadTableByte(s, t, o + OCritSuccess),
                        critDefOn = c.ReadTableByte(s, t, o + OCritDefOn),
                        critDefSuccess = c.ReadTableByte(s, t, o + OCritDefSuccess),
                        rank = c.ReadTableByte(s, t, o + ORank),
                        notAim = c.ReadTableByte(s, t, o + ONotAim) != 0,
                    });
                }
            }
        }

        private Equipment(int offset)
        {
            Offset = offset;
        }

        internal int price, sell, breakCost, attribute, impress, elements, setStatus, ct, atk, mys, def, mdef, eva, meva;
        internal int critOn, critSuccess, critDefOn, critDefSuccess, rank;
        internal bool noSell, noBreak, notAim;

        /// <summary>Offset of this row inside table 127.</summary>
        public int Offset { get; }
        public int Id { get; set; }
        public string NameString { get; set; }
        public int SortId { get; set; }
        /// <summary>km_category (weapon/shield/accessory kind).</summary>
        public int Category { get; set; }

        public int BuyPrice         { get { return price; }     set { price = Math.Max(0, value);     Write(OPrice, price, 4); } }
        public int SellPrice        { get { return sell; }      set { sell = Math.Max(0, value);      Write(OSell, sell, 4); } }
        public int BreakPrice       { get { return breakCost; } set { breakCost = Math.Max(0, value); Write(OBreakCost, breakCost, 4); } }
        public bool CannotSell      { get { return noSell; }    set { noSell = value;  Write(ONoSell, value ? 1 : 0, 1); } }
        public bool CannotBreak     { get { return noBreak; }   set { noBreak = value; Write(ONoBreak, value ? 1 : 0, 1); } }

        /// <summary>km_add_attribute: damage type shown as "Modifier" in game (Broadsword = 1 = Slash).</summary>
        public int AttackAttribute  { get { return attribute; } set { attribute = value; Write(OAttribute, value, 2); } }
        /// <summary>km_add_impress: special effect, a row of table 84 (see EquipmentEffect).</summary>
        public int Effect           { get { return impress; }   set { impress = value;   Write(OImpress, value, 2); } }

        /// <summary>km_set_status: status the weapon can inflict, a row of table 317 (see InflictedStatus). -1 = none.</summary>
        public int InflictsStatus   { get { return setStatus; } set { setStatus = value; Write(OSetStatus, value, 2); } }

        // km_internal_attr_*: one bit per element. Bit 15 (km_internal_attr_control_flag18) is set on exactly
        // the weapons whose effect text says "Instakill".
        public bool IsFlame         { get { return Element(0x01); } set { SetElement(0x01, value); } }
        public bool IsThunder       { get { return Element(0x02); } set { SetElement(0x02, value); } }
        public bool IsFrost         { get { return Element(0x04); } set { SetElement(0x04, value); } }
        public bool IsAcid          { get { return Element(0x08); } set { SetElement(0x08, value); } }
        public bool IsVenom         { get { return Element(0x10); } set { SetElement(0x10, value); } }
        public bool IsInstakill     { get { return Element(0x8000); } set { SetElement(0x8000, value); } }

        private bool Element(int bit) => (elements & bit) != 0;
        private void SetElement(int bit, bool on)
        {
            elements = on ? elements | bit : elements & ~bit;
            Write(OElements, elements, 2);
        }

        /// <summary>km_ct (shown as Burden by the old editor).</summary>
        public int Burden           { get { return ct; }        set { ct = B(value);      Write(OCt, ct, 1); } }
        public int Attack           { get { return atk; }       set { atk = B(value);     Write(OAtk, atk, 1); } }
        public int MysticAttack     { get { return mys; }       set { mys = B(value);     Write(OMys, mys, 1); } }
        public int Defense          { get { return def; }       set { def = B(value);     Write(ODef, def, 1); } }
        public int MysticDefense    { get { return mdef; }      set { mdef = B(value);    Write(OMDef, mdef, 1); } }
        public int Evasion          { get { return eva; }       set { eva = B(value);     Write(OEva, eva, 1); } }
        public int MysticEvasion    { get { return meva; }      set { meva = B(value);    Write(OMEva, meva, 1); } }
        public int CritOffenseOnRate        { get { return critOn; }         set { critOn = B(value);         Write(OCritOn, critOn, 1); } }
        public int CritOffenseSucccessRate  { get { return critSuccess; }    set { critSuccess = B(value);    Write(OCritSuccess, critSuccess, 1); } }
        public int CritDefenseOnRate        { get { return critDefOn; }      set { critDefOn = B(value);      Write(OCritDefOn, critDefOn, 1); } }
        public int CritDefenseSuccessRate   { get { return critDefSuccess; } set { critDefSuccess = B(value); Write(OCritDefSuccess, critDefSuccess, 1); } }

        /// <summary>km_eq_rank: equipment rank.</summary>
        public int Rank             { get { return rank; }      set { rank = B(value);    Write(ORank, rank, 1); } }
        /// <summary>km_eq_not_aim: characters never request this item.</summary>
        public bool NeverRequested  { get { return notAim; }    set { notAim = value;     Write(ONotAim, value ? 1 : 0, 1); } }

        private static int B(int v) => v < 0 ? 0 : (v > 255 ? 255 : v);

        private void Write(int field, int value, int length)
        {
            var label = "Change Equipment " + ToString() + " @ " + field;
            var c = Changesets.Instance;
            switch (length)
            {
                case 4: c.UpdateTableEntry(label, TableType.equipment_data, Offset + field, value); break;
                case 2: c.UpdateTableEntry(label, TableType.equipment_data, Offset + field, (short)value); break;
                default: c.UpdateTableEntry(label, TableType.equipment_data, Offset + field, (byte)value); break;
            }
        }

        public override string ToString()
        {
            var i = NameString.IndexOf("]", StringComparison.Ordinal);
            return $"[{Id}] {(i >= 0 ? NameString.Substring(i + 1) : NameString)}";
        }
    }
}
