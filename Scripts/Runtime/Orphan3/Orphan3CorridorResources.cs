using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    // Local, bounded symbolic replay of k.a(I)V only. No Java objects are
    // instantiated and no original method is invoked. Resource-load calls
    // produce typed IDs; other calls cannot mutate PC game state.
    internal static class Orphan3CorridorResources
    {
        private sealed class Resource
        {
            public int Id;
            public string Type;
        }

        private static readonly string[] SpriteFields = { "b", "b", "c", "c", "e", "e", "d", "d", "g", "g", "h", "h", "f", "f" };
        private static readonly string[] AnimationFields = { "b", "c", "d", "e", "h", "i", "f", "g", "l", "m", "n", "o", "j", "k" };
        private static readonly object Unknown = new object();

        internal static int[][] Resolve(byte[] code, bool isStatic, Func<int, int> integer,
            Func<int, string> field, Func<int, string> method, Func<string, object> table, int world)
        {
            if (world != 1 && world != 2) throw new ArgumentOutOfRangeException(nameof(world));
            try
            {
                return MakeBank(Replay(code, isStatic, integer, field, method, table, world), world);
            }
            catch (Exception replayError)
            {
                try { return MakeBank(DirectLoads(code, integer, field, method, world), world); }
                catch (Exception directError)
                {
                    throw new InvalidDataException("Loader replay: " + replayError.Message + " / direct-load scan: " + directError.Message, replayError);
                }
            }
        }

        private static int[][] MakeBank(Dictionary<string, object> fields, int world)
        {
            var result = new int[14][];
            for (int i = 0; i < result.Length; i++)
                result[i] = new[] { GetResource(fields, SpriteFields[i], "Lc;"), GetResource(fields, AnimationFields[i], "Ll;") };
            // Cross-check the already proven opening bank instead of accepting
            // a wrongly selected C branch or unrelated initializer.
            if (world == 1 && (result[10][0] != 0x0100022d || result[10][1] != 0x0100008d ||
                result[11][1] != 0x0100013f || result[12][0] != 0x01000176 ||
                result[12][1] != 0x0100007b || result[13][1] != 0x01000128))
                throw new InvalidDataException("Corridor resource bank disagrees with the opening reference.");
            return result;
        }

        // Secondary audit path for the common constant/call/store pattern.
        // Bank ordering is calibrated by the independently known normal-world
        // opening fields, never guessed from resource file numbering.
        private static Dictionary<string, object> DirectLoads(byte[] code, Func<int, int> integer,
            Func<int, string> field, Func<int, string> method, int world)
        {
            var instructions = new List<int>();
            for (int pc = 0; pc < code.Length;)
            {
                instructions.Add(pc);
                pc += InstructionLength(code, pc);
            }
            var found = new Dictionary<string, List<int>>();
            for (int i = 2; i < instructions.Count; i++)
            {
                int at = instructions[i], call = instructions[i - 1];
                if ((code[at] != 179 && code[at] != 181) || code[call] != 184) continue;
                string key = field(Word(code, at + 1));
                if (!key.StartsWith("k.", StringComparison.Ordinal) ||
                    !(key.EndsWith(".Lc;", StringComparison.Ordinal) || key.EndsWith(".Ll;", StringComparison.Ordinal))) continue;
                string target = method(Word(code, call + 1));
                if (!(target.StartsWith("m.", StringComparison.Ordinal) || target.StartsWith("l.", StringComparison.Ordinal))) continue;
                string signature = target.Substring(target.IndexOf('('));
                int count = ArgumentCount(signature);
                if (count < 1 || i - 1 - count < 0) continue;
                var args = new List<int>();
                for (int j = i - 1 - count; j < i - 1; j++)
                {
                    int? arg = ConstantAt(code, instructions[j], integer);
                    if (!arg.HasValue) break;
                    args.Add(arg.Value);
                }
                if (args.Count != count) continue;
                var ids = args.Where(n => (n >> 24) == 1 && (n & 0xffffff) < 577).Distinct().ToArray();
                if (ids.Length != 1) continue;
                if (!found.TryGetValue(key, out var values)) found.Add(key, values = new List<int>());
                if (!values.Contains(ids[0])) values.Add(ids[0]);
            }
            var normal = new Dictionary<string, int>
            {
                {"k.h.Lc;", 0x0100022d}, {"k.n.Ll;", 0x0100008d}, {"k.o.Ll;", 0x0100013f},
                {"k.f.Lc;", 0x01000176}, {"k.j.Ll;", 0x0100007b}, {"k.k.Ll;", 0x01000128}
            };
            int bank = -1;
            foreach (var witness in normal)
            {
                if (!found.TryGetValue(witness.Key, out var values) || !values.Contains(witness.Value) || values.Count > 2)
                    throw new InvalidDataException("Missing normal-world witness " + witness.Key);
                if (values.Count == 1) continue;
                int index = values.IndexOf(witness.Value);
                if (bank >= 0 && bank != index) throw new InvalidDataException("Inconsistent corridor bank order.");
                bank = index;
            }
            if (bank < 0 && found.Values.Any(x => x.Count > 1))
                throw new InvalidDataException("Cannot disambiguate direct-load banks.");
            var result = new Dictionary<string, object>();
            foreach (var entry in found)
            {
                if (entry.Value.Count > 2) continue;
                int index = entry.Value.Count == 1 ? 0 : world == 1 ? bank : 1 - bank;
                string type = entry.Key.Substring(entry.Key.LastIndexOf('.') + 1);
                result[entry.Key] = new Resource { Id = entry.Value[index], Type = type };
            }
            return result;
        }

        private static int? ConstantAt(byte[] code, int pc, Func<int, int> integer)
        {
            int op = code[pc];
            if (op >= 2 && op <= 8) return op - 3;
            if (op == 16) return unchecked((sbyte)code[pc + 1]);
            if (op == 17) return unchecked((short)Word(code, pc + 1));
            if (op == 18 || op == 19)
            {
                try { return integer(op == 18 ? code[pc + 1] : Word(code, pc + 1)); }
                catch (InvalidDataException) { return null; }
            }
            return null;
        }

        private static int InstructionLength(byte[] code, int pc)
        {
            int op = code[pc];
            if (op == 170 || op == 171)
            {
                int aligned = (pc + 4) & ~3;
                int entries = op == 170 ? Dword(code, aligned + 8) - Dword(code, aligned + 4) + 1 : Dword(code, aligned + 4);
                if (entries < 0 || entries > 4096) throw new InvalidDataException("Invalid loader switch size.");
                return aligned - pc + (op == 170 ? 12 + 4 * entries : 8 + 8 * entries);
            }
            if (op == 196) return code[pc + 1] == 132 ? 6 : 4;
            if (op == 197) return 4;
            if (op == 185 || op == 186 || op == 200 || op == 201) return 5;
            if (op == 17 || op == 19 || op == 20 || op == 132 || (op >= 153 && op <= 168) ||
                (op >= 178 && op <= 184) || op == 187 || op == 189 || op == 192 || op == 193 || op == 198 || op == 199) return 3;
            if (op == 16 || op == 18 || (op >= 21 && op <= 25) || (op >= 54 && op <= 58) || op == 169 || op == 188) return 2;
            return 1;
        }

        private static int GetResource(Dictionary<string, object> fields, string name, string type)
        {
            string key = "k." + name + "." + type;
            if (!fields.TryGetValue(key, out var value) || !(value is Resource resource) || resource.Type != type)
                throw new InvalidDataException("Unresolved corridor field " + key);
            return resource.Id;
        }

        private static int Number(object value)
        {
            if (value is int number) return number;
            throw new InvalidDataException("Nonconstant value in corridor loader arithmetic or branch.");
        }

        private static int Word(byte[] code, int offset) => (code[offset] << 8) | code[offset + 1];
        private static int Dword(byte[] code, int offset) => unchecked((int)(((uint)Word(code, offset) << 16) | (uint)Word(code, offset + 2)));

        private static int ArgumentCount(string signature)
        {
            int count = 0;
            for (int i = 1; signature[i] != ')'; i++)
            {
                while (signature[i] == '[') i++;
                if (signature[i] == 'L') i = signature.IndexOf(';', i);
                count++;
            }
            return count;
        }

        private static object ReadField(Dictionary<string, object> fields, Func<string, object> table, string key)
        {
            if (fields.TryGetValue(key, out var value)) return value;
            object array = table(key);
            if (array != null) return array;
            string type = key.Substring(key.LastIndexOf('.') + 1);
            // Fresh graphics fields have Java default values. Do not invent a
            // nonzero field or evaluate unrelated native game code.
            return type.StartsWith("L", StringComparison.Ordinal) || type.StartsWith("[", StringComparison.Ordinal) ? null : (object)0;
        }

        private static object Call(string name, object[] args, int world)
        {
            string signature = name.Substring(name.IndexOf('('));
            string type = signature.Substring(signature.IndexOf(')') + 1);
            if ((name.StartsWith("m.", StringComparison.Ordinal) && type == "Lc;") ||
                (name.StartsWith("l.", StringComparison.Ordinal) && type == "Ll;"))
            {
                int[] candidates = args.OfType<int>().Where(i => (i >> 24) == 1 && (i & 0xffffff) < 577).Distinct().ToArray();
                if (candidates.Length != 1)
                    throw new InvalidDataException("Ambiguous indexed corridor resource arguments for " + name);
                int id = candidates[0];
                if ((id >> 24) != 1 || (id & 0xffffff) >= 577)
                    throw new InvalidDataException("Unexpected indexed corridor resource " + id.ToString("x8"));
                return new Resource { Id = id, Type = type };
            }
            if (name == "GameMidlet.h.()I") return world;
            // Resource release/reset calls have no simulated external effects.
            // Unknown return values cannot control a branch or become a resource ID.
            return Unknown;
        }

        private static Dictionary<string, object> Replay(byte[] code, bool isStatic, Func<int, int> integer,
            Func<int, string> field, Func<int, string> method, Func<string, object> table, int world)
        {
            var stack = new Stack<object>();
            var fields = new Dictionary<string, object>();
            var locals = new object[256];
            locals[0] = isStatic ? (object)world : Unknown;
            if (!isStatic) locals[1] = world;
            int pc = 0;
            for (int steps = 0; steps < 20000; steps++)
            {
                if (pc < 0 || pc >= code.Length) throw new InvalidDataException("Corridor loader branch outside method.");
                int at = pc, op = code[pc++];
                try
                {
                    if (op == 0) continue;
                    if (op == 1) { stack.Push(null); continue; }
                    if (op >= 2 && op <= 8) { stack.Push(op - 3); continue; }
                    if (op == 16) { stack.Push((int)unchecked((sbyte)code[pc++])); continue; }
                    if (op == 17) { stack.Push((int)unchecked((short)Word(code, pc))); pc += 2; continue; }
                    if (op == 18 || op == 19)
                    {
                        int index = op == 18 ? code[pc++] : Word(code, pc);
                        if (op == 19) pc += 2;
                        stack.Push(integer(index)); continue;
                    }
                    if (op == 21 || op == 25) { stack.Push(locals[code[pc++]]); continue; }
                    if (op >= 26 && op <= 29) { stack.Push(locals[op - 26]); continue; }
                    if (op >= 42 && op <= 45) { stack.Push(locals[op - 42]); continue; }
                    if (op == 54 || op == 58) { locals[code[pc++]] = stack.Pop(); continue; }
                    if (op >= 59 && op <= 62) { locals[op - 59] = stack.Pop(); continue; }
                    if (op >= 75 && op <= 78) { locals[op - 75] = stack.Pop(); continue; }
                    if (op == 46 || op == 50 || op == 51 || op == 52 || op == 53)
                    {
                        int index = Number(stack.Pop());
                        var array = (object[])stack.Pop(); stack.Push(array[index]); continue;
                    }
                    if (op == 87) { stack.Pop(); continue; }
                    if (op == 88) { stack.Pop(); stack.Pop(); continue; }
                    if (op == 89) { stack.Push(stack.Peek()); continue; }
                    if (op == 90)
                    {
                        object top = stack.Pop(), below = stack.Pop();
                        stack.Push(top); stack.Push(below); stack.Push(top); continue;
                    }
                    if (op == 95) { object a = stack.Pop(), b = stack.Pop(); stack.Push(a); stack.Push(b); continue; }
                    if (op == 116) { stack.Push(-Number(stack.Pop())); continue; }
                    if (op == 132) { int i = code[pc++]; locals[i] = Number(locals[i]) + unchecked((sbyte)code[pc++]); continue; }
                    if (op >= 145 && op <= 147)
                    {
                        int n = Number(stack.Pop());
                        stack.Push(op == 145 ? (int)unchecked((sbyte)n) : op == 146 ? n & 65535 : (int)unchecked((short)n)); continue;
                    }
                    if (op == 96 || op == 100 || op == 104 || op == 108 || op == 112 ||
                        op == 120 || op == 122 || op == 124 || op == 126 || op == 128 || op == 130)
                    {
                        int b = Number(stack.Pop()), a = Number(stack.Pop()), n;
                        switch (op)
                        {
                            case 96: n = a + b; break; case 100: n = a - b; break;
                            case 104: n = a * b; break; case 108: n = a / b; break; case 112: n = a % b; break;
                            case 120: n = a << b; break; case 122: n = a >> b; break; case 124: n = (int)((uint)a >> b); break;
                            case 126: n = a & b; break; case 128: n = a | b; break; default: n = a ^ b; break;
                        }
                        stack.Push(n); continue;
                    }
                    if ((op >= 153 && op <= 167) || op == 198 || op == 199)
                    {
                        int destination = at + unchecked((short)Word(code, pc)); pc += 2;
                        bool branch;
                        if (op == 167) branch = true;
                        else if (op == 198 || op == 199)
                        {
                            object value = stack.Pop();
                            if (ReferenceEquals(value, Unknown)) throw new InvalidDataException("Unknown null test.");
                            branch = op == 198 ? value == null : value != null;
                        }
                        else if (op == 165 || op == 166)
                        {
                            object b = stack.Pop(), a = stack.Pop();
                            if (ReferenceEquals(a, Unknown) || ReferenceEquals(b, Unknown)) throw new InvalidDataException("Unknown reference test.");
                            branch = op == 165 ? ReferenceEquals(a, b) : !ReferenceEquals(a, b);
                        }
                        else
                        {
                            int b = op >= 159 ? Number(stack.Pop()) : 0, a = Number(stack.Pop());
                            int comparison = op >= 159 ? op - 159 : op - 153;
                            branch = comparison == 0 ? a == b : comparison == 1 ? a != b : comparison == 2 ? a < b : comparison == 3 ? a >= b : comparison == 4 ? a > b : a <= b;
                        }
                        if (branch) pc = destination;
                        continue;
                    }
                    if (op == 170 || op == 171)
                    {
                        int value = Number(stack.Pop());
                        pc = (pc + 3) & ~3;
                        int offset = Dword(code, pc); pc += 4;
                        if (op == 170)
                        {
                            int low = Dword(code, pc), high = Dword(code, pc + 4); pc += 8;
                            if (value >= low && value <= high) offset = Dword(code, pc + (value - low) * 4);
                        }
                        else
                        {
                            int count = Dword(code, pc); pc += 4;
                            if (count < 0 || count > 4096) throw new InvalidDataException("Invalid switch count.");
                            for (int i = 0; i < count; i++, pc += 8)
                                if (Dword(code, pc) == value) offset = Dword(code, pc + 4);
                        }
                        pc = at + offset; continue;
                    }
                    if (op == 177) return fields;
                    if (op >= 178 && op <= 181)
                    {
                        string key = field(Word(code, pc)); pc += 2;
                        if (op == 178 || op == 180)
                        {
                            if (op == 180) stack.Pop();
                            stack.Push(key == "GameMidlet.C.I" ? (object)world : ReadField(fields, table, key));
                        }
                        else
                        {
                            object value = stack.Pop(); if (op == 181) stack.Pop();
                            fields[key] = value;
                        }
                        continue;
                    }
                    if (op >= 182 && op <= 184)
                    {
                        string target = method(Word(code, pc)); pc += 2;
                        string signature = target.Substring(target.IndexOf('('));
                        var args = new object[ArgumentCount(signature)];
                        for (int i = args.Length - 1; i >= 0; i--) args[i] = stack.Pop();
                        if (op != 184) stack.Pop();
                        object result = Call(target, args, world);
                        if (!signature.EndsWith("V", StringComparison.Ordinal)) stack.Push(result);
                        continue;
                    }
                    if (op == 187) { pc += 2; stack.Push(new object()); continue; }
                    if (op == 188 || op == 189)
                    {
                        pc += op == 188 ? 1 : 2;
                        int length = Number(stack.Pop());
                        if (length < 0 || length > 4096) throw new InvalidDataException("Oversized loader array.");
                        var array = new object[length];
                        if (op == 188) for (int i = 0; i < length; i++) array[i] = 0;
                        stack.Push(array); continue;
                    }
                    if (op == 190) { stack.Push(((object[])stack.Pop()).Length); continue; }
                    if (op == 192) { pc += 2; continue; }
                    throw new InvalidDataException("Unsupported loader opcode " + op);
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException($"k.a(I)V C={world}, offset {at}, opcode {op}: {ex.Message}", ex);
                }
            }
            throw new InvalidDataException("Corridor loader instruction budget exceeded.");
        }
    }
}
