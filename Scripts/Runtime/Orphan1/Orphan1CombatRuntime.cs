using System;

namespace SilentHillPort.Core
{
    // Original scripts own damage and progression in both classic and enhanced modes.
    public sealed class Orphan1CombatRuntime : CombatController
    {
        private readonly RoomRuntime room;
        private readonly Action<string> log;
        private readonly Random random = new Random();

        public const int ShotCooldownMilliseconds = 750;
        public const int EnemyAttackMilliseconds = 1750;
        public const int HitRecoveryMilliseconds = 350;
        public const int ReloadMilliseconds = 2000;

        private long carry, attackAt, focusAt, nextShotAt, reloadAt, recoverAt;
        private int recoilX, recoilY, x, y;
        private bool shot, inside, focused;
        private bool criticalShot;
        private bool confirmedAim;
        private long aimPausedAt = -1;
        // Brief recovery after cancelling prevents repeatedly freezing a live encounter for free.
        private long aimRetryAt;
        private const int AimCancelRecoveryMilliseconds = 250;
        public override bool AimPaused => aimPausedAt >= 0;
        public override long PresentationTime(long now) => AimPaused ? aimPausedAt : now;
        public override long ObjectPresentationTime(RoomObjectState item, long now) =>
            Enhanced.IsLayer(item) ? PresentationTime(now) : now;

        private void BeginAimPause()
        {
            if (AimPaused) return;
            aimPausedAt = room.Scheduler.Now;
            Enhanced.Suspend();
        }

        private void ResumeAim()
        {
            if (!AimPaused) return;
            long elapsed = Math.Max(0, room.Scheduler.Now - aimPausedAt);
            attackAt += elapsed;
            if (focusAt != 0) focusAt += elapsed;
            if (recoverAt != 0) recoverAt += elapsed;
            foreach (var item in room.Objects)
            {
                if (Enhanced.IsLayer(item)) ShiftAnimationStarts(item, elapsed);
            }
            Enhanced.ResumeAfterAim(elapsed);
            aimPausedAt = -1;
        }

        public override bool TryCancelAim()
        {
            if (!Timing.Active) return false;
            room.Sound("combat.aim.cancel");
            CancelAim();
            return true;
        }

        private void CancelAim()
        {
            if (AimPaused && !confirmedAim)
                aimRetryAt = room.Scheduler.Now + AimCancelRecoveryMilliseconds;
            Timing.Reset();
            ResumeAim();
            criticalShot = confirmedAim = shot = false;
        }
        private int debugEncounterHealth;
        public CriticalHitTiming Timing { get; } = new CriticalHitTiming();
        public float CriticalMultiplier { get; set; } = 2f;

        public Orphan1EnhancedCombat Enhanced { get; } = new Orphan1EnhancedCombat();
        public Func<RoomObjectState, (int Left, int Right)?> EnhancedBodyBounds { get; set; }
        public int EnemyHealth => Math.Max(0, ScriptValue.Int(room.State.Get(room.State.Get("ny"))));
        public override RoomObjectState Monster { get; protected set; }
        public override bool Active => Monster != null;
        public override bool PlayerDead { get; protected set; }
        public override bool Equipped { get; protected set; }
        // Classic mode keeps the existing gameplay recoil. Enhanced mode applies
        // visual recoil in the renderer and uses the physical aim for hit tests.
        public override int AimX => Enhanced.Alive ? x : x + recoilX;
        public override int AimY => Enhanced.Alive ? y : y + recoilY;
        public override bool Focused => focused;
        public override bool Reloading => reloadAt != 0;
        public override float ReloadProgress => Reloading ? Math.Max(0f, Math.Min(1f,
            1f - (reloadAt - room.Scheduler.Now) / (float)ReloadMilliseconds)) : 0f;
        public override bool CanReload => !PlayerDead && room.State.Quantity("invGun") > 0 &&
            !Reloading && ScriptValue.Int(room.State.Get("sys_ammo")) < 10 &&
            room.State.Quantity("invBulletClips") > 0;
        public override bool CanEquip => Active && !PlayerDead && room.State.Quantity("invGun") > 0;

