using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>An item an enemy can drop. The game stores it as one number: table * 65536 + row, or -1 for nothing.</summary>
    public class DropItem
    {
        public const string Components = "Components", Consumables = "Consumables", Captured = "Captured monsters",
                            Weapons = "Weapons and shields", Accessories = "Accessories";

        public int Key { get; private set; }
        public string Name { get; private set; }
        public string Category { get; private set; }
        /// <summary>Item level the game's own drops use: 0 for weapons and shields, 99 for everything else.</summary>
        public int Level => Category == Weapons ? 0 : 99;
        public string Display => $"{Name}  [{Key & 0xFFFF}]";
        public override string ToString() => Display;

        public static List<DropItem> All { get; private set; } = new List<DropItem>();
        private static Dictionary<int, DropItem> byKey = new Dictionary<int, DropItem>();
        /// <summary>Raised after the lists were read again (start, language change, mod loaded).</summary>
        public static event Action Loaded;

        /// <summary>Needs Names, GameWords and Equipment.</summary>
        public static void LoadData()
        {
            var list = new List<DropItem>();
            Add(list, 138, Names.ComponentNames, Components);
            Add(list, 137, Names.ConsumableNames, Consumables);
            Add(list, 139, Names.CapturedMonsterNames, Captured);
            foreach (var e in Equipment.Equipments)
            {
                var text = e.ToString();
                list.Add(new DropItem { Key = 127 << 16 | e.Id, Name = Clean(text.Substring(text.IndexOf(']') + 1)), Category = IsAccessory(e.Category) ? Accessories : Weapons });
            }
            All = list;
            byKey = list.ToDictionary(i => i.Key);
            DropSlot.LoadMagazines();
            Loaded?.Invoke();
        }

        /// <summary>Categories 147-159 are the ones table 126 flags as accessories.</summary>
        private static bool IsAccessory(int category) => category >= 147 && category <= 159;

        private static void Add(List<DropItem> list, int table, List<string> names, string category)
        {
            for (var i = 0; i < names.Count; i++)
                list.Add(new DropItem { Key = table << 16 | i, Name = Clean(names[i]), Category = category });
        }

        private static string Clean(string s)
        {
            s = new string((s ?? "").Where(c => !(c < ' ' || c >= '\uE000' && c <= '\uF8FF' || c == '\u20FF' || c == '\uFF20' || c == '\uFFFF')).ToArray()).Trim();
            return s.Length == 0 ? "(no name)" : s;
        }

        public static string NameOf(int key)
        {
            if (key < 0) return "nothing";
            DropItem item;
            if (byKey.TryGetValue(key, out item)) return item.Name;
            return key >> 16 == 136 ? "Key item " + (key & 0xFFFF) : $"Item {key & 0xFFFF} of table {key >> 16}";
        }
    }

    /// <summary>One of the seven drop slots of a monster (table 259 unit_battle_monster, 208 bytes per row).</summary>
    public class DropSlot : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private class Spec { public string Name; public int Item, Level, Amount, Chance = -1, Magazine = -1, Rate = -1, FirstMagazine; }

        private static readonly Spec[] Specs =
        {
            new Spec { Name = "Always",         Item = 144, Level = 148, Amount = 149 },
            new Spec { Name = "Common",         Item = 152, Level = 156, Amount = 157, Rate = 0 },
            new Spec { Name = "Uncommon",       Item = 160, Level = 164, Amount = 165, Rate = 1 },
            new Spec { Name = "Rare",           Item = 168, Level = 172, Amount = 173, Rate = 2 },
            new Spec { Name = "Very rare",      Item = 176, Level = 180, Amount = 181, Rate = 3 },
            new Spec { Name = "With 'Weekly'",  Item = 184, Level = 188, Amount = 189, Chance = 190, Magazine = 192, FirstMagazine = 226 },
            new Spec { Name = "With 'Daily'",   Item = 196, Level = 200, Amount = 201, Chance = 202, Magazine = 204, FirstMagazine = 256 },
        };

        private readonly Monster monster;
        private readonly Spec spec;
        private int key, amount, chance, magazine;

        private DropSlot(Monster monster, Spec spec)
        {
            this.monster = monster;
            this.spec = spec;
        }

        public static List<DropSlot> Load(Monster monster, MemoryStream stream, int rowOffset)
        {
            var c = Changesets.Instance;
            const TableType t = TableType.unit_battle_monster;
            return Specs.Select(s => new DropSlot(monster, s)
            {
                key = c.ReadTableInt32(stream, t, rowOffset + s.Item),
                amount = c.ReadTableByte(stream, t, rowOffset + s.Amount),
                chance = s.Chance < 0 ? 0 : c.ReadTableByte(stream, t, rowOffset + s.Chance),
                magazine = s.Magazine < 0 ? -1 : c.ReadTableInt16(stream, t, rowOffset + s.Magazine),
            }).ToList();
        }

        public string Kind => spec.Name;
        public int Key => key;
        public bool HasItem => key >= 0;
        public string ItemName => DropItem.NameOf(key);

        /// <summary>The chance is stored with the slot (magazine slots); the other slots use the drop rate table.</summary>
        public bool HasOwnChance => spec.Chance >= 0;
        public bool CanEditChance => HasOwnChance && HasItem;
        public bool NeedsMagazine => HasOwnChance && HasItem;

        public int Amount
        {
            get { return HasItem ? amount : 0; }
            set
            {
                value = Math.Max(0, Math.Min(99, value));
                if (!HasItem || value == amount) return;
                amount = value;
                monster.WriteDrop(spec.Amount, amount, 1);
                Notify("Amount");
            }
        }

        public int Chance
        {
            get { return HasItem ? chance : 0; }
            set
            {
                value = Math.Max(0, Math.Min(100, value));
                if (!CanEditChance || value == chance) return;
                chance = value;
                monster.WriteDrop(spec.Chance, chance, 1);
                Notify("Chance");
            }
        }

        public string ChanceText
        {
            get
            {
                if (!HasItem) return "";
                if (HasOwnChance) return "%";
                if (spec.Rate < 0) return "100%";
                var rates = DropRate.Rows.Select(r => r.Rate(spec.Rate)).ToList();
                return rates.Count == 0 ? "" : rates.Min() == rates.Max() ? rates[0] + "%" : $"{rates.Min()}-{rates.Max()}%";
            }
        }

        /// <summary>Key item (table 136) Rush must own for this slot: 226-255 "... Weekly", 256-285 "The Daily ...".</summary>
        public int Magazine
        {
            get { return magazine; }
            set
            {
                if (!NeedsMagazine || value < 0 || value == magazine) return;
                magazine = value;
                monster.WriteDrop(spec.Magazine, magazine, 2);
                Notify("Magazine");
            }
        }

        /// <summary>One list for all slots, so switching slots does not reset the dropdown.</summary>
        public List<KeyValuePair<int, string>> MagazineChoices => magazines;
        private static List<KeyValuePair<int, string>> magazines = new List<KeyValuePair<int, string>>();
        internal static void LoadMagazines() =>
            magazines = Enumerable.Range(226, 60).Select(i => new KeyValuePair<int, string>(i, MagazineName(i))).ToList();

        // Magazines follow the monster families: races 17-46 of table 261.
        private static string MagazineName(int id) => id < 256 ? GameWords.Race(17 + id - 226) + " Weekly" : "The Daily " + GameWords.Race(17 + id - 256);

        public void SetItem(DropItem item)
        {
            var wasEmpty = !HasItem;
            key = item.Key;
            monster.WriteDrop(spec.Item, key, 4);
            monster.WriteDrop(spec.Level, item.Level, 1);
            if (wasEmpty)
            {
                amount = 1;
                monster.WriteDrop(spec.Amount, amount, 1);
                if (HasOwnChance)
                {
                    chance = spec.FirstMagazine == 226 ? 30 : 15; // what the game uses for nearly all monsters
                    monster.WriteDrop(spec.Chance, chance, 1);
                    if (magazine < 0)
                    {
                        // same family as the monster's other magazine slot, if it has one
                        var other = monster.Drops.FirstOrDefault(d => d != this && d.HasOwnChance && d.magazine >= 226 && d.magazine <= 285);
                        magazine = spec.FirstMagazine + (other == null ? 0 : (other.magazine - 226) % 30);
                        monster.WriteDrop(spec.Magazine, magazine, 2);
                    }
                }
            }
            NotifyAll();
        }

        public void Clear()
        {
            if (!HasItem) return;
            key = -1;
            amount = 0;
            monster.WriteDrop(spec.Item, -1, 4);
            monster.WriteDrop(spec.Level, -1, 1);
            monster.WriteDrop(spec.Amount, 0, 1);
            if (HasOwnChance)
            {
                chance = 0;
                magazine = -1;
                monster.WriteDrop(spec.Chance, 0, 1);
                monster.WriteDrop(spec.Magazine, -1, 2);
            }
            NotifyAll();
        }

        public static string Describe(int b)
        {
            foreach (var s in Specs)
            {
                if (b == s.Item) return s.Name + " drop: item";
                if (b == s.Level) return s.Name + " drop: item level";
                if (b == s.Amount) return s.Name + " drop: amount";
                if (b == s.Chance) return s.Name + " drop: chance %";
                if (b == s.Magazine) return s.Name + " drop: magazine needed (key item)";
            }
            return b == 140 ? "gold" : null;
        }

        private void NotifyAll()
        {
            foreach (var n in new[] { "Key", "HasItem", "ItemName", "Amount", "Chance", "ChanceText", "CanEditChance", "NeedsMagazine", "Magazine" })
                Notify(n);
        }

        private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>
    /// Table 98 (define_battle_sys_idodds): 32 loot levels, 16 bytes each. The level rises with the number of enemies
    /// defeated in a battle chain. Applies to every enemy in the game.
    /// </summary>
    public class DropRate : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public const int RowSize = 16;
        private const int RowCount = 32;
        private const TableType Table = TableType.define_battle_sys_idodds;

        public static List<DropRate> Rows { get; private set; } = new List<DropRate>();

        // offset, length: enemies defeated, four rates, bonus rolls, bonus items, gold
        private static readonly int[] Offsets = { 4, 6, 7, 8, 9, 10, 11, 12 };
        private static readonly int[] Lengths = { 2, 1, 1, 1, 1, 1, 1, 2 };
        private static readonly string[] FieldNames = { "enemies for next level", "common %", "uncommon %", "rare %", "very rare %", "bonus rolls", "bonus items per roll", "gold %" };

        private readonly int[] values = new int[8];
        private readonly int[] original = new int[8];

        private DropRate(int level) { Level = level; }

        public int Level { get; }

        public static void LoadData(MemoryStream stream)
        {
            var c = Changesets.Instance;
            var raw = new byte[RowSize];
            var rows = new List<DropRate>();
            for (var i = 0; i < RowCount; i++)
            {
                var row = new DropRate(i);
                var now = c.ReadTableBytes(stream, Table, i * RowSize, RowSize);
                stream.Seek(Files.TableOffsets[(int)Table] + i * RowSize, SeekOrigin.Begin);
                stream.Read(raw, 0, RowSize);
                for (var f = 0; f < Offsets.Length; f++)
                {
                    row.values[f] = Lengths[f] == 2 ? BitConverter.ToUInt16(now, Offsets[f]) : now[Offsets[f]];
                    row.original[f] = Lengths[f] == 2 ? BitConverter.ToUInt16(raw, Offsets[f]) : raw[Offsets[f]];
                }
                rows.Add(row);
            }
            Rows = rows;
        }

        /// <summary>Rate of a rarity: 0 common, 1 uncommon, 2 rare, 3 very rare.</summary>
        public int Rate(int rarity) => values[1 + rarity];

        public int Defeated   { get { return values[0]; } set { Set(0, value, 65535, "Defeated"); } }
        public int Common     { get { return values[1]; } set { Set(1, value, 100, "Common"); } }
        public int Uncommon   { get { return values[2]; } set { Set(2, value, 100, "Uncommon"); } }
        public int Rare       { get { return values[3]; } set { Set(3, value, 100, "Rare"); } }
        public int VeryRare   { get { return values[4]; } set { Set(4, value, 100, "VeryRare"); } }
        public int BonusRolls { get { return values[5]; } set { Set(5, value, 255, "BonusRolls"); } }
        public int BonusItems { get { return values[6]; } set { Set(6, value, 255, "BonusItems"); } }
        public int Gold       { get { return values[7]; } set { Set(7, value, 65535, "Gold"); } }

        private void Set(int field, int value, int max, string name)
        {
            value = Math.Max(0, Math.Min(max, value));
            if (value == values[field]) return;
            values[field] = value;
            var label = $"Drop rates level {Level}: {FieldNames[field]}";
            if (Lengths[field] == 2)
                Changesets.Instance.UpdateTableEntry(label, Table, Level * RowSize + Offsets[field], (ushort)value);
            else
                Changesets.Instance.UpdateTableEntry(label, Table, Level * RowSize + Offsets[field], (byte)value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        /// <summary>Multiplies the four rates of every level (at most 100%).</summary>
        public static void MultiplyAll(double factor)
        {
            foreach (var r in Rows)
            {
                r.Common = Scale(r.Common, factor);
                r.Uncommon = Scale(r.Uncommon, factor);
                r.Rare = Scale(r.Rare, factor);
                r.VeryRare = Scale(r.VeryRare, factor);
            }
        }

        private static int Scale(int rate, double factor) => (int)Math.Min(100, Math.Round(rate * factor, MidpointRounding.AwayFromZero));

        public static void ResetAll()
        {
            foreach (var r in Rows)
            {
                r.Defeated = r.original[0];
                r.Common = r.original[1];
                r.Uncommon = r.original[2];
                r.Rare = r.original[3];
                r.VeryRare = r.original[4];
                r.BonusRolls = r.original[5];
                r.BonusItems = r.original[6];
                r.Gold = r.original[7];
            }
        }

        public static string Describe(int row, int b)
        {
            var f = Array.IndexOf(Offsets, b);
            return $"drop rates level {row}: " + (f >= 0 ? FieldNames[f] : "byte " + b);
        }
    }
}
