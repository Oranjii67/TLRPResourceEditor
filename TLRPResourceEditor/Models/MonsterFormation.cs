using System;
using System.IO;
using System.Linq;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    [ImplementPropertyChanged]
    public class MonsterFormation
    {
        public static BatchObservableCollection<MonsterFormation> MonsterFormations { get; set; } = new BatchObservableCollection<MonsterFormation>();

        public Changesets Changes => Changesets.Instance;

        private int bRMin1        { get; set; }
        private int bRMax1        { get; set; }
        private int bRMin2        { get; set; }
        private int bRMax2        { get; set; }
        private int bR1PlayerBR   { get; set; }
        private int bRMin3        { get; set; }
        private int bRMax3        { get; set; }
        private int bR2PlayerBR   { get; set; }
        private int bRMaxLevel    { get; set; }
        private int bRAddLevelMin { get; set; }
        private int bRAddLevelMax { get; set; }
        private bool linkedBR     { get; set; }
        private MonsterFormation _parent { get; set; }

        public string FileName    { get; set; }
        public int Offset         { get; set; }
        public int Id             { get; set; }
        public string Name        { get; set; }
        public string Formation   { get; set; }
        public BatchObservableCollection<MonsterFormation> SubFormations { get; set; }

        public Monster Monster    { get; set; }
        /// <summary>Face and model of the unit; for a whole group those of its first unit.</summary>
        public int Look => Monster != null ? Monster.Look : SubFormations != null && SubFormations.Count > 0 ? SubFormations[0].Look : -1;
        public bool isModified    { get; set; }
        public bool IsModified
        {
            get
            {
                if (!isModified)
                {
                    if (SubFormations != null)
                    {
                        return SubFormations.Any((MonsterFormation m) => m.Monster.IsModified);
                    }
                    return false;
                }
                return true;
            }
            set
            {
                isModified = value;
            }
        }

        public int BR1PlayerBR   { get; set; }
        public int BRMin1
        {
            get
            {
                return bRMin1;
            }
            set
            {
                ChangeStat(28, value, 1);
                bRMin1 = value;
                if (linkedBR)
                {
                    ChangeStat(34, value, 1);
                    bRMin2 = value;
                    ChangeStat(40, value, 1);
                    bRMin3 = value;
                }
            }
        }
        public int BRMax1
        {
            get
            {
                return bRMax1;
            }
            set
            {
                ChangeStat(29, value, 1);
                bRMax1 = value;
                if (linkedBR)
                {
                    ChangeStat(35, value, 1);
                    bRMax2 = value;
                    ChangeStat(41, value, 1);
                    bRMax3 = value;
                }
            }
        }
        public int BR2PlayerBR   { get { return bR1PlayerBR; }   set { ChangeStat(31, value, 1); bR1PlayerBR = value; } }
        public int BRMin2        { get { return bRMin2; }        set { ChangeStat(34, value, 1); bRMin2 = value; } }
        public int BRMax2        { get { return bRMax2; }        set { ChangeStat(35, value, 1); bRMax2 = value; } }
        public int BR3PlayerBR   { get { return bR2PlayerBR; }   set { ChangeStat(37, value, 1); bR2PlayerBR = value; } }
        public int BRMin3        { get { return bRMin3; }        set { ChangeStat(40, value, 1); bRMin3 = value; } }
        public int BRMax3        { get { return bRMax3; }        set { ChangeStat(41, value, 1); bRMax3 = value; } }
        public int BRMaxLevel    { get { return bRMaxLevel; }    set { ChangeStat(43, value, 1); bRMaxLevel = value; } }
        public int BRAddLevelMin { get { return bRAddLevelMin; } set { ChangeStat(44, value, 1); bRAddLevelMin = value; } }
        public int BRAddLevelMax { get { return bRAddLevelMax; } set { ChangeStat(45, value, 1); bRAddLevelMax = value; } }
        public bool LinkedBR
        {
            get
            {
                return linkedBR;
            }
            set
            {
                linkedBR = value;
                if (value)
                {
                    ChangeStat(34, BRMin1, 1);
                    bRMin2 = BRMin1;
                    ChangeStat(40, BRMin1, 1);
                    bRMin3 = BRMin1;
                    ChangeStat(35, BRMax1, 1);
                    bRMax2 = BRMax1;
                    ChangeStat(41, BRMax1, 1);
                    bRMax3 = BRMax1;
                }
            }
        }
        public bool UnlinkedBR => !linkedBR;



        public static void LoadData()
        {
            MonsterFormations.StartBatch();
            MonsterFormations.Clear();

            using (MemoryStream stream = new MemoryStream(File.ReadAllBytes(Files.BattleFile), writable: false))
            {
                TableType tableIndex = TableType.entry_monster_union;
                Changesets instance = Changesets.Instance;

                for (int i = 0; i < 2739; i++)
                {
                    int insideOffset = i * 240;
                    MonsterFormation monsterFormation = new MonsterFormation
                    {
                        Id = i * 5,
                        Name = Names.UnitNames[Names.Id262To36[Names.Id259To262[instance.ReadTableInt16(stream, tableIndex, insideOffset + 26)]]],
                        SubFormations = new BatchObservableCollection<MonsterFormation>(),
                        FileName = Files.BattleFile,
                        Offset = insideOffset
                    };

                    monsterFormation.SubFormations.StartBatch();

                    for (int j = 0; j < 5; j++)
                    {
                        int offset2 = insideOffset + j * 48;
                        short monsterId = instance.ReadTableInt16(stream, tableIndex, offset2 + 26);
                        if (monsterId != -1)
                        {
                            Monster monster = Monster.Monsters[monsterId];
                            bool flag = monster.IsModified || instance.HasTableEntry(TableType.entry_monster_union, offset2 + 28, offset2 + 45);
                            MonsterFormation item = new MonsterFormation
                            {
                                Id = i * 5 + j,
                                Name = Names.UnitNames[Names.Id262To36[Names.Id259To262[monsterId]]],
                                BRMin1 = instance.ReadTableByte(stream, tableIndex, offset2 + 28),
                                BRMax1 = instance.ReadTableByte(stream, tableIndex, offset2 + 29),
                                BR1PlayerBR = 0,
                                BRMin2 = instance.ReadTableByte(stream, tableIndex, offset2 + 34),
                                BRMax2 = instance.ReadTableByte(stream, tableIndex, offset2 + 35),
                                BR2PlayerBR = instance.ReadTableByte(stream, tableIndex, offset2 + 31),
                                BRMin3 = instance.ReadTableByte(stream, tableIndex, offset2 + 40),
                                BRMax3 = instance.ReadTableByte(stream, tableIndex, offset2 + 41),
                                BR3PlayerBR = instance.ReadTableByte(stream, tableIndex, offset2 + 37),
                                BRMaxLevel = instance.ReadTableByte(stream, tableIndex, offset2 + 43),
                                BRAddLevelMin = instance.ReadTableByte(stream, tableIndex, offset2 + 44),
                                BRAddLevelMax = instance.ReadTableByte(stream, tableIndex, offset2 + 45),
                                Monster = monster,
                                FileName = Files.BattleFile,
                                Offset = offset2,
                                _parent = monsterFormation,
                                IsModified = flag
                            };
                            monsterFormation.IsModified |= flag;
                            monsterFormation.SubFormations.Add(item);
                        }
                    }

                    monsterFormation.SubFormations.StopBatch();
                    MonsterFormations.Add(monsterFormation);
                }

                MonsterFormations.StopBatch();
            }
        }


        public override string ToString()
        {
            if (Monster == null)
            {
                return $"{Id} {Name}";
            }
            return $"[{Id}][{Monster.Id}] {Name}";
        }

        /// <summary>
        /// Writes the units after one was swapped, added or removed. The monster number is 2 bytes; the old version wrote 4 and so
        /// overwrote the first BR range with 0. The battle ranks move along with their unit.
        /// </summary>
        public void WriteNewMonsterList()
        {
            for (int i = 0; i < 5; i++)
            {
                int slot = Offset + 48 * i;
                int value = ((i > SubFormations.Count - 1) ? (-1) : SubFormations[i].Monster.Id);
                Changes.UpdateTableEntry("Update Enemy Union " + ToString() + " - Unit " + i, TableType.entry_monster_union, slot + 26, (short)value);
                if (value < 0) continue;
                var unit = SubFormations[i];
                unit._parent = this;
                unit.Offset = slot;
                unit.Id = Id + i;
                unit.WriteRanks();
            }
            IsModified = true;
        }

        private void WriteRanks()
        {
            ChangeStat(28, bRMin1, 1);
            ChangeStat(29, bRMax1, 1);
            ChangeStat(31, bR1PlayerBR, 1);
            ChangeStat(34, bRMin2, 1);
            ChangeStat(35, bRMax2, 1);
            ChangeStat(37, bR2PlayerBR, 1);
            ChangeStat(40, bRMin3, 1);
            ChangeStat(41, bRMax3, 1);
            ChangeStat(43, bRMaxLevel, 1);
            ChangeStat(44, bRAddLevelMin, 1);
            ChangeStat(45, bRAddLevelMax, 1);
        }

        private void ChangeStat(int offset, int value, int length)
        {
            if (FileName != null)
            {
                _parent.IsModified = true;
                IsModified = true;
                int tableChangeOffset = Offset + offset;
                switch (length)
                {
                    case 4:
                        Changes.UpdateTableEntry("Change Stat " + ToString() + "@ " + offset, TableType.entry_monster_union, tableChangeOffset, value);
                        break;
                    case 2:
                        Changes.UpdateTableEntry("Change Stat " + ToString() + "@ " + offset, TableType.entry_monster_union, tableChangeOffset, (short)value);
                        break;
                    default:
                        Changes.UpdateTableEntry("Change Stat " + ToString() + "@ " + offset, TableType.entry_monster_union, tableChangeOffset, (byte)value);
                        break;
                }
            }
        }
    }
}
