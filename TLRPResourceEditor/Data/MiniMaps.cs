using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TLRPResourceEditor.Data
{
    /// <summary>The minimap picture of an area and where it lies in the world.</summary>
    public class MiniMap
    {
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        /// <summary>4 bytes per pixel: blue, green, red, opacity.</summary>
        public byte[] Pixels { get; internal set; }
        /// <summary>World place of the upper left corner. The picture goes right with Y and down against X (north is up).</summary>
        public float WorldX { get; internal set; }
        public float WorldY { get; internal set; }
        /// <summary>Size in world units: across (Y) and down (X).</summary>
        public float WorldWidth { get; internal set; }
        public float WorldHeight { get; internal set; }
    }

    /// <summary>
    /// Area names and minimaps. PLAN\FIELD_DATA\P_FIELD_DATA.upk, object Data_map: 80 bytes per area:
    /// +0 name (text), +4 row of the word table "City Locations", +16/+20 world X/Y of the picture's corner (float),
    /// +32/+36 size in world units, +40/+44 picture package and picture (text). The pictures are DXT1 textures in PLAN\MAP\FIELD\xxx\.
    /// </summary>
    internal static class MiniMaps
    {
        private class Info { public int NameRow; public float X, Y; public int Height, Width; public string Package, Picture; }

        private static Dictionary<string, Info> areas = new Dictionary<string, Info>();

        public static void Load()
        {
            areas = new Dictionary<string, Info>();
            var p = new SmallPackage(File.ReadAllBytes(Path.Combine(Files.CookedPCPath, "PLAN", "FIELD_DATA", "P_FIELD_DATA.upk")));
            var o = p.Find("Data_map");
            if (o < 0) return;
            var d = p.Data;
            o += 32;
            int rows = o + BitConverter.ToInt32(d, o + 12), texts = o + BitConverter.ToInt32(d, o + 20), size = BitConverter.ToUInt16(d, o + BitConverter.ToInt32(d, o + 4) + 2);
            Func<int, string> text = at =>
            {
                if (at < 0) return "";
                var end = Array.IndexOf(d, (byte)0, texts + at);
                return Encoding.ASCII.GetString(d, texts + at, end - texts - at);
            };
            for (var r = rows; r + size <= texts; r += size)
            {
                var info = new Info
                {
                    NameRow = BitConverter.ToInt32(d, r + 4),
                    X = BitConverter.ToSingle(d, r + 16), Y = BitConverter.ToSingle(d, r + 20),
                    Height = BitConverter.ToInt32(d, r + 32), Width = BitConverter.ToInt32(d, r + 36),
                    Package = text(BitConverter.ToInt32(d, r + 40)), Picture = text(BitConverter.ToInt32(d, r + 44)),
                };
                areas[text(BitConverter.ToInt32(d, r))] = info;
            }
        }

        /// <summary>The area's name in the game, or null. level is e.g. BDL_0101_MP1.</summary>
        public static string NameOf(string level)
        {
            Info i;
            return areas.TryGetValue(level.Substring(0, 8), out i) ? GameWords.Text(GameWords.Areas, i.NameRow) : null;
        }

        /// <summary>The minimap of a level, or null if it has none.</summary>
        public static MiniMap Open(string level)
        {
            Info i;
            if (!areas.TryGetValue(level.Substring(0, 8), out i) || i.Picture == "" || i.Width <= 0 || i.Height <= 0) return null;
            var file = Path.Combine(Files.CookedPCPath, "PLAN", "MAP", "FIELD", level.Substring(0, 3), i.Package + ".upk");
            if (!File.Exists(file)) return null;
            var p = new SmallPackage(File.ReadAllBytes(file));
            var o = p.Find(i.Picture);
            if (o < 0) return null;
            int w = p.IntProperty(o, "SizeX"), h = p.IntProperty(o, "SizeY");
            var packed = p.FirstChunk(o);
            if (w <= 0 || h <= 0 || packed == null || packed.Length != w * h / 2) return null;
            return new MiniMap { Width = w, Height = h, Pixels = Dxt1(packed, w, h), WorldX = i.X, WorldY = i.Y, WorldWidth = i.Width, WorldHeight = i.Height };
        }

        private static byte[] Dxt1(byte[] d, int w, int h)
        {
            var r = new byte[w * h * 4];
            var c = new byte[16];
            for (int by = 0, o = 0; by < h; by += 4)
                for (var bx = 0; bx < w; bx += 4, o += 8)
                {
                    int a = BitConverter.ToUInt16(d, o), b = BitConverter.ToUInt16(d, o + 2);
                    var bits = BitConverter.ToUInt32(d, o + 4);
                    Color(a, c, 0);
                    Color(b, c, 4);
                    for (var k = 0; k < 4; k++)
                    {
                        c[8 + k] = (byte)(a > b ? (2 * c[k] + c[4 + k]) / 3 : (c[k] + c[4 + k]) / 2);
                        c[12 + k] = (byte)(a > b ? (c[k] + 2 * c[4 + k]) / 3 : 0);
                    }
                    for (var i = 0; i < 16; i++)
                        Array.Copy(c, (int)(bits >> 2 * i & 3) * 4, r, ((by + i / 4) * w + bx + i % 4) * 4, 4);
                }
            return r;
        }

        private static void Color(int v, byte[] c, int at)
        {
            c[at] = (byte)((v & 31) * 255 / 31);
            c[at + 1] = (byte)((v >> 5 & 63) * 255 / 63);
            c[at + 2] = (byte)((v >> 11) * 255 / 31);
            c[at + 3] = 255;
        }
    }

    /// <summary>Reads objects from the game's small uncompressed packages.</summary>
    internal class SmallPackage
    {
        public byte[] Data { get; }
        private readonly List<string> names = new List<string>();
        private readonly List<KeyValuePair<string, int[]>> objects = new List<KeyValuePair<string, int[]>>();

        public SmallPackage(byte[] file)
        {
            Data = file;
            var s = 16 + I(12);
            int p = I(s + 8), n = I(s + 4);
            for (var i = 0; i < n; i++)
            {
                names.Add(Encoding.ASCII.GetString(file, p + 4, I(p) - 1));
                p += I(p) + 12;
            }
            n = I(s + 12);
            p = I(s + 16);
            for (var i = 0; i < n; i++)
            {
                objects.Add(new KeyValuePair<string, int[]>(names[I(p + 12)], new[] { I(p + 36), I(p + 32) }));
                p += 44 + 12 * I(p + 40);
                p += 8 + 4 * I(p + 4) + 20;
            }
        }

        private int I(int p) => BitConverter.ToInt32(Data, p);

        /// <summary>Position of an object, or -1.</summary>
        public int Find(string name)
        {
            foreach (var o in objects)
                if (string.Equals(o.Key, name, StringComparison.OrdinalIgnoreCase)) return o.Value[0];
            return -1;
        }

        public int IntProperty(int o, string name)
        {
            for (var p = o + 4; ;)
            {
                var n = names[I(p)];
                if (n == "None") return 0;
                var type = names[I(p + 8)];
                if (n == name) return I(p + 24);
                p += 24 + (type == "BoolProperty" ? 4 : I(p + 16) + (type == "StructProperty" ? 8 : 0));
            }
        }

        /// <summary>The first packed block of an object: for a texture its largest picture.</summary>
        public byte[] FirstChunk(int o)
        {
            for (var p = o; p + 16 < Data.Length; p++)
                if (BitConverter.ToUInt32(Data, p) == 0x9E2A83C1) return ScriptPackage.UnpackChunk(Data, p);
            return null;
        }
    }
}
