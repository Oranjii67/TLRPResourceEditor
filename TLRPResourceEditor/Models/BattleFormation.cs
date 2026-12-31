using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Table 78 (battle_jin_data): 346 formations, 72 bytes each. Every level (I, II, III) and upgrade is a row of its own.
    ///   +0 name, +4 family, +5 level, +6 1 = enemy only, +8 key item that unlocks it (table 136),
    ///   +12 13 trait requirements, +26 first of 5 rows in table 79 (positions), +28 front rank targeting,
    ///   +32 and +34 special effect (table 84, the game always has the same value in both),
    ///   +36 5 members x 7 stat percentages.
    /// All rows match pollyzoid's tabledump. The trait order was checked against published formation requirements.
    /// </summary>
    public class BattleFormation : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public const int RowSize = 72;
        private const int RowCount = 346;
        private const TableType Table = TableType.battle_jin_data;
        private const int OFamily = 4, OLevel = 5, OEnemy = 6, OKeyItem = 8, OTraits = 12, OShape = 26, OFront = 28, OEffect1 = 32, OEffect2 = 34, OStats = 36;

        public static readonly string[] TraitNames =
        {
            "Special", "Not Special", "The Seven", "Male", "Female", "Mitra", "Yama", "Qsiti", "Sovani", "Physical", "Mystic", "Speed", "Recovery"
        };

        /// <summary>In the order of the game's columns (butsu_ap, butsu_ac, mgc_ap, mgc_ac, str, int, spd).</summary>
        public static readonly string[] StatNames = { "Attack", "Defense", "Mystic attack", "Mystic defense", "Strength", "Intellect", "Speed" };

        public const string EnemyCategory = "Enemies and guests";
        public static readonly string[] CategoryNames =
        {
            "General Purpose", "Physical Attack", "Mystic Attack", "Physical Defense", "Mystic Defense", "Speed", "Recovery", "The Seven", EnemyCategory
        };

        public static List<BattleFormation> All { get; private set; } = new List<BattleFormation>();
        private static int startingKeyItem;

        private readonly byte[] row, original;

        private BattleFormation(int id, byte[] now, byte[] raw)
        {
            Id = id;
            row = now;
            original = raw;
            Members = Enumerable.Range(0, 5).Select(m => new FormationMember(this, m)).ToList();
            Traits = Enumerable.Range(0, TraitNames.Length).Select(t => new FormationTrait(this, t)).ToList();
        }

        public int Id { get; }
        public string Name { get; private set; }
        public FormationShape Shape { get; private set; }
        public List<FormationMember> Members { get; }
        public List<FormationTrait> Traits { get; }
        public int Family => original[OFamily];
        public int Level => original[OLevel];
        public bool IsEnemy => original[OEnemy] != 0;
        public bool IsPlayer => !IsEnemy;
        public bool IsModified => !row.SequenceEqual(original);
        public string Display => $"{Name}  [{Id}]" + (IsModified || Shape.IsModified ? " *" : "");
        public override string ToString() => Display;

        public string CategoryName
        {
            get
            {
                if (IsEnemy) return EnemyCategory;
                return Family < 20 ? CategoryNames[0] : Family < 40 ? CategoryNames[1] : Family < 60 ? CategoryNames[2] : Family < 80 ? CategoryNames[3]
                     : Family < 100 ? CategoryNames[4] : Family < 120 ? CategoryNames[5] : Family < 125 ? CategoryNames[6] : CategoryNames[7];
            }
        }

        public static void LoadData(MemoryStream stream)
        {
            var c = Changesets.Instance;
            var shapes = FormationShape.Load(stream);
            var names = GameWords.Formations;
            var list = new List<BattleFormation>(RowCount);
            for (var i = 0; i < RowCount; i++)
            {
                var now = c.ReadTableBytes(stream, Table, i * RowSize, RowSize);
                var raw = new byte[RowSize];
                stream.Seek(Files.TableOffsets[(int)Table] + i * RowSize, SeekOrigin.Begin);
                stream.Read(raw, 0, RowSize);
                var f = new BattleFormation(i, now, raw);
                f.Name = f.IsEnemy ? EnemyName(i) : GameWords.Text(names, BitConverter.ToInt16(raw, 0)) ?? "Formation " + i;
                f.Shape = shapes[BitConverter.ToInt16(raw, OShape) / 5];
                f.Shape.Users.Add(f);
                list.Add(f);
            }
            startingKeyItem = BitConverter.ToInt32(list[0].original, OKeyItem); // Melee Stance
            All = list;
        }

        /// <summary>These rows are all called "Melee Stance" in the game's text; told apart by the game's internal labels.</summary>
        private static string EnemyName(int id)
        {
            if (id < 305) return "Enemy group " + (id == 303 ? "A" : "B") + " (basic)";
            if (id < 329) return $"Enemy group {((id - 305) / 4 % 2 == 0 ? "A" : "B")} {(id - 305) / 8 * 4 + (id - 305) % 4 + 1}";
            if (id == 329) return "Summoned remnant";
            return id < 333 ? "Guest union " + (id - 329) : "Forced position";
        }

        // ---- values ----
        internal int GetStat(int member, int stat) => row[OStats + member * 7 + stat];
        internal void SetStat(int member, int stat, int value) => SetByte(OStats + member * 7 + stat, value, $"position {member + 1} {StatNames[stat]}");
        internal int GetTrait(int trait) => row[OTraits + trait];
        internal void SetTrait(int trait, int value) => SetByte(OTraits + trait, Math.Min(value, 5), "needs " + TraitNames[trait]);

        private void SetByte(int offset, int value, string what)
        {
            value = Math.Max(0, Math.Min(255, value));
            if (row[offset] == value) return;
            Write(offset, new[] { (byte)value }, what);
        }

        /// <summary>Chance in % that enemies aim at a member in the front rank.</summary>
        public int FrontRatio
        {
            get { return BitConverter.ToInt16(row, OFront); }
            set
            {
                value = Math.Max(0, Math.Min(100, value));
                if (value != FrontRatio) Write(OFront, BitConverter.GetBytes((short)value), "front rank targeting");
            }
        }

        public int Effect
        {
            get { return BitConverter.ToInt16(row, OEffect1); }
            set
            {
                if (value == Effect) return;
                Write(OEffect1, BitConverter.GetBytes((short)value), "special effect");
                Write(OEffect2, BitConverter.GetBytes((short)value), "special effect");
            }
        }

        /// <summary>True when the formation is unlocked by the same key item as Melee Stance.</summary>
        public bool NoNeedToFind
        {
            get { return BitConverter.ToInt32(row, OKeyItem) == startingKeyItem; }
            set
            {
                if (value == NoNeedToFind || !CanChangeUnlock) return;
                Write(OKeyItem, BitConverter.GetBytes(value ? startingKeyItem : BitConverter.ToInt32(original, OKeyItem)), "unlocked by");
            }
        }
        public bool CanChangeUnlock => IsPlayer && BitConverter.ToInt32(original, OKeyItem) != startingKeyItem;

        private void Write(int offset, byte[] bytes, string what)
        {
            Array.Copy(bytes, 0, row, offset, bytes.Length);
            Changesets.Instance.UpdateTableEntry($"Change formation [{Id}] {Name}: {what}", Table, Id * RowSize + offset, bytes.Length, bytes);
            NotifyAll();
        }

        // ---- shortcuts ----
        /// <summary>Raises every percentage under 100 to 100.</summary>
        public void RemovePenalties()
        {
            for (var i = 0; i < 35; i++)
                if (row[OStats + i] < 100) SetStat(i / 7, i % 7, 100);
        }

        public void RemoveRequirements()
        {
            for (var t = 0; t < TraitNames.Length; t++) SetTrait(t, 0);
        }

        public void Reset()
        {
            for (var i = 0; i < 35; i++) SetStat(i / 7, i % 7, original[OStats + i]);
            for (var t = 0; t < TraitNames.Length; t++) SetByte(OTraits + t, original[OTraits + t], "needs " + TraitNames[t]);
            FrontRatio = BitConverter.ToInt16(original, OFront);
            Effect = BitConverter.ToInt16(original, OEffect1);
            NoNeedToFind = BitConverter.ToInt32(original, OKeyItem) == startingKeyItem;
        }

        internal void NotifyAll()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
            Members.ForEach(m => m.NotifyAll());
            Traits.ForEach(t => t.NotifyAll());
        }

        public static string Describe(int id, int b)
        {
            var name = $"formation [{id}] {All.FirstOrDefault(f => f.Id == id)?.Name}: ";
            if (b >= OStats && b < OStats + 35) return name + $"position {(b - OStats) / 7 + 1} {StatNames[(b - OStats) % 7]}";
            if (b >= OTraits && b < OTraits + TraitNames.Length) return name + "needs " + TraitNames[b - OTraits];
            return name + (b == OKeyItem ? "unlocked by" : b == OFront ? "front rank targeting" : b == OEffect1 || b == OEffect2 ? "special effect" : "byte " + b);
        }
    }

    /// <summary>The seven percentages of one position.</summary>
    public class FormationMember : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private readonly BattleFormation owner;
        private readonly int index;
        internal FormationMember(BattleFormation owner, int index) { this.owner = owner; this.index = index; }

        public string Title => index == 0 ? "1 (leader)" : (index + 1).ToString();
        public int Attack { get { return owner.GetStat(index, 0); } set { owner.SetStat(index, 0, value); } }
        public int Defense { get { return owner.GetStat(index, 1); } set { owner.SetStat(index, 1, value); } }
        public int MysticAttack { get { return owner.GetStat(index, 2); } set { owner.SetStat(index, 2, value); } }
        public int MysticDefense { get { return owner.GetStat(index, 3); } set { owner.SetStat(index, 3, value); } }
        public int Strength { get { return owner.GetStat(index, 4); } set { owner.SetStat(index, 4, value); } }
        public int Intellect { get { return owner.GetStat(index, 5); } set { owner.SetStat(index, 5, value); } }
        public int Speed { get { return owner.GetStat(index, 6); } set { owner.SetStat(index, 6, value); } }
        internal void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    /// <summary>How many members with one trait the union needs.</summary>
    public class FormationTrait : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private readonly BattleFormation owner;
        private readonly int index;
        internal FormationTrait(BattleFormation owner, int index) { this.owner = owner; this.index = index; }

        public string Name => BattleFormation.TraitNames[index];
        public int Count { get { return owner.GetTrait(index); } set { owner.SetTrait(index, value); } }
        internal void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    /// <summary>
    /// Table 79 (battle_jin_formation): 98 shapes x 5 members, 4 bytes each. +0 rank (0 front, 1 back),
    /// +1 place on a 5x5 grid (high half = row from the front, low half = column). All levels of a formation share a shape.
    /// </summary>
    public class FormationShape
    {
        private const TableType Table = TableType.battle_jin_formation;
        public const int RowSize = 4, Size = 5;

        private readonly int[] place = new int[5], rank = new int[5], originalPlace = new int[5], originalRank = new int[5];
        private readonly int id;
        private FormationShape(int id) { this.id = id; }

        public List<BattleFormation> Users { get; } = new List<BattleFormation>();
        public bool IsModified => !place.SequenceEqual(originalPlace) || !rank.SequenceEqual(originalRank);

        internal static List<FormationShape> Load(MemoryStream stream)
        {
            var list = new List<FormationShape>();
            var raw = new byte[RowSize];
            for (var s = 0; s < 98; s++)
            {
                var shape = new FormationShape(s);
                for (var m = 0; m < 5; m++)
                {
                    var o = (s * 5 + m) * RowSize;
                    var now = Changesets.Instance.ReadTableBytes(stream, Table, o, RowSize);
                    stream.Seek(Files.TableOffsets[(int)Table] + o, SeekOrigin.Begin);
                    stream.Read(raw, 0, RowSize);
                    shape.rank[m] = now[0]; shape.place[m] = now[1];
                    shape.originalRank[m] = raw[0]; shape.originalPlace[m] = raw[1];
                }
                list.Add(shape);
            }
            return list;
        }

        public int RowOf(int member) => place[member] >> 4;
        public int ColumnOf(int member) => place[member] & 15;
        public bool IsFront(int member) => rank[member] == 0;
        /// <summary>The member standing on a square, or -1.</summary>
        public int MemberAt(int row, int column) => Array.IndexOf(place, row << 4 | column);

        /// <summary>Moves a member; whoever stands there swaps places with them.</summary>
        public void Move(int member, int row, int column)
        {
            var other = MemberAt(row, column);
            if (other == member) return;
            var from = place[member];
            SetPlace(member, row << 4 | column);
            if (other >= 0) SetPlace(other, from);
        }

        public void SetFront(int member, bool front) => SetRank(member, front ? 0 : 1);

        public void Reset()
        {
            for (var m = 0; m < 5; m++) { SetPlace(m, originalPlace[m]); SetRank(m, originalRank[m]); }
        }

        private void SetPlace(int m, int value)
        {
            if (place[m] == value) return;
            place[m] = value;
            Write(m, 1, value, "place");
        }

        private void SetRank(int m, int value)
        {
            if (rank[m] == value) return;
            rank[m] = value;
            Write(m, 0, value, "rank");
        }

        private void Write(int m, int offset, int value, string what)
        {
            Changesets.Instance.UpdateTableEntry($"Change formation {Users.FirstOrDefault()?.Name}: position {m + 1} {what}", Table, (id * 5 + m) * RowSize + offset, (byte)value);
            Users.ForEach(u => u.NotifyAll());
        }

        public static string Describe(int row, int b) =>
            $"formation {BattleFormation.All.FirstOrDefault(f => f.Shape.id == row / 5)?.Name}: position {row % 5 + 1} {(b == 0 ? "rank" : "place")}";
    }
}
