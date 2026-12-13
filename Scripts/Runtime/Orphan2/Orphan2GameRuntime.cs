using System;
using System.IO;

namespace SilentHillPort.Core
{
    public sealed class Orphan2GameRuntime : GameRuntimeBase
    {
        public override bool IsSequel => true;
        public override string ResourceFolder { get; }
        public override string LanguageFolder => "sh2/lan";
        public override string LogFolder => "log/sh2";
        public override string CheckpointFile => "checkpoint_sh2.json";
        public override string PreferencePrefix => "SHO2.";

        public Orphan2GameRuntime(string root)
        {
            ResourceFolder = Directory.Exists(Path.Combine(root, "sh2", "scr"))
                ? "sh2" : Path.Combine("sh2", "a");
        }

        public override SilentHillPort.Unity.CheckpointStore CreateCheckpoint(string root, RoomDatabase rooms, ScriptDatabase scripts)
        {
            return new SilentHillPort.Unity.Orphan2CheckpointRuntime(Path.Combine(root, "saves", CheckpointFile), rooms, scripts);
        }

        public override RoomRuntime CreateRoom(RoomDatabase rooms, ScriptDatabase scripts,
            LocalizationDatabase localization, Action<string> trace)
        {
            return new Orphan2RoomRuntime(rooms, scripts, localization, trace);
        }

        public override ScriptRuntimeHost CreateHost(GameState state,
            LocalizationDatabase localization, Action<string> trace)
        {
            return new Orphan2ScriptRuntimeHost(state, localization, trace);
        }
    }
}