        public Orphan1CombatRuntime(RoomRuntime room, Action<string> log)
        {
            this.room = room;
            this.log = log;
        }

        public override void RequestReload()
        {
            if (!CanReload || room.Busy) return;
            CancelAim();
            reloadAt = room.Scheduler.Now + ReloadMilliseconds;
            room.Sound("combat.reload.start");
            log?.Invoke("COMBAT RELOAD START");
        }

        public override void UpdateReload()
        {
            if (!Reloading) return;
            var state = room.State;
            if (state.Quantity("invGun") <= 0) { reloadAt = 0; return; }
            if (room.Scheduler.Now < reloadAt) return;
            reloadAt = 0;
            int ammo = Math.Max(0, ScriptValue.Int(state.Get("sys_ammo")));
            int n = Math.Min(Math.Max(0, 10 - ammo), state.Quantity("invBulletClips"));
            if (n > 0)
            {
                state.Remove("invBulletClips", n);
                state.Set("sys_ammo", ammo + n);
                room.Sound("combat.reload.complete", "combat.reload.end");
                log?.Invoke("COMBAT RELOAD COMPLETE " + n);
            }
            shot = criticalShot = confirmedAim = false;
        }

        public override void ToggleWeapon()
        {
            if (!CanEquip || room.Busy) return;
            Equipped = !Equipped;
            shot = inside = focused = false;
            CancelAim();
            recoilX = recoilY = 0;
            room.Sound(Equipped ? "combat.equip" : "combat.holster");
            log?.Invoke("COMBAT EQUIPPED " + Equipped);
        }

        public override void Reset()
        {
            ResetClassicFields();
            Enhanced.Reset();
        }

        public override void ResetForDeath()
        {
            CombatAttackDebug lastAttack = LastAttackDebug;
            if (!Enhanced.HasBody) Reset();
            else
            {
                ResetClassicFields();
                Enhanced.FreezeForDeath();
            }
            LastAttackDebug = lastAttack;
        }

        private void ResetClassicFields()
        {
            Monster = null;
            LastAttackDebug = null;
            debugEncounterHealth = 0;
            carry = attackAt = focusAt = nextShotAt = reloadAt = recoverAt = 0;
            recoilX = recoilY = 0;
            shot = inside = focused = PlayerDead = Equipped = false;
            criticalShot = confirmedAim = false;
            aimPausedAt = -1;
            aimRetryAt = 0;
            Timing.Reset();
        }

        internal void CaptureDamageEffect(ScriptExecutionContext context, object[] operands)
        {
            if (!Enhanced.Alive || context == null || context.Slot != 29 ||
                !ReferenceEquals(context.Owner, Monster)) return;
            Enhanced.DamageEffect(room.Scheduler.Now, operands);
            room.Sound("combat.player.hurt", "player.hurt");
            log?.Invoke("SH1 ENHANCED DAMAGE EFFECT " + Enhanced.DamageGraphic);
        }

        public override void Input(int px, int py, bool valid, bool fire)
        {
            // A confirmed shot is an atomic queued input. Idle render frames must
            // not clear its critical flag or replace its targeting coordinates.
            if (Enhanced.Alive && shot) return;
            x = Timing.Active ? Timing.X : px;
            y = Timing.Active ? Timing.Y : py;
            inside = valid && Equipped;
            if (Enhanced.Alive)
            {
                bool wasAiming = Timing.Active;
                bool available = inside && !room.Busy && !Reloading && !PlayerDead &&
                    room.Scheduler.Now >= nextShotAt && room.Scheduler.Now >= aimRetryAt &&
                    ScriptValue.Int(room.State.Get("sys_ammo")) > 0;
                bool onTarget = available && Monster != null &&
                    (wasAiming || (TargetTest?.Invoke(Monster) ?? false));
                fire = Timing.Filter(room.Scheduler.Now, available, onTarget, fire, x, y,
                    key => room.Sound(key), out bool critical);
                if (Timing.Active)
                {
                    BeginAimPause();
                    return;
                }
                if (fire)
                {
                    criticalShot = critical;
                    confirmedAim = wasAiming;
                }
                else if (wasAiming)
                {
                    CancelAim();
                }
            }
            else
            {
                Timing.Reset();
                ResumeAim();
                criticalShot = confirmedAim = false;
            }
            shot = inside && (shot || (fire && !Reloading && room.Scheduler.Now >= nextShotAt));
            if (!shot && AimPaused) CancelAim();
        }

