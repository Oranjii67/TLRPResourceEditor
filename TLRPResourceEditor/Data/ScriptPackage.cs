using System;
using System.Collections.Generic;
using System.IO;

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// Reads and patches a compressed Unreal script package (.u). The file is a header followed by LZO1X-compressed
    /// chunks, each made of blocks of 128 KB. Patched blocks are stored back as valid LZO data without real compression
    /// (one long literal run), every other block is kept byte for byte, so the file stays in the format the game ships.
    /// </summary>
    internal class ScriptPackage
    {
        private const uint Tag = 0x9E2A83C1;

        private class Block { public byte[] Packed; public int Size; public int Start; }
        private class Chunk { public int TablePos; public int Start; public int Size; public int BlockSize; public List<Block> Blocks = new List<Block>(); }

        private readonly byte[] header;
        private readonly List<Chunk> chunks = new List<Chunk>();

        /// <summary>The unpacked package.</summary>
        public byte[] Data { get; }

        public ScriptPackage(byte[] file)
        {
            if (file.Length < 64 || BitConverter.ToUInt32(file, 0) != Tag)
                throw new InvalidDataException("This is not an Unreal package.");
            var p = 16 + BitConverter.ToInt32(file, 12); // folder name
            p += 32 + 16;                                // counts and offsets, guid
            p += 4 + 12 * BitConverter.ToInt32(file, p); // generations
            p += 8;                                      // engine and cooker version
            var flags = BitConverter.ToInt32(file, p);
            var count = BitConverter.ToInt32(file, p + 4);
            p += 8;
            if (flags != 2 || count < 1 || count > 1000)
                throw new InvalidDataException("This package is not compressed the way the game ships it.");

            var end = 0;
            for (var i = 0; i < count; i++)
            {
                var c = new Chunk { TablePos = p + 16 * i, Start = BitConverter.ToInt32(file, p + 16 * i), Size = BitConverter.ToInt32(file, p + 16 * i + 4) };
                var o = BitConverter.ToInt32(file, c.TablePos + 8);
                if (i == 0)
                {
                    header = new byte[o];
                    Array.Copy(file, header, o);
                }
                if (BitConverter.ToUInt32(file, o) != Tag || BitConverter.ToInt32(file, o + 12) != c.Size)
                    throw new InvalidDataException("Damaged package chunk.");
                c.BlockSize = BitConverter.ToInt32(file, o + 4);
                var n = (c.Size + c.BlockSize - 1) / c.BlockSize;
                var data = o + 16 + 8 * n;
                var start = c.Start;
                for (var k = 0; k < n; k++)
                {
                    var packed = BitConverter.ToInt32(file, o + 16 + 8 * k);
                    var b = new Block { Packed = new byte[packed], Size = BitConverter.ToInt32(file, o + 20 + 8 * k), Start = start };
                    Array.Copy(file, data, b.Packed, 0, packed);
                    data += packed;
                    start += b.Size;
                    c.Blocks.Add(b);
                }
                end = Math.Max(end, c.Start + c.Size);
                chunks.Add(c);
            }

            Data = new byte[end];
            foreach (var c in chunks)
                foreach (var b in c.Blocks)
                    Unpack(b.Packed, Data, b.Start, b.Size);
        }

        /// <summary>Position just after the only occurrence of a byte pattern, or -1 if it occurs never or more than once.</summary>
        public int FindUnique(byte[] pattern)
        {
            var found = -1;
            for (var i = 0; i <= Data.Length - pattern.Length; i++)
            {
                var j = 0;
                while (j < pattern.Length && Data[i + j] == pattern[j]) j++;
                if (j < pattern.Length) continue;
                if (found >= 0) return -1;
                found = i + pattern.Length;
            }
            return found;
        }

        public float ReadFloat(int position) => BitConverter.ToSingle(Data, position);

        public void WriteFloat(int position, float value)
        {
            var bytes = BitConverter.GetBytes(value);
            for (var i = 0; i < 4; i++)
            {
                if (Data[position + i] == bytes[i]) continue;
                Data[position + i] = bytes[i];
                foreach (var c in chunks)
                    foreach (var b in c.Blocks)
                        if (position + i >= b.Start && position + i < b.Start + b.Size)
                            b.Packed = null; // packed again when saving
            }
        }

        public byte[] ToFile()
        {
            var head = (byte[])header.Clone();
            using (var output = new MemoryStream())
            using (var w = new BinaryWriter(output))
            {
                w.Write(head);
                foreach (var c in chunks)
                {
                    var offset = (int)output.Position;
                    var total = 0;
                    foreach (var b in c.Blocks)
                    {
                        if (b.Packed == null) b.Packed = PackLiteral(Data, b.Start, b.Size);
                        total += b.Packed.Length;
                    }
                    w.Write(Tag);
                    w.Write(c.BlockSize);
                    w.Write(total);
                    w.Write(c.Size);
                    foreach (var b in c.Blocks) { w.Write(b.Packed.Length); w.Write(b.Size); }
                    foreach (var b in c.Blocks) w.Write(b.Packed);
                    BitConverter.GetBytes(offset).CopyTo(head, c.TablePos + 8);
                    BitConverter.GetBytes((int)output.Position - offset).CopyTo(head, c.TablePos + 12);
                }
                w.Flush();
                output.Position = 0;
                w.Write(head);
                w.Flush();
                return output.ToArray();
            }
        }

        /// <summary>
        /// Packs a whole package again. head is the file's header up to its chunk table, tail what follows the table, data the unpacked package,
        /// whose first bytes (the header) are not part of the chunks.
        /// </summary>
        internal static byte[] Compress(byte[] head, byte[] tail, byte[] data, int first, int chunkSize)
        {
            const int blockSize = 0x20000;
            var count = (data.Length - first + chunkSize - 1) / chunkSize;
            using (var output = new MemoryStream())
            using (var w = new BinaryWriter(output))
            {
                BitConverter.GetBytes(count).CopyTo(head, head.Length - 4);
                w.Write(head);
                w.Write(new byte[16 * count]);
                w.Write(tail);
                for (var i = 0; i < count; i++)
                {
                    var from = first + i * chunkSize;
                    var size = Math.Min(chunkSize, data.Length - from);
                    var blocks = new List<byte[]>();
                    for (var b = 0; b < size; b += blockSize) blocks.Add(PackLiteral(data, from + b, Math.Min(blockSize, size - b)));
                    var offset = (int)output.Position;
                    var total = 0;
                    foreach (var b in blocks) total += b.Length;
                    w.Write(Tag);
                    w.Write(blockSize);
                    w.Write(total);
                    w.Write(size);
                    for (var b = 0; b < blocks.Count; b++) { w.Write(blocks[b].Length); w.Write(Math.Min(blockSize, size - b * blockSize)); }
                    foreach (var b in blocks) w.Write(b);
                    var end = (int)output.Position;
                    output.Position = head.Length + 16 * i;
                    w.Write(from);
                    w.Write(size);
                    w.Write(offset);
                    w.Write(end - offset);
                    output.Position = end;
                }
                w.Flush();
                return output.ToArray();
            }
        }

        /// <summary>LZO1X stream made of one literal run and the end marker.</summary>
        private static byte[] PackLiteral(byte[] data, int start, int size)
        {
            using (var o = new MemoryStream())
            {
                if (size <= 238)
                    o.WriteByte((byte)(17 + size));
                else
                {
                    o.WriteByte(0);
                    var rest = size - 18;
                    while (rest > 255) { o.WriteByte(0); rest -= 255; }
                    o.WriteByte((byte)rest);
                }
                o.Write(data, start, size);
                o.WriteByte(17);
                o.WriteByte(0);
                o.WriteByte(0);
                return o.ToArray();
            }
        }

        /// <summary>Unpacks one chunk (tag, block size, sizes, blocks) that starts at a position in a file.</summary>
        internal static byte[] UnpackChunk(byte[] file, int o)
        {
            int blockSize = BitConverter.ToInt32(file, o + 4), size = BitConverter.ToInt32(file, o + 12);
            var n = (size + blockSize - 1) / blockSize;
            var result = new byte[size];
            var data = o + 16 + 8 * n;
            for (int k = 0, start = 0; k < n; k++)
            {
                var packed = new byte[BitConverter.ToInt32(file, o + 16 + 8 * k)];
                var length = BitConverter.ToInt32(file, o + 20 + 8 * k);
                Array.Copy(file, data, packed, 0, packed.Length);
                Unpack(packed, result, start, length);
                data += packed.Length;
                start += length;
            }
            return result;
        }

        /// <summary>LZO1X decompression.</summary>
        private static void Unpack(byte[] src, byte[] dst, int start, int size)
        {
            int ip = 0, op = start, end = start + size, state = 0;
            if (src[0] > 17)
            {
                var n = src[0] - 17;
                ip = 1;
                Literals(src, ref ip, dst, ref op, n, end);
                state = n >= 4 ? 4 : n;
            }
            while (true)
            {
                int t = src[ip++], length, distance, trailing;
                if (t < 16 && state == 0)
                {
                    if (t == 0) t = Long(src, ref ip, 15);
                    Literals(src, ref ip, dst, ref op, t + 3, end);
                    state = 4;
                    continue;
                }
                if (t < 16)
                {
                    distance = (t >> 2) + (src[ip++] << 2) + (state == 4 ? 0x801 : 1);
                    length = state == 4 ? 3 : 2;
                    trailing = t & 3;
                }
                else if (t >= 64)
                {
                    distance = 1 + ((t >> 2) & 7) + (src[ip++] << 3);
                    length = (t >> 5) + 1;
                    trailing = t & 3;
                }
                else
                {
                    var far = t < 32;
                    length = t & (far ? 7 : 31);
                    if (length == 0) length = Long(src, ref ip, far ? 7 : 31);
                    length += 2;
                    var w = src[ip] | src[ip + 1] << 8;
                    ip += 2;
                    distance = w >> 2;
                    trailing = w & 3;
                    if (far)
                    {
                        distance += (t & 8) << 11;
                        if (distance == 0) break; // end marker
                        distance += 0x4000;
                    }
                    else
                        distance++;
                }
                if (op - distance < start || op + length > end) throw new InvalidDataException("Damaged package data.");
                for (; length > 0; length--, op++) dst[op] = dst[op - distance];
                Literals(src, ref ip, dst, ref op, trailing, end);
                state = trailing;
            }
            if (op != end) throw new InvalidDataException("Damaged package data.");
        }

        private static int Long(byte[] src, ref int ip, int n)
        {
            while (src[ip] == 0) { n += 255; ip++; }
            return n + src[ip++];
        }

        private static void Literals(byte[] src, ref int ip, byte[] dst, ref int op, int n, int end)
        {
            if (op + n > end) throw new InvalidDataException("Damaged package data.");
            Array.Copy(src, ip, dst, op, n);
            ip += n;
            op += n;
        }
    }
}
