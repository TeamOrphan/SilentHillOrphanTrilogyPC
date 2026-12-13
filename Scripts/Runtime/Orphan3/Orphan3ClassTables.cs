using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;

namespace SilentHillPort.Orphan3
{
    /// <summary>Reads only the audited constant-array initializer segments. No Java execution.</summary>
    public sealed class Orphan3ClassTables
    {
        private sealed class Constant
        {
            public int Tag, A, B;
            public string Text;
        }

        private sealed class ClassFile
        {
            private readonly Constant[] pool;
            public byte[] Initializer { get; }
            public byte[] CorridorLoader { get; private set; }
            public bool CorridorLoaderStatic { get; private set; }
            public readonly Dictionary<string, byte[]> AssetMethods = new Dictionary<string, byte[]>();
            public readonly Dictionary<string, byte[]> PictureMethods = new Dictionary<string, byte[]>();
            private static bool IsPictureMethod(string name, string signature)
            {
                return (name == "i" && signature == "(I)V") ||
                    (name == "e" && (signature == "(II)V" || signature == "(II)I")) ||
                    ((name == "N" || name == "O" || name == "ab" || name == "ac" || name == "ad" || name == "ae") && signature == "()V") ||
                    ((name == "k" || name == "l" || name == "j") && signature == "(I)V") ||
                    ((name == "d" || name == "c" || name == "a") && signature == "(II)I");
            }

            public string PictureAudit() => MethodAudit(PictureMethods);
            public string MethodAudit(Dictionary<string, byte[]> methods)
            {
                var result = new StringBuilder(Name + ".class constant pool (selected tags)\n");
                for (int i = 1; i < pool.Length; i++)
                {
                    Constant entry = pool[i];
                    if (entry == null) continue;
                    if (entry.Tag == 3) result.AppendLine($"#{i} integer {entry.A} (0x{entry.A:x8})");
                    else if (entry.Tag == 9) result.AppendLine($"#{i} field {Field(i)}");
                    else if (entry.Tag == 10) result.AppendLine($"#{i} method {Method(i)}");
                    else if (entry.Tag == 11) result.AppendLine($"#{i} interface {Member(i, 11)}");
                    else if (entry.Tag == 7) result.AppendLine($"#{i} class {Utf(entry.A)}");
                }
                foreach (var method in methods)
                {
                    result.AppendLine("METHOD " + method.Key + " length=" + method.Value.Length);
                    for (int offset = 0; offset < method.Value.Length; offset += 32)
                        result.AppendLine(offset.ToString("D5") + ": " + BitConverter.ToString(method.Value, offset, Math.Min(32, method.Value.Length-offset)));
                }
                return result.ToString();
            }
            public string Name { get; }

            public ClassFile(byte[] bytes)
            {
                var input = new Orphan3Binary(bytes);
                if (input.U32() != 0xcafebabe) throw new InvalidDataException("Invalid Java class.");
                input.Skip(4);
                pool = new Constant[input.U16()];
                for (int i = 1; i < pool.Length; i++)
                {
                    var item = new Constant { Tag = input.U8() };
                    pool[i] = item;
                    switch (item.Tag)
                    {
                        case 1:
                            // Only ASCII identifiers/descriptors are used below. Other
                            // constants may contain Java modified UTF-8; do not decode strictly.
                            item.Text = Encoding.UTF8.GetString(input.Bytes(input.U16()));
                            break;
                        case 3: item.A = unchecked((int)input.U32()); break;
                        case 4: input.Skip(4); break;
                        case 5: case 6: input.Skip(8); i++; break;
                        case 7: case 8: case 16: case 19: case 20: item.A = input.U16(); break;
                        case 9: case 10: case 11: case 12: case 17: case 18:
                            item.A = input.U16(); item.B = input.U16(); break;
                        case 15: input.Skip(3); break;
                        default: throw new InvalidDataException("Unsupported constant tag " + item.Tag);
                    }
                }
                input.Skip(2);
                Name = Utf(Get(input.U16(), 7).A);
                input.Skip(2);
                input.Skip(2 * input.U16());
                int fields = input.U16();
                for (int i = 0; i < fields; i++)
                {
                    input.Skip(6);
                    SkipAttributes(input);
                }
                int methods = input.U16();
                for (int i = 0; i < methods; i++)
                {
                    int access = input.U16();
                    string name = Utf(input.U16());
                    string signature = Utf(input.U16());
                    int attributes = input.U16();
                    for (int j = 0; j < attributes; j++)
                    {
                        string attribute = Utf(input.U16());
                        int length = input.Length32();
                        if (attribute == "Code" && ((name == "<clinit>" && signature == "()V") ||
                            (Name == "k" || Name == "GameMidlet")))
                        {
                            var code = new Orphan3Binary(input.Bytes(length));
                            code.Skip(4);
                            byte[] body = code.Bytes(code.Length32());
                            if (name == "<clinit>") Initializer = body;
                            else if (Name == "k" && name == "a" && signature == "(I)V") { CorridorLoader = body; CorridorLoaderStatic = (access & 8) != 0; }
                            else if (Name == "k" && IsPictureMethod(name, signature)) PictureMethods[name + signature] = body;
                            if (Name == "k" || Name == "GameMidlet") AssetMethods[name + signature] = body;
                        }
                        else input.Skip(length);
                    }
                }
                SkipAttributes(input);
                input.End();
                if (Initializer == null) throw new InvalidDataException("Missing class initializer: " + Name);
            }

