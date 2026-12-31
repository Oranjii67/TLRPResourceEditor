using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Vestris.ResourceLib;

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// Loading and saving the change list outside the editor:
    ///  - the game's Binaries\winmm.dll (what the game actually uses), loaded automatically at startup;
    ///  - .tlrmod files: the same binary change list as inside winmm.dll, for sharing mods;
    ///  - a readable .csv listing of every change.
    /// </summary>
    internal static class ModFiles
    {
        public const string ModFileFilter = "TLR mod (*.tlrmod)|*.tlrmod|All files|*.*";

        /// <summary>Result of the startup load, shown on the Start tab.</summary>
        public static string StartupStatus { get; private set; } = "";

        /// <summary>The game's Binaries folder, found by walking up from CookedPC.</summary>
        public static string FindBinariesFolder()
        {
            if (string.IsNullOrEmpty(Files.CookedPCPath))
                return null;
            var dir = new DirectoryInfo(Files.CookedPCPath);
            while (dir != null)
            {
                var bin = Path.Combine(dir.FullName, "Binaries");
                if (Directory.Exists(bin))
                    return bin;
                dir = dir.Parent;
            }
            return null;
        }

        public static string GameDllPath()
        {
            var bin = FindBinariesFolder();
            return bin == null ? null : Path.Combine(bin, "winmm.dll");
        }

        /// <summary>
        /// Loads the change list from the game's current winmm.dll so the editor starts from what the game uses.
        /// Never throws; the outcome is in StartupStatus.
        /// </summary>
        public static void AutoLoadFromGame()
        {
            try
            {
                var dll = GameDllPath();
                if (dll == null || !File.Exists(dll))
                {
                    StartupStatus = "No mod installed yet (no winmm.dll in the game's Binaries folder). Starting from the original game data.";
                    return;
                }
                if (LoadFromDll(dll, merge: false))
                {
                    var n = Changesets.Instance.TableChangeCount;
                    StartupStatus = $"Loaded {n} change{(n == 1 ? "" : "s")} from the installed mod ({dll}). What you see in the tabs is what the game uses.";
                }
                else
                    StartupStatus = "The installed winmm.dll has no editor changes in it. Starting from the original game data.";
            }
            catch (Exception ex)
            {
                StartupStatus = "Could not read the installed winmm.dll (" + ex.Message + "). Starting from the original game data.";
            }
        }

        public static bool LoadFromDll(string dllPath, bool merge)
        {
            using (var info = new ResourceInfo())
            {
                info.Load(dllPath);
                var data = ((GenericResource)info.Resources[new ResourceId("SETTINGS")][0]).Data;
                return LoadFromBytes(data, merge);
            }
        }

        public static bool LoadFromBytes(byte[] data, bool merge)
        {
            using (var input = new MemoryStream(data))
            using (var reader = new BinaryReader(input))
                return Changesets.Instance.Unfreeze(reader, merge);
        }

        /// <summary>Writes the current change list as a .tlrmod file (same format as inside winmm.dll).</summary>
        public static void SaveModFile(string path)
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream))
                Changesets.Instance.Freeze(writer);
        }

        public static bool LoadModFile(string path, bool merge) => LoadFromBytes(File.ReadAllBytes(path), merge);

        // Row sizes of the tables the editor knows, to describe changes as "row N, byte M".
        private static readonly Dictionary<TableType, int> RowSizes = new Dictionary<TableType, int>
        {
            { TableType.entry_monster_union, 240 },
            { TableType.entry_party_set, 12 },
            { TableType.equipment_data, 128 },
            { TableType.battle_action_data, Models.BattleArt.RowSize },
            { TableType.battle_jin_data, Models.BattleFormation.RowSize },
            { TableType.battle_jin_formation, Models.FormationShape.RowSize },
            { TableType.define_battle_sys_idodds, Models.DropRate.RowSize },
            { TableType.battle_specials_impress, Models.EquipmentEffect.RowSize },
            { TableType.unit_battle_monster, 208 },
            { TableType.unit_battle_pc, 232 },
            { TableType.unit_growth_party_talkmes, 136 },
            { TableType.unit_growth_aim_weapon, 100 },
            { TableType.define_battle_sys_aim_eq, 4 },
            { TableType.unit_action_arts, 40 },
            { TableType.unit_action_magic, 24 },
            { TableType.unit_action_item, 24 },
        };

        /// <summary>Writes every change as a readable CSV (one line per change, latest value per field).</summary>
        public static void ExportCsv(string path)
        {
            var c = Changesets.Instance;
            var sb = new StringBuilder();
            sb.AppendLine("table_id,table_name,offset,row,byte_in_row,length,hex,value,description");
            sb.AppendLine($"-,player_speed,,,,,,{(c.Speed).ToString("0.0", CultureInfo.InvariantCulture)}%,Player run speed");
            sb.AppendLine($"-,battle_turbo,,,,,,{c.BattleSpeed}%,Battle turbo multiplier");

            // Keep only the latest change per (table, offset), in table/offset order.
            var latest = new Dictionary<Tuple<int, int>, Changeset>();
            foreach (var ch in c.Where(x => x.Type == ChangesetType.Table))
                latest[Tuple.Create(ch.TableIndex, ch.TableChangeOffset)] = ch;

            foreach (var ch in latest.Values.OrderBy(x => x.TableIndex).ThenBy(x => x.TableChangeOffset))
            {
                var type = (TableType)ch.TableIndex;
                var name = Enum.IsDefined(typeof(TableType), type) ? type.ToString() : "table_" + ch.TableIndex;
                int rowSize;
                var row = RowSizes.TryGetValue(type, out rowSize) ? (ch.TableChangeOffset / rowSize).ToString() : "";
                var inRow = rowSize > 0 ? (ch.TableChangeOffset % rowSize).ToString() : "";
                var bytes = ch.TableChangeBytes.Take(ch.TableChangeLength).ToArray();
                var hex = BitConverter.ToString(bytes).Replace("-", " ");
                string value = "";
                if (bytes.Length == 1) value = bytes[0].ToString();
                else if (bytes.Length == 2) value = BitConverter.ToInt16(bytes, 0).ToString();
                else if (bytes.Length == 4) value = BitConverter.ToInt32(bytes, 0).ToString();
                var description = rowSize > 0 ? Describe(type, ch.TableChangeOffset / rowSize, ch.TableChangeOffset % rowSize) : null;
                sb.AppendLine(string.Join(",", ch.TableIndex, name, ch.TableChangeOffset, row, inRow, bytes.Length, hex, value, Csv(description ?? ch.Label)));
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        private static readonly Dictionary<int, string> EquipmentFields = new Dictionary<int, string>
        {
            { 20, "buy price" }, { 24, "sell price" }, { 28, "break cost" }, { 32, "cannot be sold" }, { 33, "cannot be broken down" },
            { 38, "attack attribute" }, { 40, "effect id" }, { 44, "element / instakill flags" }, { 48, "inflicts status" }, { 56, "burden" }, { 57, "ATK" }, { 58, "MYS" }, { 59, "DEF" }, { 60, "M.DEF" },
            { 61, "evasion" }, { 62, "mystic evasion" }, { 63, "crit hit %" }, { 64, "crit hit success %" }, { 65, "crit defense %" },
            { 66, "crit defense success %" }, { 109, "equipment rank" }, { 110, "never requested" },
        };
        private static readonly Dictionary<int, string> CharacterFields = new Dictionary<int, string>
        {
            { 10, "class" }, { 106, "combat art set" }, { 108, "mystic art set" }, { 110, "item art set" },
            { 12, "starting BR" }, { 16, "HP" }, { 20, "AP" }, { 24, "AP charge" }, { 25, "strength" }, { 26, "intellect" }, { 27, "speed" },
            { 30, "unique" }, { 31, "tension" }, { 214, "equipment focus path" }, { 220, "focus balanced unlocked" },
            { 221, "focus physical unlocked" }, { 222, "focus mystic unlocked" }, { 223, "stop equipment requests at BR" },
        };
        private static readonly Dictionary<int, string> MonsterFields = new Dictionary<int, string>
        {
            { 4, "rare" }, { 5, "boss" }, { 12, "HP" }, { 16, "AP" }, { 20, "AP charge" }, { 21, "strength" }, { 22, "intellect" },
            { 23, "speed" }, { 26, "unique" }, { 27, "tension" }, { 92, "slash defense" }, { 93, "bludgeon defense" }, { 94, "maul defense" },
            { 95, "pierce defense" }, { 96, "flame defense" }, { 97, "thunder defense" }, { 98, "frost defense" }, { 99, "acid defense" },
            { 100, "venom defense" }, { 108, "equipment 1" }, { 114, "equipment 2" },
        };
        private static readonly Dictionary<int, string> UnionUnitFields = new Dictionary<int, string>
        {
            { 26, "monster" }, { 28, "default BR min" }, { 29, "default BR max" }, { 31, "second range from player BR" },
            { 34, "second BR min" }, { 35, "second BR max" }, { 37, "third range from player BR" }, { 40, "third BR min" },
            { 41, "third BR max" }, { 43, "max BR" }, { 44, "bonus BR min" }, { 45, "bonus BR max" },
        };

        /// <summary>Human-readable name of a changed field, e.g. "[111] Combat Rapier: ATK". Null if unknown.</summary>
        private static string Describe(TableType type, int row, int b)
        {
            string field;
            switch (type)
            {
                case TableType.equipment_data:
                    var item = row < Models.Equipment.Equipments.Count ? Models.Equipment.Equipments[row].ToString() : "item " + row;
                    return item + ": " + (EquipmentFields.TryGetValue(b, out field) ? field : "byte " + b);
                case TableType.battle_jin_data:
                    return Models.BattleFormation.Describe(row, b);
                case TableType.battle_jin_formation:
                    return Models.FormationShape.Describe(row, b);
                case TableType.battle_action_data:
                    return Models.BattleArt.Describe(row, b);
                case TableType.define_battle_sys_idodds:
                    return Models.DropRate.Describe(row, b);
                case TableType.battle_specials_impress:
                    return Models.EquipmentEffect.Describe(row, b);
                case TableType.unit_battle_pc:
                    var unit = row < Models.Unit.Units.Count ? Models.Unit.Units[row].ToString() : "character " + row;
                    return unit + ": " + (CharacterFields.TryGetValue(b, out field) ? field : "byte " + b);
                case TableType.unit_battle_monster:
                    var mon = row < Models.Monster.Monsters.Count ? Models.Monster.Monsters[row].ToString() : "monster " + row;
                    return mon + ": " + (MonsterFields.TryGetValue(b, out field) ? field : Models.DropSlot.Describe(b) ?? "byte " + b);
                case TableType.entry_monster_union:
                    return $"enemy union {row * 5}, unit {b / 48 + 1}: " + (UnionUnitFields.TryGetValue(b % 48, out field) ? field : "byte " + (b % 48));
                case TableType.unit_growth_aim_weapon:
                    if (b < 4) return $"focus path row {row}: type";
                    var k = (b - 4) / 6; var f = (b - 4) % 6;
                    return $"focus path row {row}, step {k + 1}: " + (f == 0 ? "at BR" : f == 2 ? "main-hand id" : f == 4 ? "off-hand id" : "byte " + f);
                case TableType.define_battle_sys_aim_eq:
                    return "equipment requests: " + (b == 0 ? "forced change" : b == 1 ? "cooldown (battles)" : b == 2 ? "physical shift" : b == 3 ? "mystic shift" : "byte " + b);
                case TableType.entry_party_set:
                    return $"guest party set row {row}: " + (b == 6 ? "formation" : "byte " + b);
                case TableType.unit_action_arts:
                    return Models.StartingArts.Describe(Models.ArtKind.Combat, row * 40 + b);
                case TableType.unit_action_magic:
                    return Models.StartingArts.Describe(Models.ArtKind.Mystic, row * 24 + b);
                case TableType.unit_action_item:
                    return Models.StartingArts.Describe(Models.ArtKind.Item, row * 24 + b);
                case TableType.unit_growth_party_talkmes:
                    return Models.Talk.UsersOf(row) + ": " + (b == 42 ? "mystic art question BR" : b == 46 ? "mystic art" : b == 66 ? "item art question BR" : b == 70 ? "item art"
                        : b == Models.Talk.FocusBR1Offset ? "1st focus question BR" : b == Models.Talk.FocusBR2Offset ? "2nd focus question BR" : "party talk byte " + b);
                default:
                    return null;
            }
        }

        private static string Csv(string s)
        {
            s = s ?? "";
            return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }
}
