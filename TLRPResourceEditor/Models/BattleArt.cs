using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>One editable number of an art (a column of table 72).</summary>
    public class ArtStat
    {
        public int Index { get; internal set; }
        public string Name { get; internal set; }
        public int Offset { get; internal set; }
        public int Length { get; internal set; }
        public int Min { get; internal set; }
        public int Max { get; internal set; }
        public override string ToString() => Name;
    }

    /// <summary>
    /// Table 72 (battle_action_data): 2760 combat, mystic, item, weapon, unique and monster arts, 164 bytes each.
    /// Offsets come from the column list in the game file; every numeric column matches pollyzoid's tabledump.
    /// Each tier (I-V) and version (Nimble, Swift, Mighty, Peerless) of an art is a row of its own.
    /// </summary>
    public class BattleArt : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public const int RowSize = 164;
        private const int RowCount = 2760;
        private const TableType Table = TableType.battle_action_data;
        private const int OSubCategory = 12, OSkillType = 18, OTier = 20, OVersion = 21;

        private static readonly List<ArtStat> stats = new List<ArtStat>();
        private static ArtStat S(string name, int offset, int length = 1, int max = 255, int min = 0)
        {
            var s = new ArtStat { Index = stats.Count, Name = name, Offset = offset, Length = length, Min = min, Max = max };
            stats.Add(s);
            return s;
        }

        // Names after the game's columns: cost_ap, cost_ct, act_range, at_power, at_index, cr_rate, at_rate, rg_rate, ...
        public static readonly ArtStat SAp = S("AP cost", 84);
        public static readonly ArtStat SPower = S("Power", 97);
        public static readonly ArtStat SCritical = S("Critical chance", 100, max: 100);
        public static readonly ArtStat SEffectChance = S("Effect chance", 102, max: 100);
        public static readonly ArtStat STime = S("Time cost", 83);
        public static readonly ArtStat SRange = S("Range", 85);
        public static readonly ArtStat SKnockback = S("Knockback force", 94, 2, 65535);
        public static readonly ArtStat SMorale = S("Morale change", 104, 2, 65535);
        public static readonly ArtStat SAiWeight = S("AI weight", 99);
        public static readonly ArtStat SPowerIndex = S("Power index", 98);
        public static readonly ArtStat SRgRate = S("RG rate", 101, max: 100);
        public static readonly ArtStat SDamageType = S("Damage type", 66, 2, 15, -1);
        public static readonly ArtStat SEffect = S("Special effect", 68, 2, 1184, -1);
        public static readonly ArtStat SElements = S("Elements", 72, 2, 65535);
        public static readonly ArtStat SInflicts = S("Inflicts status", 76, 2, 50, -1);
        public static readonly ArtStat SRemoves = S("Removes status", 78, 2, 50, -1);
        public static readonly ArtStat SItem1 = S("Item 1", 86, 2, 59, -1);
        public static readonly ArtStat SItem1Amount = S("Item 1 amount", 88);
        public static readonly ArtStat SItem2 = S("Item 2", 90, 2, 59, -1);
        public static readonly ArtStat SItem2Amount = S("Item 2 amount", 92);
        public static readonly ArtStat SHit1 = S("Hit 1 damage", 126);
        public static readonly ArtStat SHit2 = S("Hit 2 damage", 127);
        public static readonly ArtStat SHit3 = S("Hit 3 damage", 128);
        public static readonly ArtStat SHit4 = S("Hit 4 damage", 129);
        public static readonly ArtStat SHit5 = S("Hit 5 damage", 130);

        /// <summary>Stats that can be scaled for many arts at once.</summary>
        public static readonly ArtStat[] Scalable = { SPower, SAp, SCritical, SEffectChance, STime, SRange, SKnockback, SMorale };

        /// <summary>The game's own art groups (km_sub_category, table 68).</summary>
        public static readonly string[] CategoryNames =
        {
            "Normal attacks", "One-Handed", "Power Grip", "Dual Wield", "Two-Handed", "Quad Wield", "Dual Power Grip", "Dual Two-Handed",
            "Invocations", "Evocations", "Hexes", "Remedies", "Psionics", "Wards", "Arcana",
            "Herbs", "Potions", "Lotions", "Explosives", "Shards", "Traps",
            "Weapon Arts", "Unique Arts", "Monster Combat Arts", "Monster Mystic Arts", "Conjurations", "Summons"
        };

        public static List<BattleArt> All { get; private set; } = new List<BattleArt>();

        private readonly int[] values = new int[stats.Count];
        private readonly int[] original = new int[stats.Count];

        private BattleArt(int id) { Id = id; }

        public int Id { get; }
        public string Name { get; private set; }
        public int Category { get; private set; }
        public int SkillType { get; private set; }
        public int Version { get; private set; }
        public int Tier { get; private set; }
        public string CategoryName => Category >= 0 && Category < CategoryNames.Length ? CategoryNames[Category] : "Other";
        public bool IsModified => !values.SequenceEqual(original);
        /// <summary>Icon number in the game (km_icon, +8).</summary>
        public int Icon { get; private set; }
        public string Display => $"{Name}  [{Id}]" + (IsModified ? " *" : "");
        public override string ToString() => Display;

        /// <summary>Needs StartingArts (names).</summary>
        public static void LoadData(MemoryStream stream)
        {
            var c = Changesets.Instance;
            var raw = new byte[RowSize];
            var list = new List<BattleArt>(RowCount);
            for (var i = 0; i < RowCount; i++)
            {
                var now = c.ReadTableBytes(stream, Table, i * RowSize, RowSize);
                stream.Seek(Files.TableOffsets[(int)Table] + i * RowSize, SeekOrigin.Begin);
                stream.Read(raw, 0, RowSize);
                var art = new BattleArt(i)
                {
                    Name = i < StartingArts.Actions.Count ? StartingArts.Actions[i].Name.TrimStart('\u2020', '\uFF40', ' ') : "Art #" + i,
                    Category = BitConverter.ToInt16(raw, OSubCategory),
                    SkillType = BitConverter.ToUInt16(raw, OSkillType),
                    Tier = (sbyte)raw[OTier],
                    Version = (sbyte)raw[OVersion],
                    Icon = BitConverter.ToUInt16(raw, 8),
                };
                foreach (var s in stats)
                {
                    art.values[s.Index] = Decode(now, s);
                    art.original[s.Index] = Decode(raw, s);
                }
                // rows without a category are battle messages and script helpers, not arts
                if (art.Category >= 0 && !art.Name.Contains("dummy") && art.Name != "/")
                    list.Add(art);
            }
            All = list;
        }

        private static int Decode(byte[] row, ArtStat s) =>
            s.Length == 1 ? row[s.Offset] : s.Min < 0 ? BitConverter.ToInt16(row, s.Offset) : (int)BitConverter.ToUInt16(row, s.Offset);

        public int Get(ArtStat s) => values[s.Index];

        public void Set(ArtStat s, int value)
        {
            value = Math.Max(s.Min, Math.Min(s.Max, value));
            if (value == values[s.Index]) return;
            values[s.Index] = value;
            var label = $"Change art [{Id}] {Name}: {s.Name}";
            if (s.Length == 1)
                Changesets.Instance.UpdateTableEntry(label, Table, Id * RowSize + s.Offset, (byte)value);
            else if (s.Min < 0)
                Changesets.Instance.UpdateTableEntry(label, Table, Id * RowSize + s.Offset, (short)value);
            else
                Changesets.Instance.UpdateTableEntry(label, Table, Id * RowSize + s.Offset, (ushort)value);
            Notify(null); // all properties
        }

        public int Ap { get { return Get(SAp); } set { Set(SAp, value); } }
        public int Power { get { return Get(SPower); } set { Set(SPower, value); } }
        public int Critical { get { return Get(SCritical); } set { Set(SCritical, value); } }
        public int EffectChance { get { return Get(SEffectChance); } set { Set(SEffectChance, value); } }
        public int Time { get { return Get(STime); } set { Set(STime, value); } }
        public int Range { get { return Get(SRange); } set { Set(SRange, value); } }
        public int Knockback { get { return Get(SKnockback); } set { Set(SKnockback, value); } }
        public int Morale { get { return Get(SMorale); } set { Set(SMorale, value); } }
        public int AiWeight { get { return Get(SAiWeight); } set { Set(SAiWeight, value); } }
        public int PowerIndex { get { return Get(SPowerIndex); } set { Set(SPowerIndex, value); } }
        public int RgRate { get { return Get(SRgRate); } set { Set(SRgRate, value); } }
        public int DamageType { get { return Get(SDamageType); } set { Set(SDamageType, value); } }
        public int Effect { get { return Get(SEffect); } set { Set(SEffect, value); } }
        public int Inflicts { get { return Get(SInflicts); } set { Set(SInflicts, value); } }
        public int Removes { get { return Get(SRemoves); } set { Set(SRemoves, value); } }
        public int Item1 { get { return Get(SItem1); } set { Set(SItem1, value); } }
        public int Item1Amount { get { return Get(SItem1Amount); } set { Set(SItem1Amount, value); } }
        public int Item2 { get { return Get(SItem2); } set { Set(SItem2, value); } }
        public int Item2Amount { get { return Get(SItem2Amount); } set { Set(SItem2Amount, value); } }
        public int Hit1 { get { return Get(SHit1); } set { Set(SHit1, value); } }
        public int Hit2 { get { return Get(SHit2); } set { Set(SHit2, value); } }
        public int Hit3 { get { return Get(SHit3); } set { Set(SHit3, value); } }
        public int Hit4 { get { return Get(SHit4); } set { Set(SHit4, value); } }
        public int Hit5 { get { return Get(SHit5); } set { Set(SHit5, value); } }

        // km_internal_attr_*: same bits as on weapons
        public bool IsFlame { get { return Bit(1); } set { SetBit(1, value); } }
        public bool IsThunder { get { return Bit(2); } set { SetBit(2, value); } }
        public bool IsFrost { get { return Bit(4); } set { SetBit(4, value); } }
        public bool IsAcid { get { return Bit(8); } set { SetBit(8, value); } }
        public bool IsVenom { get { return Bit(16); } set { SetBit(16, value); } }
        private bool Bit(int b) => (Get(SElements) & b) != 0;
        private void SetBit(int b, bool on) => Set(SElements, on ? Get(SElements) | b : Get(SElements) & ~b);

        public void Reset()
        {
            foreach (var s in stats)
                Set(s, original[s.Index]);
        }

        /// <summary>All tiers and versions of the same art (same category and km_skill_type).</summary>
        public bool IsSameArt(BattleArt other) => other.Id == Id || SkillType > 0 && other.SkillType == SkillType && other.Category == Category;

        public static string Describe(int row, int b)
        {
            var art = All.FirstOrDefault(a => a.Id == row);
            var s = stats.FirstOrDefault(x => x.Offset == b);
            return $"art [{row}] {art?.Name}: " + (s != null ? s.Name : "byte " + b);
        }

        private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
