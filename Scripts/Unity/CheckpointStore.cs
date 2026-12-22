using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public abstract class CheckpointStore
    {
        public virtual bool SupportsSaving => true;
        public abstract bool Exists { get; }
        public abstract bool HasValidCheckpoint();
        public abstract bool TryPreview(out string characterKey, out string room);
        public abstract void Write(RoomRuntime room, ScriptExecutionContext context);
        public abstract void Restore(RoomRuntime room);
    }
}
