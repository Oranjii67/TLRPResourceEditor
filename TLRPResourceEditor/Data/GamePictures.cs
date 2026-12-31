using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// Finds the game's own pictures. Nothing is stored in the editor: everything is read from the game folder when it is shown.
    ///
    /// "look" = row of table 262 (character main table, 128 bytes): +12 color version, +108 face number. The row's label often holds the model's name.
    /// MENU\xx\RES_FUNC_DAT_xx.upk lists the picture of each face number (face_menu, face_battle, face_battle_mons) and icon number (icon_item);
    /// the pictures are in MENU\INTER\MENU_9200_00 (portraits), 9200_10 and 9200_51 (narrow faces) and 9100_00 (icons).
    /// A face picture is named after the model: me1v_1_mk0010_2 = CHR\MK0010_00_00.upk.
    /// Equipment (table 127): +4 row of the weapon model list, +6 color version, +16 icon number.
    /// </summary>
    internal static class GamePictures
    {
        // Rows of the weapon model list (table 130)
        private static readonly string[] Weapons = ("WSA010 WSA020 WSA030 WMA010 WMA020 WMA030 WMA040 WMA050 WMA060 WLA010 WLA020 WLA030 WLA040 WXA010 WXA020 WSB010 WSB020 " +
            "WSB030 WMB010 WMB020 WMB030 WLB010 WLB020 WXB010 WSC010 WSC020 WMC010 WMC020 WMC030 WMC040 WLC010 WLC020 WLC030 WXC010 WXC020 WSD010 WSD020 WMD010 " +
            "WMD020 WMD030 WLD010 WLD020 WLD030 WLD040 WXD010 WXD020 WXD030 WSE010 WSE020 WME010 WME020 WME030 WLE010 WLE020 WLE030 WLE040 WXE010 WXE020 WSF010 " +
            "WSF020 WSF030 WMF010 WMF020 WMF030 WMF040 WLF010 WLF020 WXF010 WSG010 WSG020 WMG010 WMG020 WMG030 WLG010 WLG020 WLG030 WXG010 WXG020 WLA050 WLA060 " +
            "WXA030 WMB040 WXC030 WMD040 WLE050 WME040 WSF040 WMA070 WXB020 WSC030 WLD050 WSE030 WMF050 WMG040").Split(' ');

        private const int Looks = 1845, LookSize = 128, Items = 1515, ItemSize = 128;

        private static readonly object gate = new object();
        private static byte[] battle;
        private static string loaded;
        private static string[] lookModels = new string[0];
        private static Dictionary<string, string> pictures = new Dictionary<string, string>();
        private static readonly Dictionary<string, GamePackage> menus = new Dictionary<string, GamePackage>();
        private static readonly Dictionary<string, GamePicture> read = new Dictionary<string, GamePicture>();
        private static readonly List<KeyValuePair<string, GameModel>> models = new List<KeyValuePair<string, GameModel>>();

        /// <summary>Reads the lists, once per game folder and language. file = PLAN_BTL_DT_xx.upk. Never throws: without pictures the editor still works.</summary>
        public static void Load(string file)
        {
            lock (gate)
            {
                if (battle != null && loaded == file) return;
                battle = null;
                menus.Clear();
                read.Clear();
                models.Clear();
                pictures = new Dictionary<string, string>();
                try
                {
                    var battleFile = File.ReadAllBytes(file);
                    lookModels = ReadLookModels(battleFile);
                    var lists = Directory.GetFiles(Path.Combine(Files.CookedPCPath, "MENU"), "RES_FUNC_DAT_*.upk", SearchOption.AllDirectories)
                        .OrderBy(f => f.EndsWith("_US.upk", StringComparison.OrdinalIgnoreCase) ? 0 : 1).First();
                    var p = new GamePackage(lists);
                    foreach (var o in p.Objects.Where(o => o.Name.StartsWith("face_") || o.Name == "icon_item" || o.Name == "icon_skill"))
                        foreach (Match m in Regex.Matches(Encoding.GetEncoding(28591).GetString(p.Data, o.Position, o.Size), "([0-9]+)\0[\\s\\S]{4}icon_\\w+\0[\\s\\S]{4}(me1\\w+)\0"))
                            pictures[o.Name + m.Groups[1].Value] = m.Groups[2].Value;
                    battle = battleFile;
                    loaded = file;
                }
                catch (Exception) { }
            }
        }

        /// <summary>The model code inside each row label of table 262 (labels: name number, suffix; 8 bytes each, right before the rows), if it has a file.</summary>
        private static string[] ReadLookModels(byte[] d)
        {
            int s = 16 + BitConverter.ToInt32(d, 12), count = BitConverter.ToInt32(d, s + 4), p = BitConverter.ToInt32(d, s + 8);
            var names = new string[count];
            for (var i = 0; i < count; i++)
            {
                var n = BitConverter.ToInt32(d, p);
                names[i] = n > 0 ? Encoding.ASCII.GetString(d, p + 4, n - 1) : "";
                p += 12 + (n > 0 ? n : -2 * n);
            }
            var files = new HashSet<string>(Directory.GetFiles(Path.Combine(Files.CookedPCPath, "CHR"), "*_00_00.upk").Select(f => Path.GetFileName(f).Substring(0, 6).ToUpperInvariant()));
            var r = new string[Looks];
            for (var i = 0; i < Looks; i++)
            {
                var n = BitConverter.ToInt32(d, Files.TableOffsets[262] - 8 * (Looks - i));
                if (n < 0 || n >= count) continue;
                foreach (Match m in Regex.Matches(names[n], "[A-Z]{2}[0-9]{4}"))
                    if (files.Contains(m.Value)) r[i] = m.Value;
            }
            return r;
        }

        private static bool IsLook(int look) => battle != null && look >= 0 && look < Looks;

        private static string FacePicture(int look, bool narrow)
        {
            if (!IsLook(look)) return null;
            var face = BitConverter.ToUInt16(battle, Files.TableOffsets[262] + look * LookSize + 108);
            string r;
            if (narrow) return pictures.TryGetValue((face < 1000 ? "face_battle" : "face_battle_mons") + face, out r) ? r : null;
            return face > 0 && face < 1000 && pictures.TryGetValue("face_menu" + face, out r) ? r : null;
        }

        /// <summary>Portrait (128 x 128) of a character. Monsters have none.</summary>
        public static GamePicture Portrait(int look) => Menu("MENU_9200_00_INTER", FacePicture(look, false), 0);

        /// <summary>The narrow face from the battle screen (128 x 24). Every character and monster has one.</summary>
        public static GamePicture Face(int look)
        {
            var name = FacePicture(look, true);
            return Menu("MENU_9200_10_INTER", name, 24) ?? Menu("MENU_9200_51_INTER", name, 24);
        }

        /// <summary>Icon (32 x 32) by the game's icon number, e.g. 11 = sword.</summary>
        public static GamePicture Icon(int number) => Menu("MENU_9100_00_INTER", Lookup("icon_item" + number), 0);

        /// <summary>Icon of an art by the game's icon number (table 72, +8), e.g. 21 = Invocations.</summary>
        public static GamePicture ArtIcon(int number) => Menu("MENU_9100_00_INTER", Lookup("icon_skill" + number), 0);

        /// <summary>Icon number of an item: table number * 65536 + row (as in the drop lists).</summary>
        public static int IconOf(int item)
        {
            if (battle == null || item < 0) return -1;
            int table = item >> 16, row = item & 0xFFFF;
            switch (table)
            {
                case 127: return row < Items ? BitConverter.ToUInt16(battle, Files.TableOffsets[127] + row * ItemSize + 16) : -1;
                case 137: return row < 60 ? BitConverter.ToUInt16(battle, Files.TableOffsets[137] + row * 28 + 6) : -1;
                case 138: return row < 833 ? BitConverter.ToUInt16(battle, Files.TableOffsets[138] + row * 28 + 6) : -1;
                case 139: return row < 394 ? BitConverter.ToUInt16(battle, Files.TableOffsets[139] + row * 64 + 6) : -1;
                case 136: return 71;
                default: return -1;
            }
        }

        private static string Lookup(string key)
        {
            string r;
            return pictures.TryGetValue(key, out r) ? r : null;
        }

        private static GamePicture Menu(string package, string name, int height)
        {
            if (name == null) return null;
            lock (gate)
            {
                GamePicture r;
                if (read.TryGetValue(package + name, out r)) return r;
                try
                {
                    GamePackage p;
                    if (!menus.TryGetValue(package, out p)) menus[package] = p = new GamePackage(Path.Combine(Files.CookedPCPath, "MENU", "INTER", package + ".upk"));
                    r = GameTexture.Read(p, name);
                    if (r != null && height > 0 && r.Height > height)
                    {
                        var cut = new byte[r.Width * height * 4];
                        Array.Copy(r.Pixels, cut, cut.Length);
                        r = new GamePicture { Width = r.Width, Height = height, Pixels = cut };
                    }
                }
                catch (Exception) { r = null; }
                read[package + name] = r;
                return r;
            }
        }

        /// <summary>The 3D model of a character or monster, or null.</summary>
        public static GameModel Creature(int look)
        {
            if (!IsLook(look)) return null;
            var code = lookModels[look];
            if (code == null)
            {
                var m = Regex.Match(FacePicture(look, true) ?? "", "_([a-z]{2}[0-9]{4})_");
                if (!m.Success) return null;
                code = m.Groups[1].Value.ToUpperInvariant();
            }
            return Model(Path.Combine(Files.CookedPCPath, "CHR", code + "_00_00.upk"), code + "_SK_00", battle[Files.TableOffsets[262] + look * LookSize + 12]);
        }

        private static string WeaponCode(int equipment)
        {
            if (battle == null || equipment < 0 || equipment >= Items) return null;
            var model = BitConverter.ToInt16(battle, Files.TableOffsets[127] + equipment * ItemSize + 4);
            return model >= 0 && model < Weapons.Length ? Weapons[model] : null;
        }

        /// <summary>Weapons and shields have a model, accessories only an icon.</summary>
        public static bool HasModel(int equipment) => WeaponCode(equipment) != null;
        public static bool IsShield(int equipment) => (WeaponCode(equipment) ?? "   ")[2] == 'G';

        /// <summary>The 3D model of a weapon or shield, or null.</summary>
        public static GameModel Weapon(int equipment)
        {
            var code = WeaponCode(equipment);
            if (code == null) return null;
            var version = battle[Files.TableOffsets[127] + equipment * ItemSize + 6];
            // WA = swords ... WG = shields, WK and WR = unique and Remnant weapons
            return Model(Path.Combine(Files.CookedPCPath, "CHR", "W" + code[2] + "_000000000.upk"), code + "_SK_00", version)
                ?? Model(Path.Combine(Files.CookedPCPath, "CHR", "WK_000000000.upk"), code + "_SK_00", version)
                ?? Model(Path.Combine(Files.CookedPCPath, "CHR", "WR_000000000.upk"), code + "_SK_00", version);
        }

        private static GameModel Model(string file, string mesh, int version)
        {
            var key = mesh + version + Path.GetFileName(file);
            lock (gate)
            {
                foreach (var m in models)
                    if (m.Key == key) return m.Value;
                GameModel r = null;
                try { r = GameModel.Read(new GamePackage(file), mesh, version); }
                catch (Exception) { }
                models.Add(new KeyValuePair<string, GameModel>(key, r));
                if (models.Count > 20) models.RemoveAt(0);
                return r;
            }
        }
    }
}
