using System;

namespace SilentHillPort.Core
{
    public abstract class GameRuntimeBase
    {
        public string Relative(string path) => System.IO.Path.Combine(ResourceFolder, path);
        public abstract string LanguageFolder { get; }
        public abstract string LogFolder { get; }
        public abstract string CheckpointFile { get; }
        public abstract SilentHillPort.Unity.CheckpointStore CreateCheckpoint(string root, RoomDatabase rooms, ScriptDatabase scripts);
        public abstract bool IsSequel { get; }
        public abstract string ResourceFolder { get; }
        public abstract string PreferencePrefix { get; }

        public static GameRuntimeBase Create(string root, bool sequel)
        {
            return sequel ? (GameRuntimeBase)new Orphan2GameRuntime(root) : new Orphan1GameRuntime();
        }

        public abstract RoomRuntime CreateRoom(RoomDatabase rooms, ScriptDatabase scripts,
            LocalizationDatabase localization, Action<string> trace);

        public abstract ScriptRuntimeHost CreateHost(GameState state,
            LocalizationDatabase localization, Action<string> trace);
    }
}
