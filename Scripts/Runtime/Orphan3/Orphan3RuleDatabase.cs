using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    public sealed class Orphan3RuleDatabase
    {
        // Indexed by native opcode; -1 denotes unsupported opcode, not a no-op.
        private static readonly int[][] Widths =
        {
            new[] {1,-1,-1,-1,1,1,2,-1,1,1,1,1,1,1,1,1,1},
            new[] {2,2,1,1,1,1,1,1,1,1,1,1,0},
            new[] {1,1,2,2,1,1,0,1,1,0,0,0,-1,1,2,1,1,1,1,0,1,1}
        };
        public int[][][][] Rules { get; }
        public List<string> TrailingWords { get; } = new List<string>();
        public int OperationCount { get; }
        public Orphan3RuleDatabase(Orphan3ClassTables tables)
        {
            int[][] counts = tables.Matrix("k.a.[[B");
            int[][][] raw = tables.Cube("k.a.[[[S");
            if (counts.Length != 78 || raw.Length != 78) throw new InvalidDataException("Expected 78 rules.");
            Rules = new int[78][][][];
            int total = 0;
            for (int i = 0; i < 78; i++)
            {
                if (counts[i].Length != 3 || raw[i].Length != 3) throw new InvalidDataException("Invalid rule sections.");
                Rules[i] = new int[3][][];
                for (int section = 0; section < 3; section++)
                {
                    int cursor = 0;
                    int[] row = raw[i][section];
                    int count = counts[i][section];
                    if (count < 0 || count > row.Length) throw new InvalidDataException("Invalid rule count.");
                    var operations = new int[count][];
                    for (int op = 0; op < count; op++)
                    {
                        if (cursor >= row.Length) throw new InvalidDataException("Truncated rule.");
                        int code = row[cursor];
                        if (code < 0 || code >= Widths[section].Length || Widths[section][code] < 0)
                            throw new InvalidDataException($"Unknown native rule opcode {code}, rule {i}, section {section}");
                        int width = Widths[section][code] + 1;
                        if (width > row.Length - cursor) throw new InvalidDataException("Truncated native operation.");
                        operations[op] = row.Skip(cursor).Take(width).ToArray();
                        cursor += width;
                        total++;
                    }
                    Rules[i][section] = operations;
                    if (cursor < row.Length) TrailingWords.Add($"Rule {i}, section {section}: " + string.Join(",", row.Skip(cursor)));
                }
            }
            OperationCount = total;
            if (total != 347) throw new InvalidDataException("Unexpected native operation count: " + total);
        }
    }
}
