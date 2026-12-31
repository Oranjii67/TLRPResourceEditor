using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using PropertyChanged;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// A The Last Remnant PC save file (savegameNN, 0x1A3E80 bytes).
    ///   0x00  "SAVE", version (int32), file size (int32)
    ///   0x0C  SHA-1 of bytes 0x20..end (verified on real saves)
    ///   0x3D9CC  table 245 t_unit_param: 404 rows x 420 bytes, row index = row in unit_battle_pc (table 260)
    /// Only the unit stat block (row bytes 0..126) is edited; its packed layout was verified against
    /// a real save (e.g. Rush: tension 45 and unique 17 match his table-260 starting values).
    /// </summary>
    [ImplementPropertyChanged]
    public class SaveGame
    {
        public const int ExpectedSize = 0x1A3E80;
        public const int UnitTableOffset = 0x3D9CC;
        public const int UnitRowSize = 420;
        public const int UnitCount = 404;

        private byte[] data;

        public string FilePath { get; private set; }
        public bool ChecksumWasValid { get; private set; }
        public ObservableCollection<SaveUnit> Units { get; } = new ObservableCollection<SaveUnit>();

        public static SaveGame Load(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length != ExpectedSize || Encoding.ASCII.GetString(bytes, 0, 4) != "SAVE")
                throw new InvalidDataException("This is not a The Last Remnant PC save file (unexpected header or size).");

            var save = new SaveGame { FilePath = path, data = bytes };
            save.ChecksumWasValid = save.ComputeChecksum().SequenceEqual(bytes.Skip(0x0C).Take(20));

            for (var i = 0; i < UnitCount; i++)
            {
                var unit = new SaveUnit(save, i);
                // Only characters the game has created (recruited, guests, generals, ...)
                if (unit.IsAppeared)
                    save.Units.Add(unit);
            }
            return save;
        }

        /// <summary>Writes the save, keeping a numbered backup of the previous file next to it.</summary>
        public string Save()
        {
            var backup = FilePath + ".backup-1";
            for (var n = 2; File.Exists(backup); n++)
                backup = FilePath + ".backup-" + n;
            File.Copy(FilePath, backup);

            RecalculateUnionTotals();
            Array.Copy(ComputeChecksum(), 0, data, 0x0C, 20);
            File.WriteAllBytes(FilePath, data);
            ChecksumWasValid = true;
            return backup;
        }

        // Table 237 t_union_param: 8 unions x 84 bytes (packed). +0 enable, +12..+21 character ids (5 x int16, -1 = empty),
        // +22/+24 HP base/now, +26/+28 AP base/now, +30/+32 AP charge base/now.
        // Battles start from these totals. They are the plain sums of the members' formation values (km_*_jin):
        // e.g. 950 = 288 + 390 + 272 HP, 109 = 102 + 7 AP charge; the game caps HP at 9999 and AP at 999.
        public const int UnionTableOffset = 0x25C6C;
        public const int UnionRowSize = 84;
        public const int UnionCount = 8;

        /// <summary>
        /// Recomputes HP / AP / AP charge totals of every active union. Unchanged unions come out identical
        /// (the totals are plain sums); saves edited before this fix get their stale totals repaired.
        /// </summary>
        internal void RecalculateUnionTotals()
        {
            for (var u = 0; u < UnionCount; u++)
            {
                var o = UnionTableOffset + u * UnionRowSize;
                if (data[o] == 0)
                    continue;
                var members = new System.Collections.Generic.List<int>();
                for (var k = 0; k < 5; k++)
                {
                    var id = I16(o + 12 + 2 * k);
                    if (id >= 0 && id < UnitCount)
                        members.Add(id);
                }
                if (members.Count == 0)
                    continue;

                int hp = 0, ap = 0, charge = 0;
                foreach (var m in members)
                {
                    var r = Row(m);
                    hp += I16(r + 145);
                    ap += I16(r + 147);
                    charge += I16(r + 149);
                }
                hp = Clamp(hp, 0, 9999);
                ap = Clamp(ap, 0, 999);
                charge = Clamp(charge, 0, short.MaxValue);
                SetI16(o + 22, hp); SetI16(o + 24, hp);
                SetI16(o + 26, ap); SetI16(o + 28, ap);
                SetI16(o + 30, charge); SetI16(o + 32, charge);
            }
        }

        private byte[] ComputeChecksum()
        {
            using (var sha1 = SHA1.Create())
                return sha1.ComputeHash(data, 0x20, data.Length - 0x20);
        }

        internal int Row(int index) => UnitTableOffset + index * UnitRowSize;

        // Table 242 t_unit_equipment_weapon: 808 slots x 120 bytes (packed, no *_battle fields).
        // Verified on a real save: 454 of 459 used slots equal the item's equipment_data stats; the rest are upgraded.
        public const int WeaponTableOffset = 0x25F0C;
        public const int WeaponSlotSize = 120;
        public const int WeaponSlotCount = 808;

        private readonly System.Collections.Generic.Dictionary<int, SaveWeapon> weapons = new System.Collections.Generic.Dictionary<int, SaveWeapon>();

        internal SaveWeapon Weapon(int slot)
        {
            if (slot < 0 || slot >= WeaponSlotCount)
                return null;
            SaveWeapon w;
            if (!weapons.TryGetValue(slot, out w))
            {
                w = new SaveWeapon(this, slot);
                weapons[slot] = w;
            }
            return w.ItemId < 0 ? null : w;
        }

        internal int WeaponRow(int slot) => WeaponTableOffset + slot * WeaponSlotSize;
        internal byte U8(int pos) => data[pos];
        internal short I16(int pos) => BitConverter.ToInt16(data, pos);
        internal int I32(int pos) => BitConverter.ToInt32(data, pos);
        internal void SetU8(int pos, int v) => data[pos] = (byte)Clamp(v, 0, 255);
        internal void SetI16(int pos, int v) => Array.Copy(BitConverter.GetBytes((short)Clamp(v, short.MinValue, short.MaxValue)), 0, data, pos, 2);
        internal void SetI32(int pos, int v) => Array.Copy(BitConverter.GetBytes(v), 0, data, pos, 4);
        internal static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
    }

    /// <summary>
    /// One row of t_unit_param in a save. Each stat has a level, a precise value (x100) and a current value;
    /// setting a stat writes both so the game does not snap it back on the next growth calculation.
    /// </summary>
    [ImplementPropertyChanged]
    public class SaveUnit : System.ComponentModel.INotifyPropertyChanged
    {
        // Byte offsets inside the 420-byte row (packed layout)
        private const int OIsAppear = 0, OIsPartyMember = 1, OUnionId = 8;
        private const int OHpLevel = 18, OHpBase = 19, OHpNow = 23;
        private const int OApLevel = 29, OApBase = 30, OApNow = 34;
        private const int OApChargeBase = 36, OApChargeNow = 38;
        private const int OStrLevel = 44, OStrBase = 45, OStrNow = 47;
        private const int OMgcLevel = 52, OMgcBase = 53, OMgcNow = 55;
        private const int OSpdLevel = 60, OSpdBase = 61, OSpdNow = 63;
        private const int OUnqLevel = 68, OUnqBase = 69, OUnqNow = 71;
        private const int OTensionBase = 121, OTensionNow = 123;
        // Formation-adjusted copies (km_*_jin). Battles read these; the game refreshes them later, so we keep them in step.
        private const int OHpJin = 145, OApJin = 147, OApChargeJin = 149, OStrJin = 151, OMgcJin = 152, OSpdJin = 153, OUnqJin = 154;

        private readonly SaveGame save;
        private readonly int row;

        public SaveUnit(SaveGame save, int index)
        {
            this.save = save;
            Index = index;
            row = save.Row(index);
        }

        public int Index { get; }
        /// <summary>Same rows as the character table.</summary>
        public int Look => Index < TLRPResourceEditor.Models.Unit.Units.Count ? TLRPResourceEditor.Models.Unit.Units[Index].Look : -1;
        public string Name => Index < Unit.Units.Count ? Unit.Units[Index].Name : "Character " + Index;
        public bool IsAppeared => save.U8(row + OIsAppear) != 0;
        public bool InParty => (sbyte)save.U8(row + OIsPartyMember) > 0;
        public int Union => (sbyte)save.U8(row + OUnionId);
        public bool IsGuestOnly => Index >= Unit.FirstGuestOnlyRow;

        public string DisplayName => $"[{Index}] {Name}" + (InParty ? $"  (in party, union {Union + 1})" : "");

        public override string ToString() => DisplayName;

        // km_eq_id_main / km_eq_id_sub: slot numbers in the save's weapon table (242), -1 = empty
        private const int OEqMain = 127, OEqSub = 129;

        /// <summary>The weapon this character holds in the main hand (its own saved copy), or null.</summary>
        public SaveWeapon MainWeapon => save.Weapon(save.I16(row + OEqMain));
        /// <summary>The off-hand item (shield, second weapon...), or null.</summary>
        public SaveWeapon OffWeapon => save.Weapon(save.I16(row + OEqSub));

        // HP/AP: int32 x100 base + int16 current
        public int HP { get { return save.I16(row + OHpNow); } set { SetBig(OHpBase, OHpNow, OHpJin, value); } }
        public int AP { get { return save.I16(row + OApNow); } set { SetBig(OApBase, OApNow, OApJin, value); } }

        public int APCharge
        {
            get { return save.I16(row + OApChargeNow); }
            set
            {
                var bonus = save.I16(row + OApChargeJin) - save.I16(row + OApChargeNow);
                save.SetI16(row + OApChargeBase, value); save.SetI16(row + OApChargeNow, value);
                save.SetI16(row + OApChargeJin, value + bonus);
            }
        }

        // Str/Int/Spd/Unique: int16 x100 base + byte current (max 255)
        public int Str     { get { return save.U8(row + OStrNow); } set { SetSmall(OStrBase, OStrNow, OStrJin, value); } }
        public int Int     { get { return save.U8(row + OMgcNow); } set { SetSmall(OMgcBase, OMgcNow, OMgcJin, value); } }
        public int Spd     { get { return save.U8(row + OSpdNow); } set { SetSmall(OSpdBase, OSpdNow, OSpdJin, value); } }
        public int Unique  { get { return save.U8(row + OUnqNow); } set { SetSmall(OUnqBase, OUnqNow, OUnqJin, value); } }

        public int Tension
        {
            get { return save.I16(row + OTensionNow); }
            set { save.SetI16(row + OTensionBase, value); save.SetI16(row + OTensionNow, value); }
        }

        // Per-stat levels (they start at the character's starting battle rank and grow separately)
        public int HPLevel     { get { return save.U8(row + OHpLevel); }  set { save.SetU8(row + OHpLevel, value); } }
        public int APLevel     { get { return save.U8(row + OApLevel); }  set { save.SetU8(row + OApLevel, value); } }
        public int StrLevel    { get { return save.U8(row + OStrLevel); } set { save.SetU8(row + OStrLevel, value); } }
        public int IntLevel    { get { return save.U8(row + OMgcLevel); } set { save.SetU8(row + OMgcLevel, value); } }
        public int SpdLevel    { get { return save.U8(row + OSpdLevel); } set { save.SetU8(row + OSpdLevel, value); } }
        public int UniqueLevel { get { return save.U8(row + OUnqLevel); } set { save.SetU8(row + OUnqLevel, value); } }

        /// <summary>Sets all six stat levels at once.</summary>
        public int AllLevels
        {
            get { return new[] { HPLevel, APLevel, StrLevel, IntLevel, SpdLevel, UniqueLevel }.Max(); }
            set
            {
                HPLevel = APLevel = StrLevel = IntLevel = SpdLevel = UniqueLevel = value;
                foreach (var p in new[] { nameof(HPLevel), nameof(APLevel), nameof(StrLevel), nameof(IntLevel), nameof(SpdLevel), nameof(UniqueLevel) })
                    OnPropertyChanged(p);
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        public virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }

        // Each setter keeps the character's current formation bonus: new jin = new value + (old jin - old value).
        private void SetBig(int basePos, int nowPos, int jinPos, int value)
        {
            value = SaveGame.Clamp(value, 0, short.MaxValue);
            var bonus = save.I16(row + jinPos) - save.I16(row + nowPos);
            save.SetI32(row + basePos, value * 100);
            save.SetI16(row + nowPos, value);
            save.SetI16(row + jinPos, SaveGame.Clamp(value + bonus, 0, short.MaxValue));
        }

        private void SetSmall(int basePos, int nowPos, int jinPos, int value)
        {
            value = SaveGame.Clamp(value, 0, 255);
            var bonus = save.U8(row + jinPos) - save.U8(row + nowPos);
            save.SetI16(row + basePos, value * 100);
            save.SetU8(row + nowPos, value);
            save.SetU8(row + jinPos, SaveGame.Clamp(value + bonus, 0, 255));
        }
    }
}

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// One weapon slot in the save (table 242). Each stat is stored as int16 base + byte current
    /// (both equal unless the weapon was upgraded/leveled). Setting a stat writes both.
    /// </summary>
    public class SaveWeapon : System.ComponentModel.INotifyPropertyChanged
    {
        private const int OLabel = 0, OLevel = 8;
        private const int OAtk = 9, OMys = 12, ODef = 15, OMDef = 18;      // base (int16) at +0, current (byte) at +2
        private const int OPhyGuard = 21, OMgcGuard = 24;
        private const int OCritOn = 27, OCritSuccess = 29, OCritDefOn = 31, OCritDefSuccess = 33; // base (sbyte), current (sbyte)

        private readonly SaveGame save;
        private readonly int row;

        public SaveWeapon(SaveGame save, int slot)
        {
            this.save = save;
            Slot = slot;
            row = save.WeaponRow(slot);
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        private void Notify(string n) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(n));

        public int Slot { get; }

        /// <summary>km_eq_label: low 16 bits = equipment id (-1 = empty slot).</summary>
        public int ItemId
        {
            get
            {
                var label = save.I32(row + OLabel);
                return label == -1 ? -1 : label & 0xFFFF;
            }
        }

        public string ItemName
        {
            get
            {
                var id = ItemId;
                if (id < 0) return "-";
                return id < Models.Equipment.Equipments.Count ? Models.Equipment.Equipments[id].ToString() : "[" + id + "]";
            }
        }

        public int Level => (sbyte)save.U8(row + OLevel);

        public int Attack        { get { return save.U8(row + OAtk + 2); }  set { SetStat(OAtk, value); Notify(nameof(Attack)); } }
        public int MysticAttack  { get { return save.U8(row + OMys + 2); }  set { SetStat(OMys, value); Notify(nameof(MysticAttack)); } }
        public int Defense       { get { return save.U8(row + ODef + 2); }  set { SetStat(ODef, value); Notify(nameof(Defense)); } }
        public int MysticDefense { get { return save.U8(row + OMDef + 2); } set { SetStat(OMDef, value); Notify(nameof(MysticDefense)); } }

        public int CritOffenseOnRate       { get { return (sbyte)save.U8(row + OCritOn + 1); }         set { SetRate(OCritOn, value); Notify(nameof(CritOffenseOnRate)); } }
        public int CritOffenseSuccessRate  { get { return (sbyte)save.U8(row + OCritSuccess + 1); }    set { SetRate(OCritSuccess, value); Notify(nameof(CritOffenseSuccessRate)); } }
        public int CritDefenseOnRate       { get { return (sbyte)save.U8(row + OCritDefOn + 1); }      set { SetRate(OCritDefOn, value); Notify(nameof(CritDefenseOnRate)); } }
        public int CritDefenseSuccessRate  { get { return (sbyte)save.U8(row + OCritDefSuccess + 1); } set { SetRate(OCritDefSuccess, value); Notify(nameof(CritDefenseSuccessRate)); } }

        /// <summary>Copies the item's stats from the game data (equipment table, including mod edits) into this slot.</summary>
        public void ResetToItemStats()
        {
            var id = ItemId;
            if (id < 0 || id >= Models.Equipment.Equipments.Count)
                return;
            var e = Models.Equipment.Equipments[id];
            Attack = e.Attack; MysticAttack = e.MysticAttack; Defense = e.Defense; MysticDefense = e.MysticDefense;
            CritOffenseOnRate = e.CritOffenseOnRate; CritOffenseSuccessRate = e.CritOffenseSucccessRate;
            CritDefenseOnRate = e.CritDefenseOnRate; CritDefenseSuccessRate = e.CritDefenseSuccessRate;
        }

        private void SetStat(int pos, int value)
        {
            value = SaveGame.Clamp(value, 0, 255);
            save.SetI16(row + pos, value);
            save.SetU8(row + pos + 2, value);
        }

        private void SetRate(int pos, int value)
        {
            value = SaveGame.Clamp(value, 0, 100);
            save.SetU8(row + pos, value);
            save.SetU8(row + pos + 1, value);
        }

        public override string ToString() => ItemName;
    }
}
