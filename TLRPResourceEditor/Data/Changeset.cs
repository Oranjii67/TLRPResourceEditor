using PropertyChanged;

namespace TLRPResourceEditor.Data
{
    [ImplementPropertyChanged]
    public class Changeset
    {
        public string Label { get; set; }

        public ChangesetType Type { get; set; }

        public float Speed { get; set; }

        public ushort BattleSpeed { get; set; }

        public int TableIndex { get; set; }

        public int TableChangeOffset { get; set; }

        public int TableChangeLength { get; set; }

        public byte[] TableChangeBytes { get; set; }

        public override string ToString()
        {
            return Label;
        }
    }
}