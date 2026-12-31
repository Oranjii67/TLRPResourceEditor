using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Table 260 (unit_battle_pc): the 404 playable/friendly characters, 232 bytes each.
    /// Field layout follows pollyzoid's tabledump (km_chara, km_param, km_party_lock, km_party_guest, ...).
    ///
    /// Edits go through the change list (Changesets) and are applied in memory by winmm.dll,
    /// like the enemy edits. Older versions wrote straight into PLAN_BTL_DT_xx.upk.
    /// </summary>
    [ImplementPropertyChanged]
    public class Unit
    {
        public const int RowSize = 232;
        public const int Count = 404;

        /// <summary>Rows 365+ are copies made only for guest unions (pt_set_*, guest NPCs, summons).</summary>
        public const int FirstGuestOnlyRow = 365;

        public static ObservableCollection<Unit> Units { get; set; } = new ObservableCollection<Unit>();
        private static readonly List<Talk> Talks = new List<Talk>();

        private static Changesets Changes => Changesets.Instance;

        public static void LoadData()
        {
            Units.Clear();
            Talks.Clear();

            using (var stream = new MemoryStream(File.ReadAllBytes(Files.BattleFile), writable: false))
            {
                var c = Changes;

                // Party talks (table 270): which arts a character learns at what BR
                for (var i = 0; i < 57; i++)
                {
                    var o = i * Talk.RowSize;
                    Talks.Add(new Talk(o)
                    {
                        mysticBR         = c.ReadTableByte(stream, TableType.unit_growth_party_talkmes, o + 42),
                        itemBR           = c.ReadTableByte(stream, TableType.unit_growth_party_talkmes, o + 66),
                        mysticArtLearned = (MysticArts)c.ReadTableInt16(stream, TableType.unit_growth_party_talkmes, o + 46),
                        itemArtLearned   = (ItemArts)c.ReadTableInt16(stream, TableType.unit_growth_party_talkmes, o + 70),
                        focusBR1         = c.ReadTableByte(stream, TableType.unit_growth_party_talkmes, o + Talk.FocusBR1Offset),
                        focusBR2         = c.ReadTableByte(stream, TableType.unit_growth_party_talkmes, o + Talk.FocusBR2Offset),
                        // game defaults straight from the .upk, ignoring any loaded mod
                        DefaultFocusBR1  = ReadOriginalByte(stream, TableType.unit_growth_party_talkmes, o + Talk.FocusBR1Offset),
                        DefaultFocusBR2  = ReadOriginalByte(stream, TableType.unit_growth_party_talkmes, o + Talk.FocusBR2Offset),
                    });
                }

                const TableType t = TableType.unit_battle_pc;
                for (var i = 0; i < Count; i++)
                {
                    var o = i * RowSize;
                    var chara = c.ReadTableInt16(stream, t, o);
                    var classId = c.ReadTableInt16(stream, t, o + 10);

                    var unit = new Unit(o)
                    {
                        Id                = i,
                        Name              = LookupName(chara),
                        Look              = chara,
                        IsGuest           = c.ReadTableByte(stream, t, o + 5) != 0,
                        SortId            = c.ReadTableUInt16(stream, t, o + 8),
                        classId           = classId,
                        Class             = LookupClass(classId),
                        baseRank          = c.ReadTableByte(stream, t, o + 12),
                        baseHP            = c.ReadTableInt32(stream, t, o + 16),
                        baseAP            = c.ReadTableInt32(stream, t, o + 20),
                        baseAPCharge      = c.ReadTableByte(stream, t, o + 24),
                        baseStr           = c.ReadTableByte(stream, t, o + 25),
                        baseInt           = c.ReadTableByte(stream, t, o + 26),
                        baseSpd           = c.ReadTableByte(stream, t, o + 27),
                        BaseUnqName       = c.ReadTableInt16(stream, t, o + 28).ToString(),
                        baseUnq           = c.ReadTableByte(stream, t, o + 30),
                        baseTension       = c.ReadTableByte(stream, t, o + 31),
                        TensionStyle      = c.ReadTableByte(stream, t, o + 32),
                        combatSet         = c.ReadTableInt16(stream, t, o + 106),
                        mysticSet         = c.ReadTableInt16(stream, t, o + 108),
                        itemSet           = c.ReadTableInt16(stream, t, o + 110),
                        EquipmentMain     = c.ReadTableInt16(stream, t, o + 112),
                        EquipmentOff      = c.ReadTableInt16(stream, t, o + 118),
                        Accessory1        = c.ReadTableInt16(stream, t, o + 122),
                        Accessory2        = c.ReadTableInt16(stream, t, o + 124),
                        BaseMoney         = c.ReadTableInt16(stream, t, o + 150),
                        aimWeapon         = c.ReadTableInt16(stream, t, o + 214),
                        AIMTypeAccessory1 = c.ReadTableInt16(stream, t, o + 216),
                        AIMTypeAccessory2 = c.ReadTableInt16(stream, t, o + 218),
                        aimOpenBalance    = c.ReadTableByte(stream, t, o + 220),
                        aimOpenPhysical   = c.ReadTableByte(stream, t, o + 221),
                        aimOpenMystic     = c.ReadTableByte(stream, t, o + 222),
                        aimEnd            = c.ReadTableByte(stream, t, o + 223),
                    };

                    var partytalk = c.ReadTableInt16(stream, t, o + 228);
                    if (partytalk >= 0 && partytalk < 47) // only those with actual, valid choices
                        unit.PartyTalkSelect = Talks[partytalk];

                    Units.Add(unit);
                }
            }
        }

        /// <summary>Reads a byte from the unmodified game file (no change list applied).</summary>
        private static int ReadOriginalByte(MemoryStream stream, TableType table, int offset)
        {
            stream.Seek(Files.TableOffsets[(int)table] + offset, SeekOrigin.Begin);
            return stream.ReadByte();
        }

        private static string LookupName(int chara)
        {
            if (chara >= 0 && chara < Names.CharacterToName.Count && Names.CharacterToName[chara] < Names.UnitNames.Count)
                return Names.UnitNames[Names.CharacterToName[chara]];
            return "Character " + chara;
        }

        private static string LookupClass(int classId)
        {
            if (classId >= 0 && classId < Names.CharacterToClass.Count && Names.CharacterToClass[classId] < Names.ClassNames.Count)
                return Names.ClassNames[Names.CharacterToClass[classId]];
            return "";
        }

        private Unit(int offset)
        {
            Offset = offset;
        }

        private int baseRank;
        private int baseHP;
        private int baseAP;
        private int baseAPCharge;
        private int baseStr;
        private int baseInt;
        private int baseSpd;
        private int baseUnq;
        private int baseTension;

        /// <summary>Offset of this row inside table 260.</summary>
        public int Offset            { get; }
        public string Name           { get; set; }
        /// <summary>Row of the character main table: decides portrait and model (see GamePictures).</summary>
        public int Look              { get; set; }
        public int SortId            { get; set; }
        public string Class          { get; set; }
        public int Id                { get; set; }
        public bool IsGuest          { get; set; }

        /// <summary>True for rows that exist only for guest unions; editing them never touches a recruitable character.</summary>
        public bool IsGuestOnly      => Id >= FirstGuestOnlyRow;

        // km_base_lv is a single byte (the old editor wrote 4 bytes here).
        public int BaseRank          { get { return baseRank; }     set { baseRank = Clamp(value, 0, 255);        ChangeStat(12, baseRank, 1); } }
        public int BaseHP            { get { return baseHP; }       set { baseHP = Math.Max(0, value);            ChangeStat(16, baseHP, 4); } }
        public int BaseAP            { get { return baseAP; }       set { baseAP = Math.Max(0, value);            ChangeStat(20, baseAP, 4); } }
        public int BaseAPCharge      { get { return baseAPCharge; } set { baseAPCharge = Clamp(value, 0, 255);    ChangeStat(24, baseAPCharge, 1); } }
        public int BaseStr           { get { return baseStr; }      set { baseStr = Clamp(value, 0, 255);         ChangeStat(25, baseStr, 1); } }
        public int BaseInt           { get { return baseInt; }      set { baseInt = Clamp(value, 0, 255);         ChangeStat(26, baseInt, 1); } }
        public int BaseSpd           { get { return baseSpd; }      set { baseSpd = Clamp(value, 0, 255);         ChangeStat(27, baseSpd, 1); } }
        public int BaseUnq           { get { return baseUnq; }      set { baseUnq = Clamp(value, 0, 255);         ChangeStat(30, baseUnq, 1); } }
        public int BaseTension       { get { return baseTension; }  set { baseTension = Clamp(value, 0, 255);     ChangeStat(31, baseTension, 1); } }
        public string BaseUnqName    { get; set; }
        public int TensionStyle      { get; set; }
        // km_preset_act_arts / _magic / _item: which starting-art set (tables 255 / 257 / 256) this character uses.
        private int combatSet, mysticSet, itemSet;
        public int CombatArtsList    { get { return combatSet; } set { combatSet = value; ChangeStat(106, value, 2); } }
        public int MysticArtsList    { get { return mysticSet; } set { mysticSet = value; ChangeStat(108, value, 2); } }
        public int ItemArtsList      { get { return itemSet; }   set { itemSet = value;   ChangeStat(110, value, 2); } }

        public int ArtSetId(ArtKind kind) => kind == ArtKind.Combat ? combatSet : kind == ArtKind.Mystic ? mysticSet : itemSet;

        public void SetArtSet(ArtKind kind, int id)
        {
            if (kind == ArtKind.Combat) CombatArtsList = id;
            else if (kind == ArtKind.Mystic) MysticArtsList = id;
            else ItemArtsList = id;
        }

        // km_chara_class (+10): starting class, a row of table 263.
        private int classId;
        public int ClassId
        {
            get { return classId; }
            set { classId = value; Class = LookupClass(value); ChangeStat(10, value, 2); }
        }

        /// <summary>All classes as "[id] Name", for the class dropdown.</summary>
        public static List<KeyValuePair<int, string>> ClassChoices
        {
            get
            {
                var list = new List<KeyValuePair<int, string>>();
                for (var i = 0; i < Names.CharacterToClass.Count; i++)
                    list.Add(new KeyValuePair<int, string>(i, $"{LookupClass(i)}  [{i}]"));
                return list;
            }
        }
        public int EquipmentMain     { get; set; }
        public int EquipmentOff      { get; set; }
        public int Accessory1        { get; set; }
        public int Accessory2        { get; set; }
        public int BaseMoney         { get; set; }
        private int aimWeapon, aimOpenBalance, aimOpenPhysical, aimOpenMystic, aimEnd;
        /// <summary>km_aim_weapon: first row of this character's equipment focus path in table 266 (-1 = none).</summary>
        public int AIMTypeEquipment  { get { return aimWeapon; } set { aimWeapon = value < -1 ? -1 : value; ChangeStat(214, aimWeapon, 2); } }
        public int AIMTypeAccessory1 { get; set; }
        public int AIMTypeAccessory2 { get; set; }
        /// <summary>km_open_heikin / km_open_phy / km_open_mgc: which focus types this character can use.</summary>
        public bool AIMOpenBalance   { get { return aimOpenBalance != 0; }  set { aimOpenBalance = value ? 1 : 0;  ChangeStat(220, aimOpenBalance, 1); } }
        public bool AIMOpenPhysical  { get { return aimOpenPhysical != 0; } set { aimOpenPhysical = value ? 1 : 0; ChangeStat(221, aimOpenPhysical, 1); } }
        public bool AIMOpenMystic    { get { return aimOpenMystic != 0; }   set { aimOpenMystic = value ? 1 : 0;   ChangeStat(222, aimOpenMystic, 1); } }
        /// <summary>km_end_of_the_rainbow: battle rank at which equipment requests stop.</summary>
        public int AIMEnd            { get { return aimEnd; } set { aimEnd = Clamp(value, 0, 255); ChangeStat(223, aimEnd, 1); } }
        public Talk PartyTalkSelect  { get; set; }

        public override string ToString()
        {
            return $"[{Id}] {Name}";
        }

        private static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        private void ChangeStat(int offset, int value, int length)
        {
            var label = "Change Character " + ToString() + " @ " + offset;
            var tableOffset = Offset + offset;
            switch (length)
            {
                case 4:
                    Changes.UpdateTableEntry(label, TableType.unit_battle_pc, tableOffset, value);
                    break;
                case 2:
                    Changes.UpdateTableEntry(label, TableType.unit_battle_pc, tableOffset, (short)value);
                    break;
                default:
                    Changes.UpdateTableEntry(label, TableType.unit_battle_pc, tableOffset, (byte)value);
                    break;
            }
        }
    }

    /// <summary>Table 270 (unit_growth_party_talkmes), 136 bytes per row.</summary>
    [ImplementPropertyChanged]
    public class Talk
    {
        public const int RowSize = 136;

        internal int mysticBR;
        internal int itemBR;
        internal MysticArts mysticArtLearned;
        internal ItemArts itemArtLearned;
        internal int focusBR1;
        internal int focusBR2;

        /// <summary>km_D3_btl_rank: BR at which the character first asks which focus (Balanced/Combat/Mystic) to take.</summary>
        public const int FocusBR1Offset = 90;
        /// <summary>km_D4_btl_rank: BR at which the character asks the focus question a second time.</summary>
        public const int FocusBR2Offset = 113;
        public const int MinBR = 1;
        public const int MaxBR = 255;

        public static List<string> MysticChoices = new List<string>();

        public Talk(int offset)
        {
            Offset = offset;
        }

        /// <summary>Offset of this row inside table 270.</summary>
        public int Offset { get; }
        public int MysticBR                 { get { return mysticBR; }         set { mysticBR = value;         ChangeStat(42, value, 1); } }
        public int ItemBR                   { get { return itemBR; }           set { itemBR = value;           ChangeStat(66, value, 1); } }
        public MysticArts MysticArtLearned  { get { return mysticArtLearned; } set { mysticArtLearned = value; ChangeStat(46, (int)value, 2); } }
        public ItemArts ItemArtLearned      { get { return itemArtLearned; }   set { itemArtLearned = value;   ChangeStat(70, (int)value, 2); } }

        /// <summary>Row number in table 270.</summary>
        public int Row => Offset / RowSize;

        /// <summary>BR at which the 1st "which focus?" question is asked (1-255).</summary>
        public int FocusBR1 { get { return focusBR1; } set { focusBR1 = ClampBR(value); ChangeStat(FocusBR1Offset, focusBR1, 1); } }
        /// <summary>BR at which the 2nd "which focus?" question is asked (1-255).</summary>
        public int FocusBR2 { get { return focusBR2; } set { focusBR2 = ClampBR(value); ChangeStat(FocusBR2Offset, focusBR2, 1); } }

        /// <summary>Unmodified game values, for display and "reset to default".</summary>
        public int DefaultFocusBR1 { get; set; }
        public int DefaultFocusBR2 { get; set; }

        private static int ClampBR(int value) => value < MinBR ? MinBR : (value > MaxBR ? MaxBR : value);

        /// <summary>Names of all characters that use this talk row (several rows of table 260 can share one).</summary>
        public static string UsersOf(int row)
        {
            var names = Unit.Units.Where(u => u.PartyTalkSelect != null && u.PartyTalkSelect.Row == row)
                                  .Select(u => u.Name).Distinct().ToList();
            return names.Count > 0 ? string.Join(" / ", names) : "talk row " + row;
        }

        private void ChangeStat(int offset, int value, int length)
        {
            var label = "Change Party Talk @" + Offset + "+" + offset;
            if (length == 2)
                Changesets.Instance.UpdateTableEntry(label, TableType.unit_growth_party_talkmes, Offset + offset, (short)value);
            else
                Changesets.Instance.UpdateTableEntry(label, TableType.unit_growth_party_talkmes, Offset + offset, (byte)value);
        }
    }

    public enum ItemArts
    {
        //None = 0,
        Herbs = 21,
        Potions = 22,
        Lotions = 23,
        Explosives = 24,
        Shards = 25,
        Traps = 26
    }
    public enum MysticArts
    {
        //None = 0,
        Invocations = 14,
        Evocations = 15,
        Hexes = 16,
        Remedies = 17,
        Psi = 18,
        Wards = 19
    }
}
