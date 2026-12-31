using System;
using System.Collections.Generic;
using System.Linq;

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// A 3D model of the game (SkeletalMesh, most detailed version, in the pose it is stored in) and a small renderer for it.
    /// Layout after the properties: bounds (7 floats), materials, origin (3 floats), rotation (3 ints), bones (48 bytes each), depth,
    /// then per level of detail: sections {material, chunk, first index, triangles}, indices, three lists of bones, chunks with the vertices.
    /// </summary>
    internal class GameModel
    {
        private class Part { public int First, Triangles; public GamePicture Skin; public bool Cut; public float[] Tint; }

        // per vertex: place (3), direction (3), texture place (2)
        private readonly List<float[]> vertices = new List<float[]>();
        private readonly List<Part> parts = new List<Part>();
        private ushort[] indices;

        /// <summary>version: 0-3 = color version A-D.</summary>
        public static GameModel Read(GamePackage p, string mesh, int version)
        {
            var o = p.Find(mesh, "SkeletalMesh");
            if (o == null) o = p.Objects.FirstOrDefault(x => x.Class == "SkeletalMesh");
            return o == null ? null : new GameModel(p, o, version);
        }

        private GameModel(GamePackage p, GameObject o, int version)
        {
            var d = p.Data;
            int at;
            p.Properties(o, out at);
            Func<int> next = () => { at += 4; return BitConverter.ToInt32(d, at - 4); };
            Func<int> small = () => { at += 2; return BitConverter.ToUInt16(d, at - 2); };
            Action<int> skipList = size => { var n = next(); at += size * n; }; // "at += next()" would forget the count itself
            at += 28;
            var materials = new int[next()];
            for (var i = 0; i < materials.Length; i++) materials[i] = next();
            at += 24;
            skipList(48);
            at += 8; // depth, number of detail levels

            var sections = new int[next()][];
            for (var i = 0; i < sections.Length; i++) sections[i] = new[] { small(), small(), next(), small() };
            at += 4;
            indices = new ushort[next()];
            Buffer.BlockCopy(d, at, indices, 0, indices.Length * 2);
            at += indices.Length * 2;
            skipList(2);
            skipList(2);
            skipList(1);
            for (var chunks = next(); chunks > 0; chunks--)
            {
                at += 4;
                foreach (var size in new[] { 33, 40 }) // held by one bone, by up to four
                    for (var n = next(); n > 0; n--, at += size)
                    {
                        var v = new float[8];
                        for (var k = 0; k < 3; k++)
                        {
                            v[k] = BitConverter.ToSingle(d, at + 4 * k);
                            v[3 + k] = d[at + 20 + k] / 127.5f - 1;
                        }
                        v[6] = BitConverter.ToSingle(d, at + 24);
                        v[7] = BitConverter.ToSingle(d, at + 28);
                        vertices.Add(v);
                    }
                skipList(2);
                at += 12;
            }

            var skins = new Dictionary<int, Part>();
            foreach (var x in sections)
            {
                var material = x[0] < materials.Length ? materials[x[0]] : 0;
                var found = p.Follow(material);
                if (found == null) continue;
                Part skin;
                if (!skins.TryGetValue(material, out skin)) skins[material] = skin = Skin(found.Value.Key, Version(found.Value, version));
                if (skin.Skin != null) parts.Add(new Part { First = x[2], Triangles = x[3], Skin = skin.Skin, Cut = skin.Cut, Tint = skin.Tint });
            }
        }

        /// <summary>The material of another color version: MK0010_A_MAT -> MK0010_C_MAT, if there is one.</summary>
        private static GameObject Version(KeyValuePair<GamePackage, GameObject> material, int version)
        {
            var name = material.Value.Name;
            var i = name.IndexOf("_A_", StringComparison.OrdinalIgnoreCase);
            if (version <= 0 || i < 0) return material.Value;
            var other = name.Substring(0, i + 1) + (char)('A' + version) + name.Substring(i + 2);
            return material.Key.Find(other, "Material") ?? material.Key.Find(other, "MaterialInstanceConstant") ?? material.Value;
        }

        private static Part Skin(GamePackage p, GameObject material)
        {
            var r = new Part();
            int end;
            var textures = new List<KeyValuePair<GamePackage, GameObject>>();
            var properties = p.Properties(material, out end);
            foreach (var x in properties)
                if (x.Name == "ReferencedTextures")
                    for (var i = 0; i < BitConverter.ToInt32(p.Data, x.Position); i++)
                    {
                        var t = p.Follow(BitConverter.ToInt32(p.Data, x.Position + 4 + 4 * i));
                        if (t != null && t.Value.Value.Class == "Texture2D") textures.Add(t.Value);
                    }

            // The color picture: "_DI" in its name, best from this model and of this color version.
            var letter = material.Name.Length > 8 && material.Name[8] == '_' ? material.Name.Substring(6, 3) : "?";
            var colors = textures.Where(t => (Has(t, "_DI") || Has(t, "_MDI")) && !Has(t, "CHRMAT"))
                .OrderByDescending(t => (Same(t.Value.Name, material.Name) ? 4 : 0) + (Has(t, "WEP_CV") ? 0 : 2) + (Has(t, letter) ? 1 : 0)).ThenBy(t => t.Value.Name).ToList();
            if (colors.Count == 0) return r;
            r.Skin = GameTexture.Read(colors[0].Key, colors[0].Value, 512);
            if (r.Skin == null) return r;

            // Holes: hair, cloth edges, feathers
            var channel = 3;
            var mask = Mask(p, properties, ref channel);
            var m = mask == null ? null : GameTexture.Read(mask.Value.Key, mask.Value.Value, 512);
            if (m != null)
            {
                r.Cut = true;
                var holes = 0;
                for (var y = 0; y < r.Skin.Height; y++)
                    for (var x = 0; x < r.Skin.Width; x++)
                    {
                        var v = m.Pixels[(y * m.Height / r.Skin.Height * m.Width + x * m.Width / r.Skin.Width) * 4 + channel];
                        r.Skin.Pixels[(y * r.Skin.Width + x) * 4 + 3] = v;
                        if (v < Hole) holes++;
                    }
                if (holes > 0.97 * r.Skin.Height * r.Skin.Width) r.Cut = false; // read wrongly: better solid than nothing
            }

            // Weapons: color versions B-D are the same picture with a coat of metal on top.
            var coat = textures.Where(t => Has(t, "WEP_CV") && Has(t, "_DI")).Take(1).ToList();
            var c = coat.Count == 0 || coat[0].Value == colors[0].Value ? null : GameTexture.Read(coat[0].Key, coat[0].Value, 32);
            if (c != null)
            {
                r.Tint = new float[3];
                for (var i = 0; i < c.Pixels.Length; i++)
                    if (i % 4 < 3) r.Tint[i % 4] += c.Pixels[i];
                var sum = Math.Max(1, r.Tint.Sum() / 3);
                for (var i = 0; i < 3; i++) r.Tint[i] = 0.25f + 0.75f * r.Tint[i] / sum;
            }
            return r;
        }

        private const int Hole = 85;

        /// <summary>The picture that cuts holes into a see-through material: follows its OpacityMask to the first picture.</summary>
        private static KeyValuePair<GamePackage, GameObject>? Mask(GamePackage p, List<GameProperty> properties, ref int channel)
        {
            foreach (var x in properties)
                if (x.Name == "Parent")
                {
                    var parent = p.Follow(BitConverter.ToInt32(p.Data, x.Position));
                    int end;
                    return parent == null || parent.Value.Value == null ? null : Mask(parent.Value.Key, parent.Value.Key.Properties(parent.Value.Value, out end), ref channel);
                }
            if (!properties.Any(x => x.Name == "BlendMode" && p.NameAt(x.Position) != "BLEND_Opaque")) return null;
            foreach (var x in properties)
                if (x.Name == "OpacityMask" || x.Name == "Opacity") return Sampled(p, p.Inner(x), ref channel, 0);
            return null;
        }

        private static KeyValuePair<GamePackage, GameObject>? Sampled(GamePackage p, List<GameProperty> input, ref int channel, int steps)
        {
            var expression = input.Where(x => x.Name == "Expression").Select(x => p.Follow(BitConverter.ToInt32(p.Data, x.Position))).FirstOrDefault();
            if (expression == null || steps > 12) return null;
            var used = "RGBA".Where(k => input.Any(x => x.Name == "Mask" + k && BitConverter.ToInt32(p.Data, x.Position) != 0)).ToList();
            if (used.Count > 0) channel = "BGRA".IndexOf(used[0]);
            int end;
            var o = expression.Value;
            var inside = o.Key.Properties(o.Value, out end);
            if (o.Value.Class == "MaterialExpressionTextureSample")
                return inside.Where(x => x.Name == "Texture").Select(x => o.Key.Follow(BitConverter.ToInt32(o.Key.Data, x.Position))).FirstOrDefault();
            foreach (var x in inside.Where(x => x.Type == "StructProperty" && x.Name != "Coordinates"))
            {
                var t = Sampled(o.Key, o.Key.Inner(x), ref channel, steps + 1);
                if (t != null) return t;
            }
            return null;
        }

        private static bool Has(KeyValuePair<GamePackage, GameObject> t, string part) => t.Value.Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool Same(string a, string b) => string.Compare(a, 0, b, 0, 6, StringComparison.OrdinalIgnoreCase) == 0;

        /// <summary>Draws the model. turn and tilt in degrees; lying = a weapon, drawn across the picture with its flat side to the front.</summary>
        public GamePicture Render(int width, int height, double turn, double tilt, bool lying)
        {
            const int Fine = 2; // draws larger and shrinks: smooth edges
            int w = width * Fine, h = height * Fine;
            var used = new bool[vertices.Count];
            foreach (var part in parts)
                for (var i = part.First; i < part.First + 3 * part.Triangles; i++) used[indices[i]] = true;

            var axes = new[] { 0, 1, 2 };
            if (lying)
            {
                var size = new float[3];
                for (var k = 0; k < 3; k++)
                {
                    var values = vertices.Where((v, i) => used[i]).Select(v => v[k]).ToList();
                    size[k] = values.Count == 0 ? 0 : values.Max() - values.Min();
                }
                var order = axes.OrderByDescending(k => size[k]).ToArray();
                axes = new[] { order[0], order[2], order[1] };
            }

            // Turn into the camera: x = right, y = up, z = towards the viewer
            double ct = Math.Cos(turn * Math.PI / 180), st = Math.Sin(turn * Math.PI / 180), cl = Math.Cos(tilt * Math.PI / 180), sl = Math.Sin(tilt * Math.PI / 180);
            var points = new float[vertices.Count][];
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (var i = 0; i < points.Length; i++)
            {
                if (!used[i]) continue;
                var v = vertices[i];
                var q = points[i] = new float[6];
                for (var k = 0; k < 6; k += 3)
                {
                    double x = v[k + axes[0]], y = v[k + axes[1]], z = v[k + axes[2]];
                    if (lying) x = -x;
                    double rx = x * ct + y * st, ry = -x * st + y * ct;
                    q[k] = (float)rx;
                    q[k + 1] = (float)(z * cl - ry * sl);
                    q[k + 2] = (float)(ry * cl + z * sl);
                }
                x0 = Math.Min(x0, q[0]); x1 = Math.Max(x1, q[0]);
                y0 = Math.Min(y0, q[1]); y1 = Math.Max(y1, q[1]);
            }
            var result = new GamePicture { Width = width, Height = height, Pixels = new byte[width * height * 4] };
            if (x1 <= x0 || y1 <= y0) return result;
            var scale = Math.Min((w - 8) / (x1 - x0), (h - 8) / (y1 - y0));
            float mx = (x0 + x1) / 2, my = (y0 + y1) / 2;

            var depth = new float[w * h];
            var color = new float[w * h * 3];
            var full = new bool[w * h];
            for (var i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
            foreach (var q in points)
            {
                if (q == null) continue;
                q[0] = w / 2f + (q[0] - mx) * scale;
                q[1] = h / 2f - (q[1] - my) * scale;
                q[2] *= scale;
            }

            foreach (var part in parts)
            {
                var skin = part.Skin;
                for (var t = part.First; t < part.First + 3 * part.Triangles; t += 3)
                {
                    int ia = indices[t], ib = indices[t + 1], ic = indices[t + 2];
                    float[] a = points[ia], b = points[ib], c = points[ic], ua = vertices[ia], ub = vertices[ib], uc = vertices[ic];
                    var area = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1]);
                    if (Math.Abs(area) < 1e-6f) continue;
                    int left = Math.Max(0, (int)Math.Min(a[0], Math.Min(b[0], c[0]))), right = Math.Min(w - 1, (int)Math.Max(a[0], Math.Max(b[0], c[0])) + 1);
                    int top = Math.Max(0, (int)Math.Min(a[1], Math.Min(b[1], c[1]))), bottom = Math.Min(h - 1, (int)Math.Max(a[1], Math.Max(b[1], c[1])) + 1);
                    for (var y = top; y <= bottom; y++)
                        for (var x = left; x <= right; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            var kb = ((px - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (py - a[1])) / area;
                            var kc = ((b[0] - a[0]) * (py - a[1]) - (px - a[0]) * (b[1] - a[1])) / area;
                            var ka = 1 - kb - kc;
                            if (ka < 0 || kb < 0 || kc < 0) continue;
                            var z = ka * a[2] + kb * b[2] + kc * c[2];
                            var o = y * w + x;
                            if (z <= depth[o]) continue;

                            float u = ka * ua[6] + kb * ub[6] + kc * uc[6], v = ka * ua[7] + kb * ub[7] + kc * uc[7];
                            var tx = Math.Min(skin.Width - 1, (int)((u - (float)Math.Floor(u)) * skin.Width));
                            var ty = Math.Min(skin.Height - 1, (int)((v - (float)Math.Floor(v)) * skin.Height));
                            var s = (ty * skin.Width + tx) * 4;
                            if (part.Cut && skin.Pixels[s + 3] < Hole) continue;

                            float nx = ka * a[3] + kb * b[3] + kc * c[3], ny = ka * a[4] + kb * b[4] + kc * c[4], nz = ka * a[5] + kb * b[5] + kc * c[5];
                            var n = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz) + 1e-6f;
                            if (nz < 0) { nx = -nx; ny = -ny; nz = -nz; }
                            // a light from the upper left, a weak one from the right and some light from everywhere
                            var light = 0.55f + 0.85f * Math.Max(0, (-0.45f * nx + 0.6f * ny + 0.66f * nz) / n) + 0.25f * Math.Max(0, (0.8f * nx + 0.6f * nz) / n);
                            depth[o] = z;
                            full[o] = true;
                            for (var k = 0; k < 3; k++) color[3 * o + k] = skin.Pixels[s + k] * light * (part.Tint == null ? 1 : part.Tint[k]);
                        }
                }
            }

            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    float b = 0, g = 0, r = 0;
                    var n = 0;
                    for (var k = 0; k < Fine * Fine; k++)
                    {
                        var o = (y * Fine + k / Fine) * w + x * Fine + k % Fine;
                        if (!full[o]) continue;
                        n++;
                        b += color[3 * o]; g += color[3 * o + 1]; r += color[3 * o + 2];
                    }
                    if (n == 0) continue;
                    var to = (y * width + x) * 4;
                    result.Pixels[to] = Tone(b / n);
                    result.Pixels[to + 1] = Tone(g / n);
                    result.Pixels[to + 2] = Tone(r / n);
                    result.Pixels[to + 3] = (byte)(255 * n / (Fine * Fine));
                }
            return result;
        }

        /// <summary>The game's pictures are dark; this lifts them.</summary>
        private static byte Tone(float v) => (byte)Math.Min(255, 255 * Math.Pow(Math.Min(1, v / 255), 0.72));
    }
}
