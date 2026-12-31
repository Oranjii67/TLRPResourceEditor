using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TLRPResourceEditor.Data
{
    /// <summary>A place in a level, in the game's units.</summary>
    public struct Spot
    {
        public float X, Y, Z;
        public Spot(float x, float y, float z) { X = x; Y = y; Z = z; }
        public double DistanceTo(Spot o) => Math.Sqrt((X - o.X) * (double)(X - o.X) + (Y - o.Y) * (double)(Y - o.Y) + (Z - o.Z) * (double)(Z - o.Z));
    }

    /// <summary>
    /// Reads a field level (MAP\FIELD\xxx\xxx_nnnn_MP1.tlr) and adds monster markers to it. A marker is an actor of class
    /// RushPawnFieldDummyE2s / E2l with an id (m_DummyID) and two components. The game gives every marker the first row of
    /// the map's ene_set list with the same area and id whose condition is met, so one marker shows one monster.
    /// New markers are copies of an existing one. All data keeps its order; it only moves back because the tables in front grow.
    /// </summary>
    internal class LevelPackage
    {
        private class Entry { public int Pos, Length, Class, Outer, Name, Number, Size, Offset; }
        private class Prop { public string Name, Type; public int Value; }

        /// <summary>Objects that contain their own position in the file (texture, sound and collision data).</summary>
        private static readonly HashSet<string> SelfAddressed = new HashSet<string> { "Texture2D", "SoundNodeWave", "StaticMesh" };
        private const int ChunkSize = 0x100000;
        /// <summary>Path points lie this much lower than the monster markers next to them.</summary>
        private const float PathToMarker = 37;

        private readonly byte[] file, d;
        private readonly int summary, chunkTable, exportOffset, dependsOffset, headerSize;
        private readonly List<string> names = new List<string>();
        private readonly List<int> importNames = new List<int>();
        private readonly List<Entry> exports = new List<Entry>();
        private readonly int template = -1;

        /// <summary>Monster markers: id to place.</summary>
        public Dictionary<int, Spot> Markers { get; } = new Dictionary<int, Spot>();
        /// <summary>Points of the monsters' walking paths, at marker height.</summary>
        public List<Spot> PathPoints { get; } = new List<Spot>();
        public bool CanAdd => template >= 0 && PathPoints.Count > 0;

        public LevelPackage(byte[] file)
        {
            this.file = file;
            d = new ScriptPackage(file).Data;
            summary = 16 + BitConverter.ToInt32(file, 12);
            headerSize = BitConverter.ToInt32(file, 8);
            int nameCount = At(file, 1), nameOffset = At(file, 2), exportCount = At(file, 3);
            exportOffset = At(file, 4);
            int importCount = At(file, 5), importOffset = At(file, 6);
            dependsOffset = At(file, 7);
            var p = summary + 48;
            chunkTable = p + 4 + 12 * BitConverter.ToInt32(file, p) + 16;

            p = nameOffset;
            for (var i = 0; i < nameCount; i++)
            {
                var n = BitConverter.ToInt32(d, p);
                names.Add(n >= 0 ? Encoding.ASCII.GetString(d, p + 4, Math.Max(0, n - 1)) : Encoding.Unicode.GetString(d, p + 4, -2 * n - 2));
                p += 4 + (n >= 0 ? n : -2 * n) + 8;
            }
            for (var i = 0; i < importCount; i++)
                importNames.Add(BitConverter.ToInt32(d, importOffset + 28 * i + 20));
            p = exportOffset;
            for (var i = 0; i < exportCount; i++)
            {
                var e = new Entry { Pos = p, Class = I(p), Outer = I(p + 8), Name = I(p + 12), Number = I(p + 16), Size = I(p + 32), Offset = I(p + 36) };
                p += 44 + 12 * I(p + 40);
                p += 8 + 4 * I(p + 4) + 20;
                e.Length = p - e.Pos;
                exports.Add(e);
            }
            if (nameOffset != chunkTable + 4 || p != dependsOffset || headerSize != dependsOffset + 4 * exportCount || exports.Where(e => e.Size > 0).Min(e => e.Offset) != headerSize)
                throw new InvalidDataException("This level is not built the way the editor expects.");

            for (var i = 0; i < exports.Count; i++)
            {
                var type = ClassOf(exports[i]);
                if (type == "RushFieldPathNodeMove")
                {
                    var place = Place(Properties(exports[i]));
                    if (place.HasValue) PathPoints.Add(new Spot(place.Value.X, place.Value.Y, place.Value.Z + PathToMarker));
                }
                else if (type.StartsWith("RushPawnFieldDummyE"))
                {
                    var props = Properties(exports[i]);
                    var id = props.FirstOrDefault(q => q.Name == "m_DummyID");
                    var place = Place(props);
                    if (id == null || !place.HasValue) continue;
                    Markers[I(id.Value)] = place.Value;
                    if (template < 0) template = i;
                }
            }
        }

        private int I(int position) => BitConverter.ToInt32(d, position);
        private int At(byte[] data, int field) => BitConverter.ToInt32(data, summary + 4 * field);
        private string Name(int index) => index >= 0 && index < names.Count ? names[index] : "";
        private string ClassOf(Entry e) => e.Class > 0 ? Name(exports[e.Class - 1].Name) : e.Class < 0 ? Name(importNames[-e.Class - 1]) : "Class";

        private Spot? Place(List<Prop> props)
        {
            var p = props.FirstOrDefault(q => q.Name == "Location");
            return p == null ? (Spot?)null : new Spot(BitConverter.ToSingle(d, p.Value), BitConverter.ToSingle(d, p.Value + 4), BitConverter.ToSingle(d, p.Value + 8));
        }

        /// <summary>The property list of an object. Actors store some state in front of it, whose length varies.</summary>
        private List<Prop> Properties(Entry e)
        {
            for (var skip = 0; skip < 60; skip += 2)
            {
                var list = new List<Prop>();
                var p = e.Offset + skip;
                var end = e.Offset + e.Size;
                while (p + 8 <= end)
                {
                    if (I(p) < 0 || I(p) >= names.Count || I(p + 4) < 0 || I(p + 4) > 5000) break;
                    var name = Name(I(p));
                    p += 8;
                    if (name == "None")
                    {
                        if (list.Count > 0) { start = list[0].Value; return list; }
                        break;
                    }
                    if (p + 16 > end || !Name(I(p)).EndsWith("Property")) break;
                    var type = Name(I(p));
                    var size = I(p + 8);
                    p += 16;
                    if (size < 0 || p + size > end) break;
                    if (type == "StructProperty") p += 8;
                    if (type == "BoolProperty") size = 4;
                    list.Add(new Prop { Name = name, Type = type, Value = p });
                    p += size;
                }
            }
            return new List<Prop>();
        }
        private int start; // position of the first value of the last list read; the list itself begins 24 bytes earlier (32 for structs)

        /// <summary>The level file with extra markers. Throws if anything looks unusual.</summary>
        public byte[] WithMarkers(IEnumerable<KeyValuePair<int, Spot>> added)
        {
            var list = added.ToList();
            if (list.Count == 0) return (byte[])file.Clone();
            if (template < 0) throw new InvalidDataException("This level has no monster marker to copy.");

            var actor = exports[template];
            var parts = exports.Where(e => e.Outer == template + 1).ToList();
            var level = exports.Single(e => ClassOf(e) == "Level");
            if (Name(I(level.Offset + 4)) != "None" || I(level.Offset + 12) != exports.IndexOf(level) + 1)
                throw new InvalidDataException("The level's object list is not where the editor expects it.");
            var actorCount = I(level.Offset + 16);

            var tableGrowth = list.Count * (actor.Length + parts.Sum(e => e.Length));
            var perMarker = 1 + parts.Count;
            var shift = tableGrowth + 4 * perMarker * list.Count; // export table and dependency table
            var levelGrowth = 4 * list.Count;
            Func<int, int> moved = o => o + shift + (o > level.Offset ? levelGrowth : 0);

            var output = new MemoryStream();
            // ---- names, imports, exports ----
            output.Write(d, 0, dependsOffset);
            var data = new MemoryStream(); // the new objects
            var dataStart = d.Length + shift + levelGrowth;
            var number = exports.Where(e => e.Name == actor.Name).Max(e => e.Number);
            var next = exports.Count + 1;
            foreach (var marker in list)
            {
                var self = next;
                var newRefs = new Dictionary<int, int>(); // old component -> new component
                for (var i = 0; i < parts.Count; i++) newRefs[exports.IndexOf(parts[i]) + 1] = self + 1 + i;
                next += perMarker;

                var body = Copy(actor.Offset, actor.Size);
                var props = Properties(actor);
                var first = props[0].Type == "StructProperty" ? start - 32 : start - 24;
                Set(body, first - 4 - actor.Offset, -1); // network index
                foreach (var q in props)
                {
                    var at = q.Value - actor.Offset;
                    if (q.Name == "m_DummyID") Set(body, at, marker.Key);
                    if (q.Type == "ObjectProperty" || q.Type == "ComponentProperty")
                    {
                        int to;
                        if (newRefs.TryGetValue(I(q.Value), out to)) Set(body, at, to);
                    }
                    if (q.Name == "Location")
                    {
                        BitConverter.GetBytes(marker.Value.X).CopyTo(body, at);
                        BitConverter.GetBytes(marker.Value.Y).CopyTo(body, at + 4);
                        BitConverter.GetBytes(marker.Value.Z).CopyTo(body, at + 8);
                    }
                }
                var entry = Copy(actor.Pos, actor.Length);
                Set(entry, 16, ++number);
                Set(entry, 36, dataStart + (int)data.Length);
                for (var i = 0; i < I(actor.Pos + 40); i++) // component map, counted from 0
                {
                    int to;
                    if (newRefs.TryGetValue(BitConverter.ToInt32(entry, 44 + 12 * i + 8) + 1, out to)) Set(entry, 44 + 12 * i + 8, to - 1);
                }
                output.Write(entry, 0, entry.Length);
                data.Write(body, 0, body.Length);

                foreach (var part in parts)
                {
                    body = Copy(part.Offset, part.Size);
                    Set(body, 4, -1); // network index, after the template owner
                    entry = Copy(part.Pos, part.Length);
                    Set(entry, 8, self);
                    Set(entry, 36, dataStart + (int)data.Length);
                    output.Write(entry, 0, entry.Length);
                    data.Write(body, 0, body.Length);
                }
            }
            // ---- dependencies (always empty) and objects ----
            output.Write(d, dependsOffset, headerSize - dependsOffset);
            output.Write(new byte[4 * perMarker * list.Count], 0, 4 * perMarker * list.Count);
            var listEnd = level.Offset + 20 + 4 * actorCount;
            output.Write(d, headerSize, listEnd - headerSize);
            for (var i = 0; i < list.Count; i++)
                output.Write(BitConverter.GetBytes(exports.Count + 1 + i * perMarker), 0, 4);
            output.Write(d, listEnd, d.Length - listEnd);
            data.WriteTo(output);
            var r = output.ToArray();

            // ---- positions ----
            foreach (var e in exports)
            {
                if (e.Size > 0) Set(r, e.Pos + 36, moved(e.Offset));
                if (!SelfAddressed.Contains(ClassOf(e))) continue;
                for (var p = e.Offset; p + 4 <= e.Offset + e.Size; p++)
                    if (I(p) == p + 4) Set(r, moved(p), moved(p) + 4);
            }
            Set(r, level.Pos + 32, level.Size + levelGrowth);
            Set(r, moved(level.Offset) + 16, actorCount + list.Count);

            // ---- header ----
            var head = new byte[chunkTable];
            Array.Copy(file, head, chunkTable);
            var tail = new byte[4]; // a package id after the chunk table
            Array.Copy(file, chunkTable + 16 * BitConverter.ToInt32(file, chunkTable - 4), tail, 0, 4);
            Set(head, 8, headerSize + shift);
            Set(head, summary + 12, exports.Count + perMarker * list.Count);
            Set(head, summary + 28, dependsOffset + tableGrowth);
            var generations = BitConverter.ToInt32(file, summary + 48);
            if (generations > 0) Set(head, summary + 52 + 12 * (generations - 1), exports.Count + perMarker * list.Count);
            return ScriptPackage.Compress(head, tail, r, chunkTable + 4, ChunkSize);
        }

        private byte[] Copy(int position, int length)
        {
            var b = new byte[length];
            Array.Copy(d, position, b, 0, length);
            return b;
        }

        private static void Set(byte[] data, int position, int value) => BitConverter.GetBytes(value).CopyTo(data, position);
    }
}