            private static void SkipAttributes(Orphan3Binary input)
            {
                int count = input.U16();
                for (int i = 0; i < count; i++)
                {
                    input.Skip(2);
                    input.Skip(input.Length32());
                }
            }

            private Constant Get(int index, int tag)
            {
                if (index <= 0 || index >= pool.Length || pool[index]?.Tag != tag)
                    throw new InvalidDataException("Invalid class constant reference.");
                return pool[index];
            }
            private string Utf(int index) => Get(index, 1).Text;
            public object[] FindSmallVector(string key)
            {
                // The original normal-world secondary description vector is
                // outside the 40 required table offsets. Resolve its field,
                // not a guessed fixed offset. Only accept a constant vector.
                for (int p = 0; p + 2 < Initializer.Length; p++)
                {
                    int op = Initializer[p];
                    int size = op >= 2 && op <= 8 ? 1 : op == 16 || op == 18 ? 2 : op == 17 || op == 19 ? 3 : 0;
                    if (size == 0 || p + size + 1 >= Initializer.Length || Initializer[p + size] != 188 || Initializer[p + size + 1] != 9) continue;
                    try
                    {
                        var row = Evaluate(Initializer, p, key, Integer, Field);
                        if (row.Length == 6 && row.All(x => x is int)) return row;
                    }
                    catch (Exception) { }
                }
                return null;
            }
            // Locate an additional combat initializer by its exact putstatic field.
            // This is optional and does not change the forty-table startup contract.
            public object[] FindCombatArray(string key)
            {
                for (int end = 0; end + 2 < Initializer.Length; end++)
                {
                    if (Initializer[end] != 179) continue;
                    int index = (Initializer[end + 1] << 8) | Initializer[end + 2];
                    if (index <= 0 || index >= pool.Length || pool[index]?.Tag != 9 || Field(index) != key) continue;
                    for (int start = Math.Max(0, end - 2500); start < end; start++)
                    {
                        int op = Initializer[start];
                        int size = op >= 2 && op <= 8 ? 1 : op == 16 || op == 18 ? 2 : op == 17 || op == 19 ? 3 : 0;
                        if (size == 0 || start + size >= end || (Initializer[start + size] != 188 && Initializer[start + size] != 189)) continue;
                        try
                        {
                            var value = Evaluate(Initializer, start, key, Integer, Field);
                            if (value.Length > 0 && value.Length <= 32 &&
                                (key.EndsWith(".[[I", StringComparison.Ordinal)
                                    ? value.All(v => v is object[] row && row.Length >= 3 && row.All(x => x is int))
                                    : value.Length >= 3 && value.All(v => v is int))) return value;
                        }
                        catch (Exception) { /* Not the start of this initializer. */ }
                    }
                }
                return null;
            }
            public int? TryInteger(int index) => index > 0 && index < pool.Length && pool[index]?.Tag == 3 ? (int?)pool[index].A : null;
            public IEnumerable<int> ResourceReferences(string method, int mode = -1)
            {
                if (!AssetMethods.TryGetValue(method, out var body)) return Enumerable.Empty<int>();
                return Orphan3AssetReferences.Find(body, TryInteger, mode);
            }
            public int Integer(int index) => Get(index, 3).A;
            public string Field(int index) => Member(index, 9);
            public string Method(int index) => Member(index, 10);
            private string Member(int index, int tag)
            {
                Constant field = Get(index, tag);
                Constant name = Get(field.B, 12);
                return Utf(Get(field.A, 7).A) + "." + Utf(name.A) + "." + Utf(name.B);
            }
        }

