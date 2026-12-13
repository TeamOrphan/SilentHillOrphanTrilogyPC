using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace SilentHillPort.Core
{
    public sealed class ScriptDatabase
    {
        readonly Dictionary<string, ScriptDefinition> scripts = new Dictionary<string, ScriptDefinition>(StringComparer.Ordinal);
        public IReadOnlyDictionary<string, ScriptDefinition> Scripts => scripts;
        public ScriptDefinition Get(string id) => scripts[id];
        internal void Add(ScriptDefinition script) => scripts.Add(script.Id, script);
        public static ScriptDatabase Load(string directory)
        {
            var db = new ScriptDatabase();
            foreach (string path in Directory.GetFiles(directory, "*.bin").OrderBy(p => p, StringComparer.Ordinal)) {
                string id = Path.GetFileNameWithoutExtension(path); db.scripts.Add(id, ScriptDecoder.Decode(id, File.ReadAllBytes(path)));
            }
            if (db.scripts.Count == 0) throw new InvalidDataException("No scripts in " + directory);
            return db;
        }
        public string Audit()
        {
            int entries = 0, roots = 0, nodes = 0; var slots = new HashSet<int>(); var ops = new HashSet<int>();
            foreach (var s in scripts.Values) {
                entries += s.Entries.Count; slots.UnionWith(s.Entries.Keys); roots += s.Instructions.Count;
                foreach (var n in s.Instructions.Values) { nodes += n.CountNodes(); Collect(n, ops); }
            }
            return $"Scripts: {scripts.Count}\nEntries: {entries}\nRoots: {roots}\nNodes: {nodes}\nOpcodes: {ops.Count}\nSlots: {slots.Count}";
        }
        static void Collect(Instruction n, HashSet<int> ops) { ops.Add(n.Opcode); foreach (var c in n.Operands) Collect(c, ops); }
    }
}
