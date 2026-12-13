using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SilentHillPort.Core
{
    public sealed class Instruction
    {
        public int Offset, End, Opcode;
        public object Literal;
        public Instruction[] Operands = new Instruction[0];
        public int CountNodes() { int n = 1; foreach (var child in Operands) n += child.CountNodes(); return n; }
    }
    public sealed class ScriptDefinition
    {
        public string Id;
        public string[] Symbols;
        public readonly Dictionary<int, int[]> Dependencies = new Dictionary<int, int[]>();
        public int DefaultType;
        public int? DefaultRaw;
        public readonly Dictionary<int, int> Entries = new Dictionary<int, int>();
        public readonly SortedDictionary<int, Instruction> Instructions = new SortedDictionary<int, Instruction>();
        public byte[] Code;
    }
    internal sealed class BigEndianReader
    {
        readonly byte[] data;
        public int Position { get; private set; }
        public int Remaining => data.Length - Position;
        public BigEndianReader(byte[] data) { this.data = data; }
        public int U8() { if (Remaining < 1) throw new EndOfStreamException(); return data[Position++]; }
        public int U16() => (U8() << 8) | U8();
        public int I32() => unchecked((U8() << 24) | (U8() << 16) | (U8() << 8) | U8());
        public byte[] Bytes(int n) { if (n < 0 || n > Remaining) throw new EndOfStreamException(); var b = new byte[n]; Buffer.BlockCopy(data, Position, b, 0, n); Position += n; return b; }
        public string Utf() {
            // Java modified UTF-8: UTF-16 code units, including surrogate pairs.
            var bytes = Bytes(U16()); var s = new StringBuilder();
            for (int i = 0; i < bytes.Length;) {
                int a = bytes[i++];
                if (a < 128) s.Append((char)a);
                else if ((a & 224) == 192) { int b = Continuation(bytes, ref i); s.Append((char)(((a & 31) << 6) | b)); }
                else if ((a & 240) == 224) { int b = Continuation(bytes, ref i), c = Continuation(bytes, ref i); s.Append((char)(((a & 15) << 12) | (b << 6) | c)); }
                else throw new InvalidDataException("Invalid modified UTF-8");
            } return s.ToString();
        }
        static int Continuation(byte[] b, ref int i) { if (i >= b.Length || (b[i] & 192) != 128) throw new InvalidDataException("Invalid UTF continuation"); return b[i++] & 63; }
    }
    public static class ScriptDecoder
    {
        public static ScriptDefinition Decode(string id, byte[] bytes)
        {
            try {
                var r = new BigEndianReader(bytes); var s = new ScriptDefinition { Id = id, Symbols = new string[r.U8()] };
                for (int i = 0; i < s.Symbols.Length; i++) s.Symbols[i] = r.Utf();
                foreach (int mode in new[] {5,1,2,3,4}) {
                    var values = new int[r.U8()]; for (int i = 0; i < values.Length; i++) values[i] = mode == 3 ? r.U16() : r.U8(); s.Dependencies.Add(mode, values);
                }
                s.DefaultType = r.U8(); if (s.DefaultType == 1) s.DefaultRaw = r.U8(); else if (s.DefaultType == 2) s.DefaultRaw = r.U16();
                int entries = r.U8(); for (int i = 0; i < entries; i++) s.Entries.Add(r.U8(), r.U16());
                s.Code = r.Bytes(r.U16()); if (r.Remaining != 0) throw new InvalidDataException("Trailing bytes");
                r = new BigEndianReader(s.Code);
                while (r.Remaining > 0) { var node = ReadNode(r, s.Symbols, 0); s.Instructions.Add(node.Offset, node); }
                foreach (var entry in s.Entries) if (!s.Instructions.ContainsKey(entry.Value)) throw new InvalidDataException("Invalid entry offset " + entry.Value);
                foreach (var n in s.Instructions.Values) if (n.Opcode == 3 || n.Opcode == 4) {
                    int index = n.Opcode == 3 ? 0 : 1;
                    if (n.Operands.Length <= index || !(n.Operands[index].Literal is int)) throw new InvalidDataException("Nonliteral jump at " + n.Offset);
                    int target = checked(n.End + (int)n.Operands[index].Literal);
                    if (!s.Instructions.ContainsKey(target)) throw new InvalidDataException("Invalid jump target " + target + " at " + n.Offset);
                }
                return s;
            } catch (Exception ex) { throw new InvalidDataException("Script " + id + ": " + ex.Message, ex); }
        }
        static Instruction ReadNode(BigEndianReader r, string[] symbols, int depth)
        {
            if (depth > 128) throw new InvalidDataException("Expression nesting limit");
            var n = new Instruction { Offset = r.Position }; int header = r.U8(); n.Opcode = header & 63; int count = header >> 6;
            if (count == 3) count = r.U8();
            switch (n.Opcode) {
                case 5: n.Literal = count == 0 ? (int)unchecked((sbyte)r.U8()) : count == 1 ? (int)unchecked((short)r.U16()) : r.I32(); break;
                case 6: int index = r.U8(); if (index < 1 || index > symbols.Length) throw new InvalidDataException("Invalid symbol at " + n.Offset); n.Literal = symbols[index-1]; break;
                case 2: break;
                default: n.Operands = new Instruction[count]; for (int i = 0; i < count; i++) n.Operands[i] = ReadNode(r, symbols, depth+1); break;
            }
            n.End = r.Position; return n;
        }
    }
}