        private readonly Dictionary<string, object[]> tables = new Dictionary<string, object[]>(StringComparer.Ordinal);
        public int Count => tables.Count;
        private ClassFile corridorClass, midletClass;
        private int[] normalSecondaryDescriptions;
        private readonly Dictionary<string, object[]> combatPointTables = new Dictionary<string, object[]>();
        internal int[] CombatPointRow(string key, int row = -1)
        {
            if (!combatPointTables.TryGetValue(key, out var values))
            {
                values = corridorClass?.FindCombatArray(key);
                combatPointTables.Add(key, values);
            }
            if (values == null) return System.Array.Empty<int>();
            if (row >= 0)
            {
                if (row >= values.Length || !(values[row] is object[] nested)) return System.Array.Empty<int>();
                values = nested;
            }
            return values.OfType<int>().ToArray();
        }
        public int[] PhoneResourceCandidates() => Vector("k.Y.[I").Take(6).ToArray();
        public int[] PictureResourceCandidates() => Vector("k.Y.[I").Skip(6).Take(2).ToArray();
        public int[] MapResourceCandidates() => midletClass.ResourceReferences("R()V")
            .Concat(midletClass.ResourceReferences("c(I)V")).Concat(midletClass.ResourceReferences("i(I)V"))
            .Concat(midletClass.ResourceReferences("<clinit>()V")).Distinct().ToArray();
        internal string MapMethodAudit() => midletClass.MethodAudit(midletClass.AssetMethods.Where(p=>p.Key=="R()V" || p.Key=="B(I)V" || p.Key=="c(I)V" || p.Key=="i(I)V" || p.Key=="<clinit>()V").ToDictionary(p=>p.Key,p=>p.Value));
        internal string PictureMethodAudit() => corridorClass == null ? "Missing k.class" : corridorClass.PictureAudit();
        internal int[][] CorridorBank(int world)
        {
            if (corridorClass == null || corridorClass.CorridorLoader == null)
                throw new InvalidDataException("Missing k.a(I)V corridor resource loader.");
            return Orphan3CorridorResources.Resolve(corridorClass.CorridorLoader, corridorClass.CorridorLoaderStatic,
                corridorClass.Integer, corridorClass.Field, corridorClass.Method,
                key => tables.TryGetValue(key, out var value) ? value : null, world);
        }

        // Offsets are method-relative in the verified v1.8.0 class files.
        private static readonly string[] Segments =
        {
            "GameMidlet|169:a.[[[I|3706:b.[[B|3916:c.[[B|4020:d.[[B",
            "a|0:a.[S|1002:b.[S|2010:a.[[S|3691:b.[[S|5608:c.[[S|7272:d.[[S|9293:e.[S|9334:a.[[I|10048:b.[[I|12479:c.[[I|16540:a.[[B|19315:b.[[B",
            "b|0:a.[[I|891:b.[[I|2358:a.[[S|3192:b.[[S|4578:a.[[[S|13800:a.[[B",
            "k|0:a.[[B|1485:a.[[[S|6836:b.[[B|7057:c.[[B|7167:d.[[B|7275:b.[[S|7519:a.[[S|8277:c.[[S|9008:d.[[S|9301:b.[[[S|10928:a.[[I|11302:b.[[I|11694:c.[[I|11733:b.[I|12034:e.[[I|12155:f.[[I|14668:X.[I|14701:Y.[I"
        };

