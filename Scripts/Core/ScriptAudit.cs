using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using System.Security.Cryptography;
namespace SilentHillPort.Core
{
    public static class ScriptAudit
    {
        static string Q(string s) => AuditLog.JsonString(s);
        static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        static string Array(IEnumerable<string> values) => "[" + string.Join(", ", values) + "]";
        static string Node(Instruction n) {
            string literal = n.Literal is int ? N((int)n.Literal) : Q(n.Literal as string);
            string jump = n.Opcode == 3 || n.Opcode == 4 ? ", \"jumpTarget\": " + N(n.End + (int)n.Operands[n.Opcode == 3 ? 0 : 1].Literal) : "";
            return "{\"offset\": " + N(n.Offset) + ", \"end\": " + N(n.End) + ", \"opcode\": " + N(n.Opcode) + ", \"literal\": " + literal + jump + ", \"operands\": " + Array(n.Operands.Select(Node)) + "}";
        }
        static string Definition(ScriptDefinition s) {
            return "{\n  \"id\": " + Q(s.Id) + ",\n  \"symbols\": " + Array(s.Symbols.Select(Q)) +
                ",\n  \"dependenciesRaw\": {" + string.Join(", ", s.Dependencies.OrderBy(x=>x.Key).Select(x=>Q(N(x.Key))+": "+Array(x.Value.Select(N)))) + "}" +
                ",\n  \"defaultType\": " + N(s.DefaultType) + ",\n  \"defaultRaw\": " + (s.DefaultRaw.HasValue ? N(s.DefaultRaw.Value) : "null") +
                ",\n  \"entries\": {" + string.Join(", ", s.Entries.OrderBy(x=>x.Key).Select(x=>Q(N(x.Key))+": "+N(x.Value))) + "}" +
                ",\n  \"codeHex\": " + Q(BitConverter.ToString(s.Code).Replace("-", "")) +
                ",\n  \"instructions\": [\n    " + string.Join(",\n    ", s.Instructions.Values.Select(Node)) + "\n  ]\n}";
        }
        static void Count(Instruction n, int[] counts) { counts[n.Opcode]++; foreach(var c in n.Operands) Count(c, counts); }
        public static ScriptDatabase LoadAndExport(string gameDataRoot, GameRuntimeBase profile = null)
        {
            profile = profile ?? new Orphan1GameRuntime();
            var log = new AuditLog(gameDataRoot, "scripts", profile);
            log.Write("summary.txt", "IN PROGRESS\n");
            // Remove only files owned by this exporter, never source resources.
            string decoded = Path.Combine(log.DirectoryPath, "decoded"); Directory.CreateDirectory(decoded);
            foreach(string p in Directory.GetFiles(decoded,"*.json")) File.Delete(p);
            foreach(string name in new[]{"database.json","opcode_usage.csv","entry_slot_usage.csv","source_manifest.csv","errors.txt"}) File.Delete(Path.Combine(log.DirectoryPath,name));
            var errors = new List<string>(); var manifest = new StringBuilder("file,bytes,sha256,status\n");
            var definitions = new List<string>(); var ops = new int[64]; var slots = new int[256];
            var db = new ScriptDatabase(); int files = 0;
            try {
                foreach(string path in Directory.GetFiles(Path.Combine(gameDataRoot,profile.ResourceFolder,"scr"),"*.bin").OrderBy(p=>p,StringComparer.Ordinal)) {
                    files++; string id = Path.GetFileNameWithoutExtension(path); byte[] bytes = null; string hash = ""; string status = "failed";
                    try {
                        bytes = File.ReadAllBytes(ResourceResolver.ReplacePath(gameDataRoot,path)); using(var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                        var s = ScriptDecoder.Decode(id,bytes); string json = Definition(s);
                        File.WriteAllText(Path.Combine(decoded,id+".json"),json,new UTF8Encoding(false));
                        db.Add(s); definitions.Add(json); foreach(var n in s.Instructions.Values) Count(n,ops); foreach(int slot in s.Entries.Keys) slots[slot]++;
                        status = "ok";
                    } catch(Exception ex) { errors.Add(path+"\n"+ex); }
                    manifest.Append('"').Append(Path.GetFileName(path).Replace("\"","\"\"")).Append("\",").Append(bytes == null ? "" : N(bytes.Length)).Append(',').Append(hash).Append(',').Append(status).Append('\n');
                }
                if(files==0) errors.Add("No script files found.");
                if (profile.IsSequel && files != 446) errors.Add("Expected 446 sequel scripts.");
            } catch(Exception ex) { errors.Add(ex.ToString()); }
            log.Write("database.json", "{\n  \"complete\": "+(errors.Count==0?"true":"false")+",\n  \"scripts\": [\n"+string.Join(",\n",definitions)+"\n  ]\n}");
            log.Write("opcode_usage.csv", "opcode,count\n"+string.Join("\n",Enumerable.Range(0,ops.Length).Where(i=>ops[i]>0).Select(i=>N(i)+","+N(ops[i])))+"\n");
            log.Write("entry_slot_usage.csv", "slot,count\n"+string.Join("\n",Enumerable.Range(0,slots.Length).Where(i=>slots[i]>0).Select(i=>N(i)+","+N(slots[i])))+"\n");
            log.Write("source_manifest.csv",manifest.ToString()); log.Write("errors.txt",errors.Count==0?"No errors.\n":string.Join("\n\n",errors));
            log.Write("summary.txt",(errors.Count==0?"PASS":"FAIL")+"\nFiles found: "+files+"\nErrors: "+errors.Count+"\n"+db.Audit()+(profile.IsSequel ? "\nExpected sequel corpus: 446 scripts." : "\nExpected original corpus: 533 scripts, 1845 entries, 6487 roots, 17590 nodes, 45 opcodes, 34 slots.")+"\nOffsets are relative to instruction data; dependencies are raw encoded values.\n");
            if(errors.Count!=0) throw new InvalidDataException("Script audit failed; see "+log.DirectoryPath);
            return db;
        }
    }
}
