using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TLRPResourceEditor.Data
{
    internal class GameObject
    {
        public string Name { get; internal set; }
        public string Class { get; internal set; }
        public int Position { get; internal set; }
        public int Size { get; internal set; }
    }

    internal struct GameProperty
    {
        public string Name;
        public string Type;
        public int Position;
        public int Size;
    }

    /// <summary>Reads the objects of the game's uncompressed packages (CHR, MENU).</summary>
    internal class GamePackage
    {
        public byte[] Data { get; }
        private readonly string[] names;
        private readonly string[] imports;
        private readonly int[] importOwners;
        private readonly string file;
        private readonly Dictionary<string, GamePackage> others;
        private readonly GameObject[] objects;

        public GamePackage(string path) : this(path, new Dictionary<string, GamePackage>(StringComparer.OrdinalIgnoreCase)) { }

        private GamePackage(string path, Dictionary<string, GamePackage> opened)
        {
            others = opened;
            others[Path.GetFileNameWithoutExtension(path)] = this;
            file = path;
            Data = File.ReadAllBytes(path);
            var s = 16 + I(12);
            names = new string[I(s + 4)];
            var p = I(s + 8);
            for (var i = 0; i < names.Length; i++)
            {
                var n = I(p);
                names[i] = n > 0 ? Encoding.ASCII.GetString(Data, p + 4, n - 1) : n < 0 ? Encoding.Unicode.GetString(Data, p + 4, -2 * n - 2) : "";
                p += 12 + (n > 0 ? n : -2 * n);
            }
            imports = new string[I(s + 20)];
            p = I(s + 24);
            importOwners = new int[imports.Length];
            for (var i = 0; i < imports.Length; i++, p += 28)
            {
                importOwners[i] = I(p + 16);
                imports[i] = NameAt(p + 20);
            }
            objects = new GameObject[I(s + 12)];
            var classes = new int[objects.Length];
            p = I(s + 16);
            for (var i = 0; i < objects.Length; i++)
            {
                classes[i] = I(p);
                objects[i] = new GameObject { Name = NameAt(p + 12), Size = I(p + 32), Position = I(p + 36) };
                p += 44 + 12 * I(p + 40);
                p += 8 + 4 * I(p + 4) + 20;
            }
            for (var i = 0; i < objects.Length; i++) objects[i].Class = Reference(classes[i]);
        }

        public IEnumerable<GameObject> Objects => objects;

        private int I(int p) => BitConverter.ToInt32(Data, p);

        /// <summary>The name stored at a position (row in the name list, number).</summary>
        public string NameAt(int p)
        {
            int i = I(p), n = I(p + 4);
            return i < 0 || i >= names.Length ? "?" : n == 0 ? names[i] : names[i] + "_" + (n - 1);
        }

        /// <summary>Name of the object that a reference points to: above 0 in this package, below 0 in another one.</summary>
        public string Reference(int i) => i > 0 && i <= objects.Length ? objects[i - 1].Name : i < 0 && -i <= imports.Length ? imports[-i - 1] : "";

        /// <summary>Follows a reference, also into the other packages of the same folder. Null if it is not there.</summary>
        public KeyValuePair<GamePackage, GameObject>? Follow(int i)
        {
            if (i > 0) return i <= objects.Length ? new KeyValuePair<GamePackage, GameObject>(this, objects[i - 1]) : (KeyValuePair<GamePackage, GameObject>?)null;
            if (i == 0 || -i > imports.Length) return null;
            var owner = i;
            while (importOwners[-owner - 1] < 0) owner = importOwners[-owner - 1];
            var name = imports[-owner - 1];
            GamePackage p;
            if (!others.TryGetValue(name, out p))
            {
                var path = Path.Combine(Path.GetDirectoryName(file), name + ".upk");
                others[name] = p = File.Exists(path) ? new GamePackage(path, others) : null;
            }
            if (p == null) return null;
            foreach (var o in p.objects)
                if (string.Equals(o.Name, imports[-i - 1], StringComparison.OrdinalIgnoreCase)) return new KeyValuePair<GamePackage, GameObject>(p, o);
            return null;
        }

        /// <summary>The properties inside a property of a structured type.</summary>
        public List<GameProperty> Inner(GameProperty x)
        {
            int end;
            return Properties(new GameObject { Name = x.Name, Position = x.Position - 4, Size = x.Size + 4 }, out end);
        }

        public GameObject Find(string name, string type)
        {
            foreach (var o in objects)
                if (o.Class == type && string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)) return o;
            return null;
        }

        /// <summary>The properties of an object. end = where its own data starts.</summary>
        public List<GameProperty> Properties(GameObject o, out int end)
        {
            var r = new List<GameProperty>();
            var p = o.Position + 4;
            for (; ;)
            {
                var name = NameAt(p);
                if (name == "None") break;
                if (name == "?" || p > o.Position + o.Size) throw new InvalidDataException("Unknown object layout: " + o.Name);
                var x = new GameProperty { Name = name, Type = NameAt(p + 8), Size = I(p + 16), Position = p + 24 };
                if (x.Type == "StructProperty") x.Position += 8;
                r.Add(x);
                p = x.Position + (x.Type == "BoolProperty" ? 4 : x.Size);
            }
            end = p + 8;
            return r;
        }
    }
}