        public static Orphan3ClassTables Load(string gameDataRoot)
        {
            var result = new Orphan3ClassTables();
            foreach (string segment in Segments)
            {
                string[] parts = segment.Split('|');
                string name = parts[0];
                // Always extract authoritative tables from original classes, not mods.
                var file = new ClassFile(File.ReadAllBytes(Path.Combine(gameDataRoot, "sh3", "raw", name + ".class")));
                if (file.Name != name) throw new InvalidDataException("Unexpected class name " + file.Name);
                if (name == "k") result.corridorClass = file;
                if (name == "GameMidlet") result.midletClass = file;
                if (name == "a")
                    result.normalSecondaryDescriptions = file.FindSmallVector("a.d.[S")?.Cast<int>().ToArray();
                for (int i = 1; i < parts.Length; i++)
                {
                    int colon = parts[i].IndexOf(':');
                    int offset = int.Parse(parts[i].Substring(0, colon), CultureInfo.InvariantCulture);
                    string field = name + "." + parts[i].Substring(colon + 1);
                    result.tables.Add(field, Evaluate(file.Initializer, offset, field, file.Integer, file.Field));
                }
            }
            if (result.Count != 40) throw new InvalidDataException("Unexpected table count.");
            return result;
        }

        internal static object[] Evaluate(byte[] code, int offset, string target,
            Func<int, int> integer, Func<int, string> field)
        {
            var input = new Orphan3Binary(code, offset);
            var stack = new Stack<object>();
            int cells = 0;
            while (input.Remaining > 0)
            {
                int at = input.Position;
                int op = input.U8();
                if (op == 1) stack.Push(null);
                else if (op >= 2 && op <= 8) stack.Push(op - 3);
                else if (op == 16) stack.Push(input.I8());
                else if (op == 17) stack.Push(input.I16());
                else if (op == 18) stack.Push(integer(input.U8()));
                else if (op == 19) stack.Push(integer(input.U16()));
                else if (op == 188 || op == 189)
                {
                    if (op == 188) input.U8(); else input.U16();
                    int length = (int)stack.Pop();
                    if (length < 0 || length > 100000 || (cells += length) > 1000000)
                        throw new InvalidDataException("Initializer array exceeds bounds.");
                    var array = new object[length];
                    if (op == 188) for (int i = 0; i < length; i++) array[i] = 0;
                    stack.Push(array);
                }
                else if (op == 89) stack.Push(stack.Peek());
                else if (op == 79 || op == 83 || op == 84 || op == 86)
                {
                    object value = stack.Pop();
                    int index = (int)stack.Pop();
                    var array = (object[])stack.Pop();
                    if (index < 0 || index >= array.Length) throw new InvalidDataException("Initializer index out of bounds.");
                    if (op == 84) value = (int)unchecked((sbyte)(int)value);
                    if (op == 86) value = (int)unchecked((short)(int)value);
                    array[index] = value;
                }
                else if (op == 179 && field(input.U16()) == target && stack.Count == 1)
                    return (object[])stack.Pop();
                else throw new InvalidDataException($"{target}: unsupported initializer instruction {op} at {at}.");
                if (stack.Count > 256) throw new InvalidDataException("Initializer stack overflow.");
            }
            throw new InvalidDataException("Initializer ended before " + target);
        }

        public int[] SecondaryDescriptions(int world)
        {
            if (world == 1) return normalSecondaryDescriptions ?? System.Array.Empty<int>();
            return Vector("a.e.[S");
        }
        public object[] Array(string key) => tables[key];
        public int[] Vector(string key) => Array(key).Cast<int>().ToArray();
        public int[][] Matrix(string key) => Array(key).Select(row => ((object[])row).Cast<int>().ToArray()).ToArray();
        public int[][][] Cube(string key) => Array(key).Select(row => ((object[])row)
            .Select(part => ((object[])part).Cast<int>().ToArray()).ToArray()).ToArray();

        public string ToJson()
        {
            var output = new StringBuilder("{\n");
            bool first = true;
            foreach (var entry in tables.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (!first) output.Append(",\n");
                first = false;
                output.Append('"').Append(entry.Key).Append("\":");
                Append(output, entry.Value);
            }
            return output.Append("\n}\n").ToString();
        }

        private static void Append(StringBuilder output, object value)
        {
            if (value == null) output.Append("null");
            else if (value is int number) output.Append(number.ToString(CultureInfo.InvariantCulture));
            else
            {
                output.Append('[');
                var array = (object[])value;
                for (int i = 0; i < array.Length; i++)
                {
                    if (i > 0) output.Append(',');
                    Append(output, array[i]);
                }
                output.Append(']');
            }
        }
    }
}