        public override void Step(RoomObjectState monster, long ms)
        {
            var state = room.State;
            if (Monster != monster)
            {
                long pendingReload = reloadAt;
                Reset();
                reloadAt = pendingReload;
                Monster = monster;
                state.BattleMode = true;
                state.Set("sys_battleState", 2);
                attackAt = room.Scheduler.Now + EnemyAttackMilliseconds;
                string initialHealthKey = state.Get("ny");
                int nativeMaximum;
                switch (initialHealthKey)
                {
                    case "o3": case "oo": nativeMaximum = 2; break;
                    case "od": case "p9": nativeMaximum = 4; break;
                    case "ot": case "qj": nativeMaximum = 6; break;
                    default: nativeMaximum = EnemyHealth; break;
                }
                debugEncounterHealth = EnhancedEnemyHealth.Initialize(state, initialHealthKey, nativeMaximum, Enhanced.Enabled);
                Enhanced.Begin(monster, debugEncounterHealth, room.Scheduler.Now);
                log?.Invoke("COMBAT START " + room.RoomId);
                if (Enhanced.Alive) log?.Invoke("SH1 ENHANCED ZONE " + (Enhanced.Zone + 1));
            }
            if (ScriptValue.Int(state.Get("sys_health")) <= 0)
            {
                PlayerDead = true;
                CancelAim();
                return;
            }
            if (Timing.Active && Enhanced.Alive)
            {
                Enhanced.Suspend();
                return;
            }
            if (AimPaused && !shot) ResumeAim();
            carry += Math.Min(250, Math.Max(0, ms));
            if (carry < 50) return;
            int ticks = (int)(carry / 50);
            carry %= 50;
            ResumeAim();
            for (int i = 0; i < ticks; i++) { recoilX /= 2; recoilY /= 2; }
            if (!CanEquip) Equipped = false;
            if (Enhanced.Alive)
            {
                int previousZone = Enhanced.Zone;
                Enhanced.Advance(room.Scheduler.Now, Equipped, shot,
                    () => EnhancedBodyBounds?.Invoke(monster), 256);
                if (Enhanced.Zone != previousZone)
                    log?.Invoke("SH1 ENHANCED ZONE " + (Enhanced.Zone + 1));
            }

            bool aim = Equipped && inside && (confirmedAim || (TargetTest?.Invoke(monster) ??
                (Math.Abs(AimX - monster.Definition.X) < 8 && Math.Abs(AimY - monster.Definition.Y) < 8)));
            if (aim != focused)
            {
                focused = aim;
                focusAt = 0;
                log?.Invoke("COMBAT FOCUS " + aim + " aim=" + AimX + "," + AimY +
                    " object=" + monster.Definition.X + "," + monster.Definition.Y);
                int slot = aim ? 54 : 55;
                if (room.HasSlot(monster, slot))
                {
                    room.CombatSlot(monster, slot);
                    if (room.ForegroundBusy) return;
                }
            }
            if (focused && focusAt == 0 && room.HasSlot(monster, 33))
            {
                var c = room.CombatSlot(monster, 33, 0);
                if (room.ForegroundBusy) return;
                focusAt = room.Scheduler.Now + Math.Max(50, ScriptValue.Int(c.Result));
            }

            long now = room.Scheduler.Now;
            // Preserve classic scheduling and the original attack callback.
            if (!confirmedAim && now >= recoverAt && now >= attackAt && room.HasSlot(monster, 29))
            {
                attackAt = now + EnemyAttackMilliseconds;
                if (Enhanced.Alive) Enhanced.Attack(now);
                room.CombatSlot(monster, 29);
                room.Sound("monster.attack." + monster.Definition.Script, "combat.monster.attack", "monster.attack");
                if (!Enhanced.Alive) room.Sound("combat.player.hurt", "player.hurt");
                log?.Invoke("COMBAT ATTACK health=" + state.Get("sys_health"));
                if (ScriptValue.Int(state.Get("sys_health")) <= 0)
                {
                    PlayerDead = true;
                    CancelAim();
                    return;
                }
                if (room.ForegroundBusy || state.Dirty) { CancelAim(); return; }
            }
            if (!CanEquip) { reloadAt = 0; CancelAim(); return; }
            int ammo = ScriptValue.Int(state.Get("sys_ammo"));
            if (Equipped && ammo <= 0 && reloadAt == 0 && state.Quantity("invBulletClips") > 0)
            {
                reloadAt = now + ReloadMilliseconds;
                shot = criticalShot = confirmedAim = false;
                room.Sound("combat.reload.start");
                log?.Invoke("COMBAT RELOAD START");
            }
            if (Equipped && shot && ammo > 0 && !Reloading && now >= nextShotAt)
            {
                shot = false;
                bool critical = criticalShot;
                criticalShot = confirmedAim = false;
                nextShotAt = now + ShotCooldownMilliseconds;
                state.Set("sys_ammo", ammo - 1);
                room.CombatSound();
                if (Enhanced.Alive)
                {
                    Enhanced.Shot(now, focused);
                    if (!focused) log?.Invoke("SH1 ENHANCED SHOT MISS");
                }
                else
                {
                    recoilY += 15;
                    recoilX = random.Next(2) == 0 ? -3 : 3;
                }
                log?.Invoke("COMBAT SHOT hit=" + focused + " ammo=" + (ammo - 1));
                if (ammo == 1 && state.Quantity("invBulletClips") > 0)
                {
                    reloadAt = now + ReloadMilliseconds;
                    room.Sound("combat.reload.start");
                    log?.Invoke("COMBAT RELOAD START");
                }
                if (focused && room.HasSlot(monster, 27))
                {
                    int previousHP = EnemyHealth;
                    string healthKey = state.Get("ny");
                    bool criticalHit = critical && Enhanced.Alive;
                    float multiplier = criticalHit ? CriticalMultiplier : 1f;
                    var hitContext = room.CombatSlot(monster, 27, 0, healthKey, multiplier);
                    LastAttackDebug = CombatAttackDebug.FromScript(hitContext, previousHP,
                        debugEncounterHealth, criticalHit, multiplier);
                    if (Enhanced.Alive)
                    {
                        Enhanced.ConfirmDamage(now, previousHP, EnemyHealth);
                        log?.Invoke("SH1 ENHANCED SHOT " + Enhanced.LastShotResult +
                            " HP " + previousHP + " -> " + EnemyHealth);
                    }
                    room.Sound("monster.hurt." + monster.Definition.Script, "combat.monster.hurt", "monster.hurt");
                    recoverAt = now + HitRecoveryMilliseconds;
                    if (room.ForegroundBusy) return;
                    if (ScriptValue.Int(state.Get("deathAnim")) != 0)
                    {
                        room.CombatDeath(monster);
                        return;
                    }
                    state.Dirty = true;
                    return;
                }
                LastAttackDebug = CombatAttackDebug.Miss(EnemyHealth,
                    debugEncounterHealth > 0 ? (int?)debugEncounterHealth : null);
            }
            shot = criticalShot = confirmedAim = false;
        }
    }
}
