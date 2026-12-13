using System;
using System.IO;

namespace SilentHillPort.Core
{
    public sealed class Orphan1GameRuntime : GameRuntimeBase
    {
        public override bool IsSequel => false;
        public override string ResourceFolder => "sh";
        public override string LanguageFolder => "sh/lan";
        public override string LogFolder => "log";
        public override string CheckpointFile => "checkpoint.json";
        public override string PreferencePrefix => "SHO.";

        public override SilentHillPort.Unity.CheckpointStore CreateCheckpoint(string root, RoomDatabase rooms, ScriptDatabase scripts)
        {
            return new SilentHillPort.Unity.Orphan1CheckpointRuntime(Path.Combine(root, "saves", CheckpointFile), rooms, scripts);
        }

        public override RoomRuntime CreateRoom(RoomDatabase rooms, ScriptDatabase scripts,
            LocalizationDatabase localization, Action<string> trace)
        {
            return new Orphan1RoomRuntime(rooms, scripts, localization, trace);
        }

        public override ScriptRuntimeHost CreateHost(GameState state,
            LocalizationDatabase localization, Action<string> trace)
        {
            return new Orphan1ScriptRuntimeHost(state, localization, trace);
        }
    }
}
