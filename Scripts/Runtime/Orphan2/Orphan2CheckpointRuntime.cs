using System;
using System.IO;
using System.Linq;
using UnityEngine;
using SilentHillPort.Core;
using Save = SilentHillPort.Unity.Orphan1CheckpointRuntime.Save;
using Pair = SilentHillPort.Unity.Orphan1CheckpointRuntime.Pair;
using Item = SilentHillPort.Unity.Orphan1CheckpointRuntime.Item;
using Setting = SilentHillPort.Unity.Orphan1CheckpointRuntime.Setting;
using Value = SilentHillPort.Unity.Orphan1CheckpointRuntime.Value;

namespace SilentHillPort.Unity
{
    public sealed class Orphan2CheckpointRuntime : CheckpointStore
    {
        private readonly string path;
        private readonly RoomDatabase rooms;
        private readonly ScriptDatabase scripts;

        public Orphan2CheckpointRuntime(string path, RoomDatabase rooms, ScriptDatabase scripts)
        {
            this.path = path;
            this.rooms = rooms;
            this.scripts = scripts;
        }

        public override bool Exists => File.Exists(path) || File.Exists(path + ".bak");

        private Save Read()
        {
            Exception error = null;
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    var save = JsonUtility.FromJson<Save>(File.ReadAllText(candidate));
                    Validate(save);
                    return save;
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            }
            throw new InvalidDataException("No readable sequel checkpoint", error);
        }

        public override bool HasValidCheckpoint()
        {
            try { Read(); return true; }
            catch (Exception) { return false; }
        }

        public override bool TryPreview(out string characterKey, out string room)
        {
            characterKey=room=null;
            try { var save=Read(); characterKey=save.variables.FirstOrDefault(x=>x.key=="lg")?.value; room=save.room; return true; }
            catch(Exception) { return false; }
        }

        public override void Write(RoomRuntime room, ScriptExecutionContext context)
        {
            // The original save operation captures the current room, not the next transition.
            var state = room.State;
            var save = new Save
            {
                version = 2,
                room = room.RoomId,
                source = context.Script.Id,
                history = room.History.ToArray(),
                variables = state.Variables.Select(x => new Pair { key = x.Key, value = x.Value }).ToArray(),
                keys = state.ActionKeys.Select(x => new Pair { key = x.Key, value = x.Value }).ToArray(),
                items = state.Inventory.Select(x => new Item { key = x.Key, count = x.Value }).ToArray(),
                settings = state.Settings.Select(x => new Setting
                {
                    key = x.Key,
                    values = x.Value.Select(v => v is int i
                        ? new Value { integer = true, number = i }
                        : new Value { text = ScriptValue.Str(v) }).ToArray()
                }).ToArray()
            };
            Validate(save);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(save, true));
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }

        private void Validate(Save save)
        {
            if (save == null || save.version != 2 || save.room == null ||
                !rooms.Rooms.ContainsKey(save.room) || save.history == null ||
                save.history.Any(x => x == null || !rooms.Rooms.ContainsKey(x)) ||
                save.variables == null || save.keys == null || save.items == null || save.settings == null)
                throw new InvalidDataException("Invalid sequel checkpoint structure");
            if (save.variables.Any(x => x == null || x.value == null) ||
                save.keys.Any(x => x == null || x.value == null || !scripts.Scripts.ContainsKey(x.value)) ||
                save.items.Any(x => x == null || x.key == null || x.count <= 0 || !scripts.Scripts.ContainsKey(x.key)) ||
                save.settings.Any(x => x == null || x.values == null || x.values.Any(v => v == null || (!v.integer && v.text == null))))
                throw new InvalidDataException("Invalid sequel checkpoint values");
            foreach (var keys in new[] { save.variables.Select(x => x.key), save.keys.Select(x => x.key),
                save.items.Select(x => x.key), save.settings.Select(x => x.key) })
            {
                if (keys.Any(string.IsNullOrEmpty) || keys.Distinct(StringComparer.Ordinal).Count() != keys.Count())
                    throw new InvalidDataException("Invalid or duplicate checkpoint keys");
            }
        }

        public override void Restore(RoomRuntime room)
        {
            var save = Read();
            foreach (var pair in save.variables) room.State.Set(pair.key, pair.value);
            foreach (var pair in save.keys) room.State.ActionKeys.Add(pair.key, pair.value);
            foreach (var item in save.items) room.State.Add(item.key, item.count);
            foreach (var setting in save.settings)
                room.State.Settings.Add(setting.key, setting.values.Select(v => v.integer ? (object)v.number : v.text).ToArray());
            room.History.AddRange(save.history);
            room.Load(save.room);
        }
    }
}
