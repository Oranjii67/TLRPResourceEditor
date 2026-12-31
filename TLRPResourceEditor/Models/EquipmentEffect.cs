using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    public enum EffectKind { Number, Flag, Race, Family, UnitStatus, UnionStatus, Element }

    /// <summary>One property an effect can have (one column of table 84).</summary>
    public class EffectField
    {
        public int Index { get; internal set; }
        /// <summary>Byte offset inside the 132-byte row.</summary>
        public int Offset { get; internal set; }
        public string Group { get; internal set; }
        public string Label { get; internal set; }
        public EffectKind Kind { get; internal set; }
        /// <summary>Offset of the field this one only makes sense with (race + bonus), or -1.</summary>
        public int Pair { get; internal set; }
        /// <summary>The values behind the game's own +1, +2, ... steps.</summary>
        public int[] Scale { get; internal set; }

        public bool IsChoice => Kind != EffectKind.Number;
        /// <summary>Row references are int16 with -1 = none; everything else is one byte with 0 = none.</summary>
        public bool IsReference => Kind != EffectKind.Number && Kind != EffectKind.Flag;
        public int None => IsReference ? -1 : 0;
        public string Display => Group + ":  " + Label;

        public string ScaleText
        {
            get
            {
                if (Scale.Length == 0) return "";
                return Scale.Length == 1 ? "game uses " + Scale[0] : $"game's +1 to +{Scale.Length} = " + string.Join(" / ", Scale);
            }
        }

        public override string ToString() => Display;
    }

    /// <summary>
    /// Table 84 (battle_specials_impress): 1185 special effects, 132 bytes each. Weapons, shields and accessories
    /// point here with km_add_impress (table 127, +40); some battle arts and formations use the same rows.
    /// Offsets come from the column list stored in the game file itself; all rows match pollyzoid's tabledump.
    ///   +0 km_namen (int16, name shown in game: table 33), +2 km_help, +4... the fields below.
    /// </summary>
    public class EquipmentEffect : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public const int RowSize = 132;
        public const int Count = 1185;
        private const TableType Table = TableType.battle_specials_impress;

        private static EffectField F(int offset, string group, string label, EffectKind kind, int pair, params int[] scale) =>
            new EffectField { Offset = offset, Group = group, Label = label, Kind = kind, Pair = pair, Scale = scale };

        public static readonly EffectField[] Fields =
        {
            F(4, "Stats", "HP", EffectKind.Number, -1, 5, 10, 15, 20, 25, 30, 35, 40, 50),
            F(5, "Stats", "AP", EffectKind.Number, -1, 5, 10, 15, 20, 25, 30, 35, 40, 50),
            F(6, "Stats", "AP charge", EffectKind.Number, -1, 10, 15, 20, 25, 30, 35, 40, 45, 50),
            F(7, "Stats", "Strength", EffectKind.Number, -1, 3, 5, 8, 10, 15),
            F(8, "Stats", "Intellect", EffectKind.Number, -1, 3, 5, 8, 10, 15),
            F(9, "Stats", "Speed", EffectKind.Number, -1, 3, 5, 8, 10, 15),
            F(10, "Stats", "Unique stat", EffectKind.Number, -1, 3, 5, 8, 10, 15),
            F(11, "Wield style", "Two-Handed OK", EffectKind.Flag, -1),
            F(12, "Wield style", "One-Handed OK", EffectKind.Flag, -1),
            F(13, "Wield style", "[One-Handed]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(14, "Wield style", "[Power Grip]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(15, "Wield style", "[Dual Wield]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(16, "Wield style", "[Two-Handed]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(17, "Wield style", "[Quad Wield]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(18, "Wield style", "[Dual Power Grip]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(19, "Wield style", "[Dual Two-Handed]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(20, "Weapon type", "[Sword]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(21, "Weapon type", "[Katana]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(22, "Weapon type", "[Axe]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(23, "Weapon type", "[Hammer]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(24, "Weapon type", "[Spear]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(25, "Weapon type", "[Staff]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(26, "Attack and defense", "[Weapon]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(27, "Attack and defense", "[Physical] Extra Hit", EffectKind.Number, -1, 1, 2, 3, 4, 4),
            F(28, "Attack and defense", "[Mystic] Extra Hit", EffectKind.Number, -1, 1, 2, 3, 4, 4),
            F(29, "Attack and defense", "[Physical] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 16),
            F(30, "Attack and defense", "[Mystic] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 16),
            F(31, "Attack and defense", "[Physical] Evasion", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(32, "Attack and defense", "[Mystic] Evasion", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(33, "Arts", "[Combat Arts]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(34, "Arts", "[Mystic Arts]", EffectKind.Number, -1, 5, 10, 15, 20, 30),
            F(35, "Arts", "[Item Arts]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(36, "Arts", "[Weapon Arts]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(37, "Arts", "[Unique Arts]", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(38, "Battle", "AP Cost Cut", EffectKind.Number, -1, 1, 2, 3, 4, 5),
            F(39, "Battle", "Buff Duration", EffectKind.Number, -1, 1, 2, 3, 4, 5),
            F(40, "Battle", "Debuff duration cut", EffectKind.Number, -1, 1, 2, 3, 4, 5),
            F(42, "Against races", "Race group", EffectKind.Race, 44),
            F(44, "Against races", "Attack bonus vs race group", EffectKind.Number, 42, 5, 8, 10, 12, 15),
            F(46, "Against races", "Monster family", EffectKind.Family, 48),
            F(48, "Against races", "Attack bonus vs monster family", EffectKind.Number, 46, 20),
            F(49, "Damage type", "[Slash] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(50, "Damage type", "[Bludgeon] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(51, "Damage type", "[Maul] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(52, "Damage type", "[Pierce] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(53, "Damage type", "[Slash] Defense", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(54, "Damage type", "[Bludgeon] Defense", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(55, "Damage type", "[Maul] Defense", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(56, "Damage type", "[Pierce] Defense", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(57, "Element", "[Flame] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(58, "Element", "[Thunder] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(59, "Element", "[Frost] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(60, "Element", "[Lytic] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(61, "Element", "[Venom] Attack", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(62, "Element", "[Flame] Defense", EffectKind.Number, -1, 10, 15, 20),
            F(63, "Element", "[Thunder] Defense", EffectKind.Number, -1, 10, 15, 20),
            F(64, "Element", "[Frost] Defense", EffectKind.Number, -1, 10, 15, 20),
            F(65, "Element", "[Lytic] Defense", EffectKind.Number, -1, 10, 15, 20),
            F(66, "Element", "[Venom] Defense", EffectKind.Number, -1, 10, 15, 20),
            F(68, "Element", "Element animation", EffectKind.Element, -1),
            F(70, "Mystic arts", "[Invocations]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(71, "Mystic arts", "[Evocations]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(72, "Mystic arts", "[Hexes]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(73, "Mystic arts", "[Remedies]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(74, "Mystic arts", "[Psionics]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(75, "Mystic arts", "[Wards]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(76, "Mystic arts", "[Arcana]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(77, "Mystic arts", "[Invocations] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(78, "Mystic arts", "[Evocations] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(79, "Mystic arts", "[Hexes] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(80, "Mystic arts", "[Remedies] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(81, "Mystic arts", "[Psionics] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(82, "Mystic arts", "[Wards] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(83, "Mystic arts", "[Arcana] Resist", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(84, "Item arts", "[Herbs]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(85, "Item arts", "[Potions]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(86, "Item arts", "[Lotions]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(87, "Item arts", "[Explosives]", EffectKind.Number, -1, 10, 20, 30, 40, 50),
            F(88, "Item arts", "[Shards]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(89, "Item arts", "[Traps]", EffectKind.Number, -1, 10, 15, 20, 25, 30),
            F(90, "Item arts", "[Herbs] damage taken cut", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(91, "Item arts", "[Potions] damage taken cut", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(92, "Item arts", "[Lotions] damage taken cut", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(93, "Item arts", "[Explosives] damage taken cut", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(94, "Item arts", "[Shards] damage taken cut", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(95, "Item arts", "[Traps] damage taken cut", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(96, "Battle", "Morale Up", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(97, "Battle", "Morale Down", EffectKind.Number, -1, 5, 8, 10, 12, 15),
            F(98, "Battle", "Trigger Rate", EffectKind.Number, -1, 5, 10, 15, 20, 25),
            F(99, "Battle", "[Critical Offense] Success", EffectKind.Number, -1, 3, 5, 8, 12, 15),
            F(100, "Battle", "[Critical Defense] Success", EffectKind.Number, -1, 3, 5, 8, 12, 15),
            F(101, "Battle", "[Added Effect] Occurrence", EffectKind.Number, -1, 2, 3, 5, 8, 10),
            F(102, "Battle", "Poison Resist", EffectKind.Number, -1, 1, 2, 3, 4, 5),
            F(103, "Added effects", "Added Effect [Power Play]", EffectKind.Number, -1, 5, 8, 12, 15, 20),
            F(104, "Added effects", "Added Effect [Slowdown]", EffectKind.Number, -1, 5, 8, 12, 15, 20),
            F(105, "Added effects", "[Power Play] Immunity", EffectKind.Flag, -1),
            F(106, "Added effects", "[Slowdown] Immunity", EffectKind.Flag, -1),
            F(108, "Immunity", "Immunity (unit status)", EffectKind.UnitStatus, -1),
            F(110, "Immunity", "Immunity (union status)", EffectKind.UnionStatus, -1),
            F(112, "Skills", "Unknown skill flag 1", EffectKind.Flag, -1),
            F(113, "Skills", "Unknown skill flag 2", EffectKind.Flag, -1),
            F(114, "Skills", "Unknown skill flag 3", EffectKind.Flag, -1),
            F(115, "Skills", "Skill [No Instakill]", EffectKind.Flag, -1),
            F(116, "Skills", "Skill [Fatal Blow]", EffectKind.Flag, -1),
            F(117, "Skills", "Skill [Side On]", EffectKind.Flag, -1),
            F(118, "Skills", "Skill [Ambush]", EffectKind.Flag, -1),
            F(119, "Skills", "Skill [Hot-Blooded]", EffectKind.Flag, -1),
            F(120, "Skills", "Skill [Esoteric]", EffectKind.Flag, -1),
            F(121, "Skills", "Skill [Survivalist]", EffectKind.Flag, -1),
            F(122, "Skills", "Skill [Medic]", EffectKind.Flag, -1),
            F(123, "Skills", "Skill [Economist]", EffectKind.Flag, -1),
            F(124, "Skills", "Skill [Commander]", EffectKind.Flag, -1),
            F(125, "Skills", "Skill [Duelist]", EffectKind.Flag, -1),
            F(126, "Skills", "Skill [Defender]", EffectKind.Flag, -1),
            F(127, "Skills", "Unknown skill flag 16", EffectKind.Flag, -1),
            F(128, "Battle", "AP charge when damaged", EffectKind.Number, -1, 1, 2, 3, 4, 5),
            F(129, "Battle", "AP charge on termination", EffectKind.Number, -1, 1, 2, 3, 4, 5),
        };

        /// <summary>Effects that battle arts use too (table 72 km_add_impress).</summary>
        private static readonly HashSet<int> UsedByArts = new HashSet<int>
        {
            289, 290, 291, 292, 293, 294, 295, 296, 297, 298, 299, 300, 301, 302, 303, 304, 305, 306, 307, 308, 329, 330,
            331, 332, 333, 334, 335, 336, 337, 338, 339, 340, 341, 342, 343, 344, 345, 346, 347, 348, 349, 350, 351, 352,
            353, 548, 553, 853, 859, 860, 861, 862, 863, 864, 865, 866, 867, 868, 869, 870, 871, 872, 873, 874, 875, 876,
            877, 878, 879, 880, 881, 882, 883, 884, 885, 886, 887, 888, 889, 890, 891
        };

        /// <summary>Effects that formations use too (table 78 km_add_impress_1/2).</summary>
        private static readonly HashSet<int> UsedByFormations = new HashSet<int>
        {
            116, 117, 118, 121, 122, 123, 126, 127, 128, 131, 132, 133, 136, 137, 138, 141, 142, 143, 146, 147, 148, 151,
            152, 153, 156, 157, 158, 161, 162, 163, 166, 167, 168, 171, 172, 173, 176, 177, 178, 181, 182, 183, 186, 187,
            188, 191, 192, 193, 196, 197, 198, 201, 202, 203, 206, 207, 208, 216, 217, 218, 221, 222, 223, 226, 227, 228,
            241, 242, 243, 265, 271, 277, 281, 282, 283, 289, 290, 291, 294, 295, 296, 299, 300, 301, 304, 305, 306, 309,
            310, 311, 314, 315, 316, 319, 320, 321, 324, 325, 326, 379, 380, 381, 384, 385, 386, 389, 390, 391, 394, 395,
            396, 399, 400, 401, 404, 405, 406, 414, 415, 416, 434, 435, 436, 449, 450, 451, 454, 455, 456, 459, 460, 461,
            464, 465, 466, 469, 470, 471, 474, 475, 476, 494, 495, 496, 499, 500, 501, 534, 535, 536, 952, 1183, 1184
        };

        public static List<EquipmentEffect> All { get; private set; } = new List<EquipmentEffect>();

        static EquipmentEffect()
        {
            for (var i = 0; i < Fields.Length; i++)
                Fields[i].Index = i;
        }

        private readonly int[] values = new int[Fields.Length];
        private readonly int[] original = new int[Fields.Length];
        private int nameId, originalNameId;

        private EquipmentEffect(int id) { Id = id; }

        public int Id { get; }
        private int RowOffset => Id * RowSize;

        public static void LoadData(MemoryStream stream)
        {
            var c = Changesets.Instance;
            var data = new byte[RowSize];
            var list = new List<EquipmentEffect>(Count);
            for (var i = 0; i < Count; i++)
            {
                var e = new EquipmentEffect(i);
                var now = c.ReadTableBytes(stream, Table, i * RowSize, RowSize);
                stream.Seek(Files.TableOffsets[(int)Table] + i * RowSize, SeekOrigin.Begin);
                stream.Read(data, 0, RowSize);
                e.nameId = BitConverter.ToInt16(now, 0);
                e.originalNameId = BitConverter.ToInt16(data, 0);
                foreach (var f in Fields)
                {
                    e.values[f.Index] = Decode(now, f);
                    e.original[f.Index] = Decode(data, f);
                }
                list.Add(e);
            }
            All = list;
        }

        private static int Decode(byte[] row, EffectField f) => f.IsReference ? BitConverter.ToInt16(row, f.Offset) : row[f.Offset];

        public static EquipmentEffect Get(int id) => id >= 0 && id < All.Count ? All[id] : null;
        public static EffectField FieldAt(int offset) => Fields.FirstOrDefault(f => f.Offset == offset);

        /// <summary>km_namen: which text the game shows for this effect (1 = none).</summary>
        public int NameId
        {
            get { return nameId; }
            set
            {
                if (value == nameId) return;
                nameId = value;
                Changesets.Instance.UpdateTableEntry($"Change effect [{Id}] text", Table, RowOffset, (short)value);
                Notify("NameId");
                Notify("Display");
            }
        }

        public int GetValue(EffectField f) => values[f.Index];

        public void SetValue(EffectField f, int value)
        {
            value = f.IsReference ? Math.Max(-1, Math.Min(short.MaxValue, value)) : Math.Max(0, Math.Min(255, value));
            if (value == values[f.Index]) return;
            values[f.Index] = value;
            var label = $"Change effect [{Id}] {f.Label}";
            if (f.IsReference)
                Changesets.Instance.UpdateTableEntry(label, Table, RowOffset + f.Offset, (short)value);
            else
                Changesets.Instance.UpdateTableEntry(label, Table, RowOffset + f.Offset, (byte)value);
            Notify("Display");
        }

        public bool Has(EffectField f) => values[f.Index] != f.None;
        /// <summary>True if the row is an empty placeholder: no properties and no text.</summary>
        public bool IsBlank => nameId <= 1 && !Fields.Any(Has);
        public bool IsModified => nameId != originalNameId || !values.SequenceEqual(original);

        /// <summary>Text the game shows, or null when the game shows none.</summary>
        public string GameText => nameId > 1 ? GameWords.Text(GameWords.Effects, nameId) : null;

        /// <summary>"HP +150, [Mystic] Resist +50" built from the values.</summary>
        public string Summary
        {
            get
            {
                var parts = Fields.Where(f => Has(f) && f.Kind != EffectKind.Element).Select(f => f.IsChoice ? ChoiceSummary(f, values[f.Index]) : $"{f.Label} +{values[f.Index]}").ToList();
                return parts.Count == 0 ? "" : string.Join(", ", parts.Take(4)) + (parts.Count > 4 ? ", ..." : "");
            }
        }

        private static string ChoiceSummary(EffectField f, int value) =>
            f.Kind == EffectKind.Flag ? f.Label : f.Kind == EffectKind.UnitStatus || f.Kind == EffectKind.UnionStatus ? "Immunity: " + ValueName(f, value) : "vs " + ValueName(f, value);

        public string Name
        {
            get
            {
                if (GameText != null) return GameText;
                var s = Summary;
                return s.Length > 0 ? s : Id == 0 ? "None" : "(empty)";
            }
        }

        public string Display => $"{Name}  [{Id}]" + (IsModified ? " *" : "");
        public override string ToString() => Display;

        /// <summary>Readable text of a choice value.</summary>
        public static string ValueName(EffectField f, int value)
        {
            if (value == f.None) return f.Kind == EffectKind.Flag ? "No" : "None";
            switch (f.Kind)
            {
                case EffectKind.Flag: return "Yes";
                case EffectKind.Race: case EffectKind.Family: return GameWords.Race(value);
                case EffectKind.UnitStatus: return GameWords.UnitStatus(value);
                case EffectKind.UnionStatus: return GameWords.UnionStatus(value);
                case EffectKind.Element: return value < ElementNames.Length ? ElementNames[value] : "animation " + value;
                default: return value.ToString();
            }
        }

        private static readonly string[] ElementNames = { "Flame", "Thunder", "Frost", "Acid", "Venom" };

        /// <summary>Every value a choice field can take, current value included even if it is unusual.</summary>
        public static List<KeyValuePair<int, string>> Choices(EffectField f, int current)
        {
            IEnumerable<int> ids;
            switch (f.Kind)
            {
                case EffectKind.Flag: ids = new[] { 0, 1 }; break;
                case EffectKind.Race: ids = Enumerable.Range(-1, 18); break;      // 0-16: races and monster groups
                case EffectKind.Family: ids = new[] { -1 }.Concat(Enumerable.Range(17, 32)); break; // 17-48: monster families
                case EffectKind.Element: ids = Enumerable.Range(-1, 6); break;
                case EffectKind.UnitStatus: ids = new[] { -1 }.Concat(Enumerable.Range(0, 64).Where(i => GameWords.Text(GameWords.Statuses, i + 1) != null)); break;
                default: ids = new[] { -1 }.Concat(Enumerable.Range(0, 64).Where(i => GameWords.Text(GameWords.Statuses, i + 65) != null)); break;
            }
            var list = ids.ToList();
            if (!list.Contains(current)) list.Add(current);
            return list.Select(i => new KeyValuePair<int, string>(i, ValueName(f, i))).ToList();
        }

        public List<Equipment> Items => Equipment.Equipments.Where(e => e.Effect == Id).ToList();
        public bool IsUsedByArts => UsedByArts.Contains(Id);
        public bool IsUsedByFormations => UsedByFormations.Contains(Id);

        /// <summary>Puts every value (and the text) of this row back to the original game data.</summary>
        public void ResetToOriginal()
        {
            NameId = originalNameId;
            foreach (var f in Fields)
                SetValue(f, original[f.Index]);
        }

        /// <summary>
        /// Empty placeholder rows of the game (labels st_unit_effect / st_union_effect without a number) that no item,
        /// art, formation or command points to. Own copies of effects are stored there.
        /// </summary>
        private static IEnumerable<int> SpareRows => Enumerable.Range(719, 55).Concat(Enumerable.Range(783, 55));

        public static int SpareCount
        {
            get { var used = new HashSet<int>(Equipment.Equipments.Select(e => e.Effect)); return SpareRows.Count(i => IsSpare(i, used)); }
        }

        private static bool IsSpare(int i, HashSet<int> used) => i < All.Count && All[i].IsBlank && !used.Contains(i);

        /// <summary>Copies this effect into an unused row. Null if there is no unused row left.</summary>
        public EquipmentEffect CopyToSpareRow()
        {
            var used = new HashSet<int>(Equipment.Equipments.Select(e => e.Effect));
            foreach (var i in SpareRows.Where(i => IsSpare(i, used)))
            {
                var copy = All[i];
                copy.NameId = nameId;
                foreach (var f in Fields)
                    copy.SetValue(f, GetValue(f));
                return copy;
            }
            return null;
        }

        /// <summary>Readable name of a changed byte in table 84, for the CSV export.</summary>
        public static string Describe(int row, int b)
        {
            var f = FieldAt(b);
            var e = Get(row);
            return $"effect {(e == null ? "[" + row + "]" : e.Display)}: " + (b == 0 ? "text shown in game" : f != null ? f.Label : "byte " + b);
        }

        private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>
    /// Statuses a weapon can inflict: km_set_status (table 127, +48) = row of table 317 (battle_status_set).
    /// Rows 0-36 each set one status: 0-14 a unit status, 15-36 a union status.
    /// </summary>
    public static class InflictedStatus
    {
        private static readonly int[] UnitRows = { 5, 8, 9, 10, 11, 12, 20, 21, 22, 23, 24, 39, 40, 41, 42 };
        private static readonly int[] UnionRows = { 5, 6, 7, 11, 13, 19, 20, 21, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56 };
        /// <summary>Statuses at least one weapon inflicts in the unmodified game.</summary>
        private static readonly HashSet<int> UsedInGame = new HashSet<int> { 0, 1, 2, 3, 4, 5, 15, 16, 17, 18, 26, 28, 30, 32, 34, 36 };

        public static string Name(int set)
        {
            if (set < 0) return "None";
            if (set < UnitRows.Length) return GameWords.UnitStatus(UnitRows[set]);
            return set - UnitRows.Length < UnionRows.Length ? GameWords.UnionStatus(UnionRows[set - UnitRows.Length]) : "status set " + set;
        }

        /// <summary>None first, then what the game's own weapons use, then the rest.</summary>
        public static List<KeyValuePair<int, string>> Choices()
        {
            var list = new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(-1, "None") };
            var all = Enumerable.Range(0, UnitRows.Length + UnionRows.Length).ToList();
            list.AddRange(all.Where(UsedInGame.Contains).Select(i => new KeyValuePair<int, string>(i, Name(i))));
            list.AddRange(all.Where(i => !UsedInGame.Contains(i)).Select(i => new KeyValuePair<int, string>(i, Name(i) + "  (no weapon in the game uses this)")));
            return list;
        }
    }
}
