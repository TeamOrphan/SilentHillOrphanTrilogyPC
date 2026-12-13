using System;
using System.Linq;

namespace SilentHillPort.Core
{
    /// <summary>
    /// Temporary progression-only adapter. It dispatches the original damage
    /// callback, but does not simulate player aiming, ammo or enemy attacks.
    /// Remove the bypass when the native weapon adapter is implemented.
    /// </summary>
    public sealed class Orphan2CombatBypass : CombatController
    {
        private const int InitialDelayMilliseconds = 500;
        private const int HitDelayMilliseconds = 300;

        private readonly RoomRuntime room;
        private readonly Action<string> trace;
        private bool bypassActive;
        private bool netRequested;
        private long nextHitAt;

        public Orphan2CombatBypass(RoomRuntime room, Action<string> trace)
        {
            this.room = room;
            this.trace = trace;
        }

        public override bool Active => bypassActive;

        public override void Reset()
        {
            bypassActive = false;
            netRequested = false;
            nextHitAt = 0;
        }

        public void RequestWeaponTargetBypass()
        {
            // Deliberate debug action, not an automatic puzzle solution.
            netRequested = room.RoomId == "c";
        }

        internal bool AdvanceBypass()
        {
            if (room.Busy || room.Error != null)
                return false;

            if (!TryGetEncounter(room.RoomId, out string damageScript,
                    out string healthKey, out string defeatKey))
                return AdvanceNetBypass();

            GameState state = room.State;
            if (ScriptValue.Int(state.Get(defeatKey)) != 0 && !bypassActive)
                return false;

            // Never invent a health value or defeat flag. The entry script must
            // initialize these before the first damage callback is dispatched.
            if (state.Get("rf") != healthKey ||
                !int.TryParse(state.Get(healthKey), out int health) || health <= 0)
            {
                throw new InvalidOperationException(
                    "SH2 bypass: encounter has no living initialized enemy: " + room.RoomId);
            }

            if (!bypassActive)
            {
                if (ScriptValue.Int(state.Get("sys_maxAttackZones")) != 3)
                    throw new InvalidOperationException("SH2 bypass: unexpected attack zone count.");

                bypassActive = true;
                state.BattleMode = true;
                state.Set("sys_enemy_zone", 1);
                state.Set("sys_battleState", 2);
                state.Dirty = true;
                nextHitAt = room.Scheduler.Now + InitialDelayMilliseconds;
                trace?.Invoke("SH2 BYPASS BEGIN " + room.RoomId + " hp=" + health);
                return true;
            }

            if (room.Scheduler.Now < nextHitAt)
                return true;

            // Zone 1 has its own owner, separate from the enemy body and attack
            // rectangle. Wait for the refresh above to evaluate its guard.
            RoomObjectState owner = room.Objects.SingleOrDefault(
                item => item.Definition.Script == damageScript);
            if (owner == null || !owner.Active || !owner.Eligible || !room.HasSlot(owner, 27))
                throw new InvalidOperationException("SH2 bypass: damage owner is not eligible: " + damageScript);

            if (ScriptValue.Int(state.Get("sys_enemy_zone")) != 1)
                throw new InvalidOperationException("SH2 bypass: expected pinned attack zone 1.");

            trace?.Invoke("SH2 BYPASS HIT " + damageScript + " hp=" + health);
            ScriptExecutionContext context = room.CombatSlot(owner, 27, 0);
            int remaining = ScriptValue.Int(state.Get(healthKey));
            if (remaining != health - 1)
                throw new InvalidOperationException("SH2 bypass: original hit did not decrement enemy health.");

            // The final hit owns its timer waits, defeat flag and room transition.
            // RoomRuntime.Tick resumes that same continuation before calling us.
            if (remaining == 0 && context.Status != ExecutionStatus.WaitingTimer &&
                context.Status != ExecutionStatus.WaitingUI && context.Status != ExecutionStatus.Transition)
                throw new InvalidOperationException("SH2 bypass: expected scripted victory continuation.");

            state.Dirty = true;
            nextHitAt = room.Scheduler.Now + HitDelayMilliseconds;
            return true;
        }

        private bool AdvanceNetBypass()
        {
            if (!netRequested)
                return false;

            netRequested = false;
            GameState state = room.State;
            if (room.RoomId != "c" || state.Get("lg") != "$r" ||
                state.Quantity("invGun") <= 0 ||
                ScriptValue.Int(state.Get("varMeatIsFellDown")) != 0)
                return false;

            RoomObjectState owner = room.Objects.SingleOrDefault(
                item => item.Definition.Script == "9n");
            // Slot 5 deliberately hides this rectangle; slot 6 is the guard.
            if (owner == null || !owner.Eligible || !room.HasSlot(owner, 27))
                return false;

            trace?.Invoke("SH2 BYPASS NET 9n:27");
            room.CombatSlot(owner, 27, 0);
            if (ScriptValue.Int(state.Get("varMeatIsFellDown")) == 0)
                throw new InvalidOperationException("SH2 bypass: original net callback did not complete.");

            state.Dirty = true;
            return true;
        }

        private static bool TryGetEncounter(string roomId, out string damageScript,
            out string healthKey, out string defeatKey)
        {
            damageScript = "ch";
            switch (roomId)
            {
                case "combatEnemy1":
                    healthKey = "rh";
                    defeatKey = "pf";
                    return true;
                case "combatEnemy2":
                    healthKey = "rk";
                    defeatKey = "ph";
                    return true;
                case "combatEnemy3":
                    healthKey = "rm";
                    defeatKey = "pd";
                    return true;
                case "combatBoss":
                    damageScript = "c8";
                    healthKey = "re";
                    defeatKey = "p9";
                    return true;
                default:
                    healthKey = null;
                    defeatKey = null;
                    return false;
            }
        }
    }
}
