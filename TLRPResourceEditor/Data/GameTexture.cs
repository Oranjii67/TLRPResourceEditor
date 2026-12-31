using System;
using System.IO;

namespace TLRPResourceEditor.Data
{
    /// <summary>A picture in memory: 4 bytes per pixel, blue, green, red, opacity.</summary>
    public class GamePicture
    {
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        public byte[] Pixels { get; internal set; }
    }

    /// <summary>
    /// Reads Texture2D objects: DXT1, DXT5 and G8. After the properties come the source art (16-byte header) and the sizes of the
    /// picture, largest first: header {flags, unpacked length, stored length, file position}, data, width, height.
    /// Flags: 1 = data is in another file, 0x10 = LZO packed, 0x20 = no data.
    /// </summary>
    internal static class GameTexture
    {
        /// <summary>The largest size of a texture that is not wider or higher than the limit, or null.</summary>
        public static GamePicture Read(GamePackage p, string name, int limit = 4096)
        {
            var o = p.Find(name, "Texture2D");
            return o == null ? null : Read(p, o, limit);
        }

        public static GamePicture Read(GamePackage p, GameObject o, int limit = 4096)
        {
            var d = p.Data;
            int at;
            var format = "PF_Unknown";
            foreach (var x in p.Properties(o, out at))
                if (x.Name == "Format") format = p.NameAt(x.Position);
            at += 16 + (Inline(d, at) ? BitConverter.ToInt32(d, at + 8) : 0);
            var count = BitConverter.ToInt32(d, at);
            at += 4;
            for (var i = 0; i < count; i++)
            {
                int flags = BitConverter.ToInt32(d, at), length = BitConverter.ToInt32(d, at + 4), start = at + 16;
                at = start + (Inline(d, at) ? BitConverter.ToInt32(d, at + 8) : 0);
                int w = BitConverter.ToInt32(d, at), h = BitConverter.ToInt32(d, at + 4);
                var hasData = at > start;
                at += 8;
                if (!hasData || (i < count - 1 && Math.Max(w, h) > limit)) continue;
                var raw = new byte[length];
                if ((flags & 0x10) != 0) raw = ScriptPackage.UnpackChunk(d, start);
                else Array.Copy(d, start, raw, 0, length);
                return Decode(raw, w, h, format);
            }
            return null;
        }

        private static bool Inline(byte[] d, int header) => (BitConverter.ToInt32(d, header) & 0x21) == 0;

        private static GamePicture Decode(byte[] raw, int w, int h, string format)
        {
            var r = new GamePicture { Width = w, Height = h };
            if (format == "PF_DXT1" && raw.Length >= w * h / 2) r.Pixels = Blocks(raw, w, h, false);
            else if (format == "PF_DXT5" && raw.Length >= w * h) r.Pixels = Blocks(raw, w, h, true);
            else if (format == "PF_G8" && raw.Length >= w * h)
            {
                r.Pixels = new byte[w * h * 4];
                for (var i = 0; i < w * h; i++)
                {
                    r.Pixels[4 * i] = r.Pixels[4 * i + 1] = r.Pixels[4 * i + 2] = raw[i];
                    r.Pixels[4 * i + 3] = 255;
                }
            }
            return r.Pixels == null ? null : r;
        }

        private static byte[] Blocks(byte[] d, int w, int h, bool dxt5)
        {
            var r = new byte[w * h * 4];
            var c = new byte[16];
            var alpha = new byte[8];
            for (int by = 0, o = 0; by < h; by += 4)
                for (var bx = 0; bx < w; bx += 4, o += 8)
                {
                    ulong alphaBits = 0;
                    if (dxt5)
                    {
                        alpha[0] = d[o];
                        alpha[1] = d[o + 1];
                        for (var i = 1; i < 7; i++)
                            alpha[i + 1] = (byte)(d[o] > d[o + 1] ? ((7 - i) * d[o] + i * d[o + 1]) / 7
                                : i < 5 ? ((5 - i) * d[o] + i * d[o + 1]) / 5 : i == 5 ? 0 : 255);
                        alphaBits = BitConverter.ToUInt64(d, o) >> 16;
                        o += 8;
                    }
                    int a = BitConverter.ToUInt16(d, o), b = BitConverter.ToUInt16(d, o + 2);
                    var bits = BitConverter.ToUInt32(d, o + 4);
                    Color(a, c, 0);
                    Color(b, c, 4);
                    for (var k = 0; k < 4; k++)
                    {
                        c[8 + k] = (byte)(a > b || dxt5 ? (2 * c[k] + c[4 + k]) / 3 : (c[k] + c[4 + k]) / 2);
                        c[12 + k] = (byte)(a > b || dxt5 ? (c[k] + 2 * c[4 + k]) / 3 : 0);
                    }
                    for (var i = 0; i < 16; i++)
                    {
                        if (by + i / 4 >= h || bx + i % 4 >= w) continue;
                        var to = ((by + i / 4) * w + bx + i % 4) * 4;
                        Array.Copy(c, (int)(bits >> 2 * i & 3) * 4, r, to, 4);
                        if (dxt5) r[to + 3] = alpha[(int)(alphaBits >> 3 * i & 7)];
                    }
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
}
