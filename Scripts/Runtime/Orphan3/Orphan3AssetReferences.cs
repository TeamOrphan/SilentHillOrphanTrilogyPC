using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    // Read JVM instruction boundaries, never execute native methods. Constants
    // referenced by a method are candidates, not proof of a drawing role.
    public static class Orphan3AssetReferences
    {
        private static int I32(byte[] code, int p) => unchecked((code[p] << 24) | (code[p+1] << 16) | (code[p+2] << 8) | code[p+3]);
        private static int U16(byte[] code, int p) => (code[p] << 8) | code[p+1];
        private static int SwitchStart(int p) => (p + 4) & ~3;

        private static int Length(byte[] code, int p)
        {
            int op = code[p];
            if (op == 0xaa || op == 0xab)
            {
                int start = SwitchStart(p);
                int count = op == 0xaa ? I32(code, start+8) - I32(code, start+4) + 1 : I32(code, start+4);
                if (count < 0 || count > code.Length) throw new InvalidDataException("Invalid JVM switch.");
                return start - p + (op == 0xaa ? 12 + count*4 : 8 + count*8);
            }
            if (op == 0xc4) return code[p+1] == 0x84 ? 6 : 4;
            if (op == 0xb9 || op == 0xba || op == 0xc8 || op == 0xc9) return 5;
            if (op == 0xc5) return 4;
            if (op == 0x11 || op == 0x13 || op == 0x14 || op == 0x84 ||
                (op >= 0x99 && op <= 0xa8) || (op >= 0xb2 && op <= 0xb8) ||
                op == 0xbb || op == 0xbd || op == 0xc0 || op == 0xc1 || op == 0xc6 || op == 0xc7) return 3;
            if (op == 0x10 || op == 0x12 || (op >= 0x15 && op <= 0x19) ||
                (op >= 0x36 && op <= 0x3a) || op == 0xa9 || op == 0xbc) return 2;
            return 1;
        }

        public static int[] Find(byte[] code, Func<int, int?> integer, int mode = -1)
        {
            var instructions = new List<int>();
            for (int p = 0; p < code.Length; )
            {
                instructions.Add(p);
                int length = Length(code, p);
                if (length < 1 || p + length > code.Length) throw new InvalidDataException("Invalid JVM instruction length.");
                p += length;
            }
            int from = 0, to = code.Length;
            if (mode >= 0)
            {
                int sw = instructions.Find(p => code[p] == 0xaa || code[p] == 0xab);
                if (code[sw] != 0xaa && code[sw] != 0xab) return Array.Empty<int>();
                int start = SwitchStart(sw);
                var targets = new Dictionary<int, int>();
                if (code[sw] == 0xaa)
                {
                    int low = I32(code,start+4), high = I32(code,start+8);
                    for (int n = low; n <= high; n++) targets[n] = sw + I32(code,start+12+(n-low)*4);
                }
                else
                {
                    for (int n=0;n<I32(code,start+4);n++) targets[I32(code,start+8+n*8)] = sw + I32(code,start+12+n*8);
                }
                if (!targets.TryGetValue(mode, out from)) return Array.Empty<int>();
                to = targets.Values.Concat(new[] { sw + I32(code,start), code.Length }).Where(x => x > from).Min();
            }
            var ids = new List<int>();
            foreach (int p in instructions.Where(p => p >= from && p < to))
            {
                int op = code[p];
                if (op != 0x12 && op != 0x13) continue;
                int? value = integer(op == 0x12 ? code[p+1] : U16(code,p+1));
                if (value.HasValue && (value.Value >> 24 == 1 || value.Value >> 24 == 2)) ids.Add(value.Value);
            }
            return ids.Distinct().ToArray();
        }
    }
}
