using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    [ImplementPropertyChanged]
    public class Monster
    {
        public static BatchObservableCollection<Monster> Monsters { get; set; } = new BatchObservableCollection<Monster>();

        public string FileName { get; set; }
        public int Offset { get; set; }
        public int Id { get; set; }
        public string Name { get; set; }
        /// <summary>Row of the character main table: decides face and model (see GamePictures).</summary>
        public int Look { get; set; }
        private bool rare;
        private bool boss;
        private int hPBase;
        private int aPBase;
        private int aPCharge;
        private int strBase;
        private int intBase;
        private int spdBase;
        private int uniqueBase;
        private int tensionBase;
        private int slashDefense;
        private int bludgeonDefense;
        private int maulDefense;
        private int pierceDefense;
        private int flameDefense;
        private int thunderDefense;
        private int frostDefense;
        private int acidDefense;
        private int venomDefense;
        private int equipment1Id;
        private int equipment2Id;
        private int goldDrop;

        public bool Rare             { get { return rare; }            set { rare = value;            ChangeStat(4, value ? 1 : 0, 1); } }
        public bool Boss             { get { return boss; }            set { boss = value;            ChangeStat(5, value ? 1 : 0, 1); } }
        public int HPBase            { get { return hPBase; }          set { hPBase = value;          ChangeStat(12, value, 4); } }
        public int APBase            { get { return aPBase; }          set { aPBase = value;          ChangeStat(16, value, 4); } }
        public int APCharge          { get { return aPCharge; }        set { aPCharge = value;        ChangeStat(20, value, 1); } }
        public int StrBase           { get { return strBase; }         set { strBase = value;         ChangeStat(21, value, 1); } }
        public int IntBase           { get { return intBase; }         set { intBase = value;         ChangeStat(22, value, 1); } }
        public int SpdBase           { get { return spdBase; }         set { spdBase = value;         ChangeStat(23, value, 1); } }
        public int UniqueBase        { get { return uniqueBase; }      set { uniqueBase = value;      ChangeStat(26, value, 1); } }
        public int TensionBase       { get { return tensionBase; }     set { tensionBase = value;     ChangeStat(27, value, 1); } }
        public int SlashDefense      { get { return slashDefense; }    set { slashDefense = value;    ChangeStat(92, value, 1); } }
        public int BludgeonDefense   { get { return bludgeonDefense; } set { bludgeonDefense = value; ChangeStat(93, value, 1); } }
        public int MaulDefense       { get { return maulDefense; }     set { maulDefense = value;     ChangeStat(94, value, 1); } }
        public int PierceDefense     { get { return pierceDefense; }   set { pierceDefense = value;   ChangeStat(95, value, 1); } }
        public int FlameDefense      { get { return flameDefense; }    set { flameDefense = value;    ChangeStat(96, value, 1); } }
        public int ThunderDefense    { get { return thunderDefense; }  set { thunderDefense = value;  ChangeStat(97, value, 1); } }
        public int FrostDefense      { get { return frostDefense; }    set { frostDefense = value;    ChangeStat(98, value, 1); } }
        public int AcidDefense       { get { return acidDefense; }     set { acidDefense = value;     ChangeStat(99, value, 1); } }
        public int VenomDefense      { get { return venomDefense; }    set { venomDefense = value;    ChangeStat(100, value, 1); } }
        public int Equipment1Id      { get { return equipment1Id; }    set { equipment1Id = value;    ChangeStat(108, value, 2); } }
        public int Equipment2Id      { get { return equipment2Id; }    set { equipment2Id = value;    ChangeStat(114, value, 2); } }
        public string EquipmentMain  { get; set; }
        public string EquipmentOff   { get; set; }
        public int EquipMainLevel    { get; set; }
        public int EquipOffhandLevel { get; set; }
        public int Accessory1        { get; set; }
        public int Accessory2        { get; set; }


        /// <summary>km_item_money (uint16).</summary>
        public int GoldDrop          { get { return goldDrop; }        set { goldDrop = Math.Max(0, Math.Min(65535, value)); ChangeStat(140, goldDrop, 2); } }

        /// <summary>The seven drop slots: always, common, uncommon, rare, very rare, and the two that need a magazine.</summary>
        public List<DropSlot> Drops  { get; set; }
        internal void WriteDrop(int offset, int value, int length) => ChangeStat(offset, value, length);

        /// <summary>Several enemy groups can use the same monster entry; its stats and drops are shared.</summary>
        public string SharedNote
        {
            get
            {
                var n = MonsterFormation.MonsterFormations.Count(f => f.SubFormations.Any(u => u.Monster == this));
                return n > 1 ? $"This monster entry is used in {n} enemy groups. Changing its stats or drops changes them in all of these groups." : "Only this enemy group uses this monster entry.";
            }
        }

        public bool IsModified      { get; set; }

        public static void LoadData()
        {
            Monsters.StartBatch();
            Monsters.Clear();
            using (MemoryStream stream = new MemoryStream(File.ReadAllBytes(Files.BattleFile), writable: false))
            {
                TableType tableIndex = TableType.unit_battle_monster;
                Changesets instance = Changesets.Instance;
                for (int i = 0; i < 2344; i++)
                {
                    int insideOffset = i * 208;

                    short nameid = instance.ReadTableInt16(stream, tableIndex, insideOffset);
                    string name = "NAME NOT FOUND: " + nameid;
                    if (nameid < Names.CharacterToName.Count && Names.CharacterToName[nameid] < Names.UnitNames.Count)
                    {
                        name = Names.UnitNames[Names.CharacterToName[nameid]];
                    }

                    string equipmentMain = "[None]";
                    string equipmentOff = "[None]";
                    short equip1Id = instance.ReadTableInt16(stream, tableIndex, 108 + insideOffset);
                    if (equip1Id >= 0)
                    {
                        equipmentMain = ((equip1Id >= Names.EquipmentToName.Count || Names.EquipmentToName[equip1Id] >= Names.ItemNames.Count)
                            ? ("NAME NOT FOUND:" + equip1Id)
                            : $"[{equip1Id}] {Names.ItemNames[Names.EquipmentToName[equip1Id]]}");
                    }

                    short equip2Id = instance.ReadTableInt16(stream, tableIndex, 114 + insideOffset);
                    if (equip2Id >= 0)
                    {
                        equipmentOff = ((equip2Id >= Names.EquipmentToName.Count || Names.EquipmentToName[equip2Id] >= Names.ItemNames.Count)
                            ? ("NAME NOT FOUND:" + equip2Id)
                            : $"[{equip2Id}] {Names.ItemNames[Names.EquipmentToName[equip2Id]]}");
                    }

                    var monster = new Monster
                    {
                        Id = i,
                        Name = name,
                        Look = nameid,
                        EquipmentMain = equipmentMain,
                        EquipmentOff = equipmentOff,
                        Equipment1Id = equip1Id,
                        Equipment2Id = equip2Id,
                        Rare = instance.ReadTableBool(stream, tableIndex, 4 + insideOffset),
                        Boss = instance.ReadTableBool(stream, tableIndex, 5 + insideOffset),
                        HPBase = instance.ReadTableInt32(stream, tableIndex, 12 + insideOffset),
                        APBase = instance.ReadTableInt32(stream, tableIndex, 16 + insideOffset),
                        APCharge = instance.ReadTableByte(stream, tableIndex, 20 + insideOffset),
                        StrBase = instance.ReadTableByte(stream, tableIndex, 21 + insideOffset),
                        IntBase = instance.ReadTableByte(stream, tableIndex, 22 + insideOffset),
                        SpdBase = instance.ReadTableByte(stream, tableIndex, 23 + insideOffset),
                        UniqueBase = instance.ReadTableByte(stream, tableIndex, 26 + insideOffset),
                        TensionBase = instance.ReadTableByte(stream, tableIndex, 27 + insideOffset),
                        SlashDefense = instance.ReadTableByte(stream, tableIndex, 92 + insideOffset),
                        BludgeonDefense = instance.ReadTableByte(stream, tableIndex, 93 + insideOffset),
                        MaulDefense = instance.ReadTableByte(stream, tableIndex, 94 + insideOffset),
                        PierceDefense = instance.ReadTableByte(stream, tableIndex, 95 + insideOffset),
                        FlameDefense = instance.ReadTableByte(stream, tableIndex, 96 + insideOffset),
                        ThunderDefense = instance.ReadTableByte(stream, tableIndex, 97 + insideOffset),
                        FrostDefense = instance.ReadTableByte(stream, tableIndex, 98 + insideOffset),
                        AcidDefense = instance.ReadTableByte(stream, tableIndex, 99 + insideOffset),
                        VenomDefense = instance.ReadTableByte(stream, tableIndex, 100 + insideOffset),
                        EquipMainLevel = instance.ReadTableByte(stream, tableIndex, 110 + insideOffset),
                        EquipOffhandLevel = instance.ReadTableByte(stream, tableIndex, 116 + insideOffset),
                        Accessory1 = instance.ReadTableInt16(stream, tableIndex, 118 + insideOffset),
                        Accessory2 = instance.ReadTableInt16(stream, tableIndex, 120 + insideOffset),

                        GoldDrop = instance.ReadTableUInt16(stream, tableIndex, 140 + insideOffset),
                        Offset = insideOffset,
                        FileName = Files.BattleFile,
                        IsModified = instance.HasTableEntry(tableIndex, insideOffset, insideOffset + 207)
                    };
                    monster.Drops = DropSlot.Load(monster, stream, insideOffset);
                    Monsters.Add(monster);
                }
            }
            Monsters.StopBatch();
        }

        public override string ToString()
        {
            return $"[{Id}] {Name}";
        }

        private void ChangeStat(int offset, int value, int length)
        {
            Changesets instance = Changesets.Instance;
            if (FileName != null)
            {
                IsModified = true;
                int tableChangeOffset = Offset + offset;
                switch (length)
                {
                    case 4:
                        instance.UpdateTableEntry("Change Stat " + ToString() + "@ " + offset, TableType.unit_battle_monster, tableChangeOffset, value);
                        break;
                    case 2:
                        instance.UpdateTableEntry("Change Stat " + ToString() + "@ " + offset, TableType.unit_battle_monster, tableChangeOffset, (short)value);
                        break;
                    default:
                        instance.UpdateTableEntry("Change Stat " + ToString() + "@ " + offset, TableType.unit_battle_monster, tableChangeOffset, (byte)value);
                        break;
                }
            }
        }
    }
}
