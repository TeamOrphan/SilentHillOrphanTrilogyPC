using System;
using System.IO;
using System.Text;

namespace SilentHillPort.Orphan3
{
    // All original indexed resources use big-endian fields.
    internal sealed class Orphan3Binary
    {
        private readonly byte[] data;
        public int Position { get; private set; }
        public int Remaining => data.Length - Position;

        public Orphan3Binary(byte[] data, int position = 0)
        {
            this.data = data ?? throw new ArgumentNullException(nameof(data));
            if (position < 0 || position > data.Length) throw new InvalidDataException("Invalid offset.");
            Position = position;
        }

        public int U8()
        {
            if (Remaining < 1) throw new EndOfStreamException();
            return data[Position++];
        }

        public int U16() => (U8() << 8) | U8();
        public int U24() => (U8() << 16) | (U8() << 8) | U8();
        public uint U32() => ((uint)U16() << 16) | (uint)U16();
        public int I16() => unchecked((short)U16());
        public int I8() => unchecked((sbyte)U8());
        public int Length32()
        {
            uint value = U32();
            if (value > int.MaxValue) throw new InvalidDataException("Oversized length.");
            return (int)value;
        }

        public byte[] Bytes(int length)
        {
            if (length < 0 || length > Remaining) throw new EndOfStreamException();
            var result = new byte[length];
            Buffer.BlockCopy(data, Position, result, 0, length);
            Position += length;
            return result;
        }

        public void Skip(int length)
        {
            if (length < 0 || length > Remaining) throw new EndOfStreamException();
            Position += length;
        }

        public string Utf8(int length) => new UTF8Encoding(false, true).GetString(Bytes(length));
        public void End()
        {
            if (Remaining != 0) throw new InvalidDataException("Unexpected trailing bytes.");
        }

        public int PackedId()
        {
            int tag = U8();
            switch (tag)
            {
                case 1:
                    int small = U8();
                    return ((small >> 6) << 24) | (small & 63);
                case 2:
                    int medium = U16();
                    return ((medium >> 12) << 24) | (medium & 4095);
                case 4: return unchecked((int)U32());
                default: throw new InvalidDataException("Unknown packed ID tag " + tag);
            }
        }
    }
}
