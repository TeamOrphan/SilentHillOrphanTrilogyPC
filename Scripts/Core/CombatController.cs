using System;

namespace SilentHillPort.Core
{
    public abstract class CombatController
    {
        public Func<RoomObjectState, bool> TargetTest;
        public CombatAttackDebug LastAttackDebug { get; protected set; }
        public virtual RoomObjectState Monster { get; protected set; }
        public virtual bool Active => false;
        public virtual bool AimPaused => false;
        public virtual bool TryCancelAim() => false;
        public virtual long PresentationTime(long now) => now;
        public virtual long ObjectPresentationTime(RoomObjectState item, long now) => now;

        protected static void ShiftAnimationStarts(RoomObjectState item, long elapsed)
        {
            for (int i = 0; i < item.AnimationStart.Length; i++)
            {
                if (item.Animations[i] != null) item.AnimationStart[i] += elapsed;
            }
        }
        public virtual bool PlayerDead { get; protected set; }
        public virtual bool Equipped { get; protected set; }
        public virtual int AimX => 0;
        public virtual int AimY => 0;
        public virtual bool Focused => false;
        public virtual bool Reloading => false;
        public virtual float ReloadProgress => 0f;
        public virtual bool CanReload => false;
        public virtual bool CanEquip => false;
        public virtual void RequestReload() { }
        public virtual void UpdateReload() { }
        public virtual void ToggleWeapon() { }
        public virtual void Reset() { }
        public virtual void ResetForDeath() => Reset();
        public virtual void Input(int x, int y, bool valid, bool fire) { }
        public virtual void Step(RoomObjectState monster, long milliseconds) { }
    }
}
