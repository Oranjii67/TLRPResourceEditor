using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// The monster list of a map (object "xxx_ene_set" in PLAN\MAP\FIELD\xxx\xxx_DATA_000.upk). A small database:
    /// 48 bytes of directory (block number, offset), block 1 columns, block 2 rows of 80 bytes, block 3 texts, block 4 conditions.
    /// Row: +0 area (text), +4 condition, +8 marker id, +12 model (text), +16 enemy group (table 123), +20 name, +40/44/48/52 behaviours (text),
    /// +64.. see AddedMonsters. The game takes the number of rows from the size of block 2.
    /// </summary>
    internal class EnemySet
    {
        public const int RowSize = 80;

        private readonly byte[] file;
        private readonly int exportPos, exportOffset, exportSize, exportTable, exportCount;
        private readonly byte[] head; // directory and columns
        public List<byte[]> Rows { get; } = new List<byte[]>();
        public byte[] Texts { get; }
        public byte[] Conditions { get; }

        public EnemySet(byte[] file)
        {
            this.file = file;
            var s = 16 + BitConverter.ToInt32(file, 12);
            int nameCount = I(s + 4), p = I(s + 8);
            exportCount = I(s + 12);
            exportTable = I(s + 16);
            var names = new List<string>();
            for (var i = 0; i < nameCount; i++)
            {
                var n = I(p);
                names.Add(Encoding.ASCII.GetString(file, p + 4, n - 1));
                p += n + 12;
            }
            exportPos = -1;
            foreach (var e in Exports())
                if (names[I(e + 12)].ToLower().Contains("ene_set")) exportPos = e;
            if (exportPos < 0) throw new InvalidDataException("This map has no monster list.");
            exportSize = I(exportPos + 32);
            exportOffset = I(exportPos + 36);

            var count = I(exportOffset + 28);
            var o = exportOffset + 32; // start of the database
            if (I(exportOffset + 20) != count + 4 || count + 40 != exportSize || I(o) != 1 || I(o + 8) != 2 || I(o + 16) != 3 || I(o + 24) != 4 || BitConverter.ToUInt16(file, o + I(o + 4) + 2) != RowSize)
                throw new InvalidDataException("The monster list is not built the way the editor expects.");
            int rows = I(o + 12), texts = I(o + 20), conditions = I(o + 28);
            head = Copy(o, rows);
            for (var r = rows; r < texts; r += RowSize) Rows.Add(Copy(o + r, RowSize));
            Texts = Copy(o + texts, conditions - texts);
            Conditions = Copy(o + conditions, count - conditions);
        }

        private int I(int position) => BitConverter.ToInt32(file, position);

        private IEnumerable<int> Exports()
        {
            var p = exportTable;
            for (var i = 0; i < exportCount; i++)
            {
                yield return p;
                p += 44 + 12 * I(p + 40);
                p += 8 + 4 * I(p + 4) + 20;
            }
        }

        private byte[] Copy(int position, int length)
        {
            var b = new byte[length];
            Array.Copy(file, position, b, 0, length);
            return b;
        }

        public string Text(int offset)
        {
            if (offset < 0 || offset >= Texts.Length) return "";
            var end = Array.IndexOf(Texts, (byte)0, offset);
            return Encoding.ASCII.GetString(Texts, offset, (end < 0 ? Texts.Length : end) - offset);
        }

        /// <summary>The map file with other rows, texts and conditions.</summary>
        public byte[] Build(List<byte[]> rows, byte[] texts, byte[] conditions)
        {
            var size = head.Length + rows.Count * RowSize + texts.Length + conditions.Length;
            var grow = size + 40 - exportSize;
            var r = new MemoryStream();
            r.Write(file, 0, exportOffset + 32);
            r.Write(head, 0, head.Length);
            foreach (var row in rows) r.Write(row, 0, RowSize);
            r.Write(texts, 0, texts.Length);
            r.Write(conditions, 0, conditions.Length);
            var after = exportOffset + exportSize - 8;
            r.Write(file, after, file.Length - after);
            var b = r.ToArray();

            Set(b, exportOffset + 20, size + 4);
            Set(b, exportOffset + 28, size);
            Set(b, exportOffset + 32 + 20, head.Length + rows.Count * RowSize);
            Set(b, exportOffset + 32 + 28, head.Length + rows.Count * RowSize + texts.Length);
            Set(b, exportPos + 32, size + 40);
            foreach (var e in Exports())
                if (I(e + 36) > exportOffset) Set(b, e + 36, I(e + 36) + grow);
            return b;
        }

        private static void Set(byte[] data, int position, int value) => BitConverter.GetBytes(value).CopyTo(data, position);
    }
}
