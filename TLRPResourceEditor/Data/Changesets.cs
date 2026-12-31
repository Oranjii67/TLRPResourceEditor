using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace TLRPResourceEditor.Data
{
    public class Changesets : BatchList<Changeset>, INotifyPropertyChanged
    {
        private struct TableKey : IEquatable<TableKey>
        {
            private readonly int index;

            private readonly int offset;

            public int Index => index;

            public int Offset => offset;

            public TableKey(int Index, int Offset)
            {
                index = Index;
                offset = Offset;
            }

            public TableKey(Changeset c)
            {
                index = c.TableIndex;
                offset = c.TableChangeOffset;
            }

            public override int GetHashCode()
            {
                return (527 + index) * 31 + offset;
            }

            public override bool Equals(object other)
            {
                if (!(other is TableKey))
                {
                    return false;
                }
                return Equals((TableKey)other);
            }

            public bool Equals(TableKey other)
            {
                if (index == other.index)
                {
                    return offset == other.offset;
                }
                return false;
            }
        }

        private static readonly Changesets instance = new Changesets();

        private readonly Dictionary<TableKey, Changeset> tableMap = new Dictionary<TableKey, Changeset>();

        /// <summary>
        /// Latest value of every changed byte, keyed by (table, offset). Reads apply this on top of the game data,
        /// so a change is shown correctly however it was grouped (single fields, merged "optimized" blocks, imports).
        /// </summary>
        private readonly Dictionary<long, byte> overlay = new Dictionary<long, byte>();

        private static long OverlayKey(int table, int offset) => ((long)table << 32) | (uint)offset;

        private void ApplyToOverlay(Changeset c)
        {
            for (var i = 0; i < c.TableChangeLength && i < c.TableChangeBytes.Length; i++)
                overlay[OverlayKey(c.TableIndex, c.TableChangeOffset + i)] = c.TableChangeBytes[i];
        }

        /// <summary>Number of distinct changed values (same field edited twice counts once; speed settings excluded).</summary>
        public int TableChangeCount => tableMap.Count;

        public static Changesets Instance => instance;

        private ushort battleSpeed { get; set; } = 200;

        public ushort BattleSpeed
        {
            get
            {
                return battleSpeed;
            }
            set
            {
                battleSpeed = value;
                Changeset item = new Changeset
                {
                    Label = $"Set Battle Turbo Multiplier to {battleSpeed}%",
                    Type = ChangesetType.BattleSpeed,
                    BattleSpeed = value
                };
                instance.Add(item);
                OnPropertyChanged("BattleSpeed");
            }
        }

        private float speed { get; set; } = 1f;


        public float Speed
        {
            get
            {
                return speed * 100f;
            }
            set
            {
                speed = value / 100f;
                Changeset item = new Changeset
                {
                    Label = $"Set Player Speed to {value:0.0}%",
                    Type = ChangesetType.Speed,
                    Speed = value / 100f
                };
                instance.Add(item);
                OnPropertyChanged("Speed");
            }
        }

        private bool isWriting { get; set; }

        public bool Enabled => !isWriting;

        [field: NonSerialized]
        public event PropertyChangedEventHandler PropertyChanged;

        private Changesets()
        {
            base.AllowEdit = true;
            base.AllowNew = true;
            base.AllowRemove = true;
        }

        public bool HasTableEntry(TableType tableIndex, int tableChangeOffset)
        {
            return tableMap.ContainsKey(new TableKey((int)tableIndex, tableChangeOffset));
        }

        public bool HasTableEntry(TableType tableIndex, int tableChangeOffsetMin, int tableChangeOffsetMax, int increment = 1)
        {
            for (int i = tableChangeOffsetMin; i <= tableChangeOffsetMax; i += increment)
            {
                if (tableMap.ContainsKey(new TableKey((int)tableIndex, i)))
                {
                    return true;
                }
            }
            return false;
        }

        public void UpdateTableEntry(string label, TableType tableIndex, int tableChangeOffset, int tableChangeLength, byte[] tableChangeBytes)
        {
            Changeset changeset = new Changeset
            {
                Label = label,
                Type = ChangesetType.Table,
                TableIndex = (int)tableIndex,
                TableChangeOffset = tableChangeOffset,
                TableChangeLength = tableChangeLength,
                TableChangeBytes = tableChangeBytes
            };
            TableKey key = new TableKey((int)tableIndex, tableChangeOffset);
            // Editing the same field again replaces the earlier entry instead of adding another one
            // (each click on a +/- button used to add a change, so the list and winmm.dll grew with every click).
            Changeset previous;
            var index = tableMap.TryGetValue(key, out previous) && previous.TableChangeLength == tableChangeLength
                ? instance.IndexOf(previous) : -1;
            tableMap[key] = changeset;
            ApplyToOverlay(changeset);
            if (index >= 0)
                instance[index] = changeset;
            else
                instance.Add(changeset);
        }

        public void UpdateTableEntry(string label, TableType tableIndex, int tableChangeOffset, byte value)
        {
            UpdateTableEntry(label, tableIndex, tableChangeOffset, 1, new byte[1] { value });
        }

        public void UpdateTableEntry(string label, TableType tableIndex, int tableChangeOffset, ushort value)
        {
            UpdateTableEntry(label, tableIndex, tableChangeOffset, 2, BitConverter.GetBytes(value));
        }

        public void UpdateTableEntry(string label, TableType tableIndex, int tableChangeOffset, short value)
        {
            UpdateTableEntry(label, tableIndex, tableChangeOffset, 2, BitConverter.GetBytes(value));
        }

        public void UpdateTableEntry(string label, TableType tableIndex, int tableChangeOffset, uint value)
        {
            UpdateTableEntry(label, tableIndex, tableChangeOffset, 4, BitConverter.GetBytes(value));
        }

        public void UpdateTableEntry(string label, TableType tableIndex, int tableChangeOffset, int value)
        {
            UpdateTableEntry(label, tableIndex, tableChangeOffset, 4, BitConverter.GetBytes(value));
        }

        public byte[] ReadTableBytes(MemoryStream file, TableType tableIndex, int tableChangeOffset, int length)
        {
            byte[] array = new byte[length];
            file.Seek(Files.TableOffsets[(int)tableIndex] + tableChangeOffset, SeekOrigin.Begin);
            file.Read(array, 0, length);
            if (overlay.Count > 0)
            {
                for (var i = 0; i < length; i++)
                {
                    byte b;
                    if (overlay.TryGetValue(OverlayKey((int)tableIndex, tableChangeOffset + i), out b))
                        array[i] = b;
                }
            }
            return array;
        }

        public uint ReadTableUInt32(MemoryStream file, TableType tableIndex, int tableChangeOffset)
        {
            return BitConverter.ToUInt32(ReadTableBytes(file, tableIndex, tableChangeOffset, 4), 0);
        }

        public int ReadTableInt32(MemoryStream file, TableType tableIndex, int tableChangeOffset)
        {
            return BitConverter.ToInt32(ReadTableBytes(file, tableIndex, tableChangeOffset, 4), 0);
        }

        public ushort ReadTableUInt16(MemoryStream file, TableType tableIndex, int tableChangeOffset)
        {
            return BitConverter.ToUInt16(ReadTableBytes(file, tableIndex, tableChangeOffset, 2), 0);
        }

        public short ReadTableInt16(MemoryStream file, TableType tableIndex, int tableChangeOffset)
        {
            return BitConverter.ToInt16(ReadTableBytes(file, tableIndex, tableChangeOffset, 2), 0);
        }

        public byte ReadTableByte(MemoryStream file, TableType tableIndex, int tableChangeOffset)
        {
            return ReadTableBytes(file, tableIndex, tableChangeOffset, 1)[0];
        }

        public bool ReadTableBool(MemoryStream file, TableType tableIndex, int tableChangeOffset)
        {
            return ReadTableBytes(file, tableIndex, tableChangeOffset, 1)[0] > 0;
        }

        public void OptimizedFreeze(BinaryWriter writer)
        {
            isWriting = true;
            writer.Write(1464814662u);
            writer.Write(1497451600u);
            writer.Write((byte)2);
            for (int i = 0; i < 2; i++)
            {
                writer.Write((byte)0);
            }
            writer.Write(byte.MaxValue);
            writer.Write(speed);
            writer.Write(battleSpeed);
            for (int j = 0; j < 66; j++)
            {
                writer.Write((byte)0);
            }
            IEnumerable<IGrouping<int, Changeset>> enumerable = from c in instance
                                                                where c.Type == ChangesetType.Table
                                                                group c by c.TableIndex;
            List<Changeset> list = new List<Changeset>();
            foreach (IGrouping<int, Changeset> item in enumerable)
            {
                IOrderedEnumerable<Changeset> orderedEnumerable = item.OrderBy((Changeset c) => c.TableChangeOffset);
                int num = 0;
                Changeset changeset = new Changeset();
                foreach (Changeset item2 in orderedEnumerable)
                {
                    if (num == 0)
                    {
                        changeset.TableIndex = item2.TableIndex;
                        changeset.TableChangeOffset = item2.TableChangeOffset;
                        changeset.TableChangeLength = item2.TableChangeLength;
                        changeset.TableChangeBytes = new byte[4 * item2.TableChangeLength];
                        item2.TableChangeBytes.CopyTo(changeset.TableChangeBytes, 0);
                        num = item2.TableChangeOffset + item2.TableChangeLength;
                    }
                    else if (num == item2.TableChangeOffset)
                    {
                        int num2 = item2.TableChangeLength + changeset.TableChangeLength;
                        if (num2 > changeset.TableChangeBytes.Length)
                        {
                            byte[] array = new byte[8 * num2];
                            changeset.TableChangeBytes.CopyTo(array, 0);
                            changeset.TableChangeBytes = array;
                        }
                        item2.TableChangeBytes.CopyTo(changeset.TableChangeBytes, changeset.TableChangeLength);
                        changeset.TableChangeLength = num2;
                        num = item2.TableChangeOffset + item2.TableChangeLength;
                    }
                    else
                    {
                        list.Add(changeset);
                        changeset = new Changeset();
                        changeset.TableIndex = item2.TableIndex;
                        changeset.TableChangeOffset = item2.TableChangeOffset;
                        changeset.TableChangeLength = item2.TableChangeLength;
                        changeset.TableChangeBytes = new byte[4 * item2.TableChangeLength];
                        item2.TableChangeBytes.CopyTo(changeset.TableChangeBytes, 0);
                        num = item2.TableChangeOffset + item2.TableChangeLength;
                    }
                }
                list.Add(changeset);
            }
            writer.Write(list.Count);
            foreach (Changeset item3 in list)
            {
                writer.Write(item3.TableIndex);
                writer.Write(item3.TableChangeOffset);
                writer.Write(item3.TableChangeLength);
                writer.Write(item3.TableChangeBytes, 0, item3.TableChangeLength);
            }
            isWriting = false;
        }

        public void Freeze(BinaryWriter writer)
        {
            isWriting = true;
            writer.Write(1464814662u);
            writer.Write(1497451600u);
            writer.Write((byte)2);
            for (int i = 0; i < 3; i++)
            {
                writer.Write((byte)0);
            }
            writer.Write(speed);
            writer.Write(battleSpeed);
            for (int j = 0; j < 66; j++)
            {
                writer.Write((byte)0);
            }
            IEnumerable<Changeset> enumerable = instance.Where((Changeset c) => c.Type == ChangesetType.Table);
            writer.Write(enumerable.Count());
            foreach (Changeset item in enumerable)
            {
                writer.Write(item.TableIndex);
                writer.Write(item.TableChangeOffset);
                writer.Write(item.TableChangeLength);
                writer.Write(item.TableChangeBytes);
            }
            isWriting = false;
        }

        public bool Unfreeze(BinaryReader reader) => Unfreeze(reader, merge: false);

        /// <summary>
        /// Reads a change list (winmm.dll SETTINGS resource or .tlrmod file). merge = add on top of the
        /// current changes (later wins) instead of replacing them.
        /// </summary>
        public bool Unfreeze(BinaryReader reader, bool merge)
        {
            if (reader.BaseStream.Length - reader.BaseStream.Position < 20)
            {
                return false;
            }
            if (reader.ReadUInt32() != 1464814662 || reader.ReadUInt32() != 1497451600)
            {
                return false;
            }
            byte b = reader.ReadByte();
            if (b != 2 && b != 1)
            {
                return false;
            }
            reader.ReadBytes(2);
            byte flag = reader.ReadByte();
            if (flag != 0 && flag != byte.MaxValue) // 0xFF = written by "Export Optimized"
            {
                return false;
            }
            Queue<Changeset> queue = new Queue<Changeset>();
            float num = reader.ReadSingle();
            ushort num2 = 0;
            if (b == 2)
            {
                num2 = reader.ReadUInt16();
                reader.ReadBytes(66);
            }
            int num3 = reader.ReadInt32();
            if (reader.BaseStream.Length - reader.BaseStream.Position < num3 * 12)
            {
                return false;
            }
            for (int i = 0; i < num3; i++)
            {
                int num4 = reader.ReadInt32();
                int num5 = reader.ReadInt32();
                int num6 = reader.ReadInt32();
                if (reader.BaseStream.Length - reader.BaseStream.Position < num6)
                {
                    return false;
                }
                byte[] tableChangeBytes = reader.ReadBytes(num6);
                string label = "Update table[" + num4 + "] @ " + num5 + " with " + num6 + " bytes";
                Changeset item = new Changeset
                {
                    Label = label,
                    Type = ChangesetType.Table,
                    TableIndex = num4,
                    TableChangeOffset = num5,
                    TableChangeLength = num6,
                    TableChangeBytes = tableChangeBytes
                };
                queue.Enqueue(item);
            }
            StartBatch();
            if (!merge)
            {
                tableMap.Clear();
                overlay.Clear();
                ClearItems();
                speed = 1f;
                battleSpeed = 200;
            }
            // When merging, only take speed settings that differ from the defaults.
            if (!merge || Math.Abs(num - 1f) > 0.0001f)
            {
                speed = num;
                Add(new Changeset
                {
                    Label = $"Set Player Speed to {num * 100f:0.0}%",
                    Type = ChangesetType.Speed,
                    Speed = num
                });
            }
            if (num2 > 0 && (!merge || num2 != 200))
            {
                battleSpeed = num2;
                Add(new Changeset
                {
                    Label = $"Set Battle Turbo Multiplier to {num2}%",
                    Type = ChangesetType.BattleSpeed,
                    BattleSpeed = num2
                });
            }
            while (queue.Count > 0)
            {
                Changeset changeset = queue.Dequeue();
                if (changeset.Type == ChangesetType.Table)
                {
                    tableMap[new TableKey(changeset)] = changeset;
                    ApplyToOverlay(changeset);
                }
                Add(changeset);
            }
            StopBatch();
            OnPropertyChanged("Speed");
            OnPropertyChanged("BattleSpeed");
            OnPropertyChanged("TableChangeCount");
            return true;
        }

        /// <summary>Removes every change (back to the original game data and default speeds).</summary>
        public void ClearAll()
        {
            StartBatch();
            tableMap.Clear();
            overlay.Clear();
            ClearItems();
            speed = 1f;
            battleSpeed = 200;
            StopBatch();
            OnPropertyChanged("Speed");
            OnPropertyChanged("BattleSpeed");
            OnPropertyChanged("TableChangeCount");
        }

        public virtual void OnPropertyChanged(string propertyName)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

}