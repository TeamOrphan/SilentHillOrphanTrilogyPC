using System;
using System.Linq;
using SilentHillPort;

namespace SilentHillPort.Core
{
    /// <summary>
    /// Connects the independent sequel controller to the existing room and UI API.
    /// No Orphan 1 combat logic is used.
    /// </summary>
    public sealed class Orphan2CombatRuntime : CombatController, IOrphan2CombatHost
    {
        private readonly RoomRuntime room;
        private readonly Action<string> trace;
        private readonly Orphan2CombatBypass bypass;
        private string boundRoom;
        private int aimX, aimY;
        private bool focused;
        private bool aimValid;

        public double GunRecoilPixels { get; set; } = 8;
        public double PipeRecoilPixels { get; set; } = 5;
        public double RecoilDuration { get; set; } = 0.15;
        private double recoilStart = double.NegativeInfinity;
        private double recoilEnd = double.NegativeInfinity;
        private double recoilMagnitude;
        private double damageStart = double.NegativeInfinity;
        private double damageEnd = double.NegativeInfinity;
        public string DamageGraphic { get; private set; }
        public int DamageColor { get; private set; }
        public string LastShotResult { get; private set; }
        private double shotResultEnd = double.NegativeInfinity;
        private bool hitDispatched;
        private bool criticalShot;
        private bool confirmedAim;
        private RoomObjectState lockedTarget;
        private long aimPausedAt = -1;
        // Brief recovery after cancelling prevents repeatedly freezing a live encounter for free.
        private long aimRetryAt;
        private const int AimCancelRecoveryMilliseconds = 250;
        public override bool AimPaused => aimPausedAt >= 0;
        public override long PresentationTime(long now) => AimPaused ? aimPausedAt : now;
        public override long ObjectPresentationTime(RoomObjectState item, long now) =>
            IsCombatLayer(item) ? PresentationTime(now) : now;

        private bool IsCombatLayer(RoomObjectState item)
        {
            string id = item?.Definition.Script;
            if (RegularEncounter)
                return id == "cd" || id == "ce" || id == "cf" || id == "cg" ||
                    id == "ch" || id == "ci" || id == "cj" || id == "ck";
            if (BossEncounter)
                return id == "c4" || id == "c5" || id == "c6" || id == "c7" ||
                    id == "c8" || id == "c9" || id == "ca" || id == "cb";
            return false;
        }

        private void BeginAimPause()
        {
            if (AimPaused) return;
            aimPausedAt = room.Scheduler.Now;
            Controller.SuspendZoneClock();
            EncounterMotion.Suspend();
        }

        private void ResumeAim()
        {
            if (!AimPaused) return;
            long elapsed = Math.Max(0, room.Scheduler.Now - aimPausedAt);
            Controller.ResumeAfterAim(elapsed / 1000.0);
            double seconds = elapsed / 1000.0;
            enemyFlashStart += seconds;
            enemyFlashEnd += seconds;
            foreach (var item in room.Objects)
            {
                if (IsCombatLayer(item)) ShiftAnimationStarts(item, elapsed);
            }
            EncounterMotion.Suspend();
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
            criticalShot = confirmedAim = false;
            lockedTarget = null;
        }
        private double enemyFlashStart = double.NegativeInfinity, enemyFlashEnd = double.NegativeInfinity;
        public bool EnhancedEnabled { get; set; }
        public CriticalHitTiming Timing { get; } = new CriticalHitTiming();
        public float CriticalMultiplier { get; set; } = 2f;
        public float EnemyFlashDuration { get; set; } = .22f;
        public double EnemyFlashStrength => EnhancedEnabled && !DebugBypass ? Remaining(enemyFlashStart, enemyFlashEnd, PresentationTime(room.Scheduler.Now) / 1000.0) : 0;

        public bool IsEnemyBody(RoomObjectState item)
        {
            string id = item?.Definition.Script;
            return (RegularEncounter && id == "cd") || (BossEncounter && (id == "c4" || id == "c5"));
        }

        public bool ShowEnemyHealth => !DebugBypass && Controller.HasEnemyHealth;
        public int EnemyHealth => Controller.EnemyHealth;
        public int EnemyMaxHealth => Controller.EnemyMaxHealth;
        public bool ShowShotResult => Now < shotResultEnd;
        public double RecoilOffsetY => !Equipped || DebugBypass ? 0 :
            -recoilMagnitude * Remaining(recoilStart, recoilEnd, Now);
        public double DamageStrength => DebugBypass ? 0 : Remaining(damageStart, damageEnd, Now);

        private static double Remaining(double start, double end, double now)
        {
            if (now >= end || now < start || end <= start)
                return 0;
            return Math.Max(0, Math.Min(1, (end - now) / (end - start)));
        }

        private void ResetFeedback()
        {
            recoilStart = recoilEnd = damageStart = damageEnd = shotResultEnd = double.NegativeInfinity;
            recoilMagnitude = 0;
            DamageGraphic = null;
            DamageColor = 0;
            LastShotResult = null;
            LastAttackDebug = null;
            hitDispatched = false;
            criticalShot = confirmedAim = false;
            lockedTarget = null;
            aimPausedAt = -1;
            aimRetryAt = 0;
            Timing.Reset();
            enemyFlashStart = enemyFlashEnd = double.NegativeInfinity;
        }

        // The original slot 29 emits opcode 45 at impact, after its wait.
        // Capture its presentation operands without writing any script state.
        internal void CaptureDamageEffect(ScriptExecutionContext context, object[] operands)
        {
            if (DebugBypass || context == null || context.Slot != 29 ||
                !(context.Owner is RoomObjectState owner) || !room.Objects.Contains(owner) ||
                (owner.Definition.Script != "ck" && owner.Definition.Script != "cb"))
                return;

            DamageGraphic = operands.Length > 0 ? ScriptValue.Str(operands[0]) : null;
            DamageColor = operands.Length > 1 ? ScriptValue.Int(operands[1]) : 0xff0000;
            // PC approximation: fade over the supplied timing span (bounded).
            double first = operands.Length > 2 ? Math.Max(0, ScriptValue.Int(operands[2])) : 100;
            double second = operands.Length > 3 ? Math.Max(0, ScriptValue.Int(operands[3])) : 150;
            int repeat = operands.Length > 4 ? Math.Max(1, ScriptValue.Int(operands[4])) : 1;
            damageStart = Now;
            damageEnd = Now + Math.Max(0.15, Math.Min(1.2, (first + second) * repeat / 1000.0));
            room.Sound("combat.player.hurt", "player.hurt");
            trace?.Invoke("SH2 DAMAGE EFFECT " + DamageGraphic + " color=" + DamageColor);
        }

        public Orphan2EnemyMotion Motion { get; } = new Orphan2EnemyMotion();
        // Optional PC approximation; native boss patrol limits are not verified.
        public bool BossPatrolEnabled { get; set; }
        public double BossPatrolSpeed { get; set; } = 30;
        private readonly Orphan2EnemyMotion bossMotion = new Orphan2EnemyMotion();
        private bool BossEncounter => room.RoomId == "combatBoss";
        private Orphan2EnemyMotion EncounterMotion => BossEncounter ? bossMotion : Motion;
        // Supplied by the Unity renderer using the original sprite anchors,
        // dimensions and animation offsets in unshifted room coordinates.
        public Func<RoomObjectState, (int Left, int Right)?> MotionBodyBounds { get; set; }
        public double MotionViewportWidth { get; set; }

        private bool RegularEncounter => room.RoomId == "combatEnemy1" ||
            room.RoomId == "combatEnemy2" || room.RoomId == "combatEnemy3";

        public int MovementOffsetX(RoomObjectState item)
        {
            if (DebugBypass || (!RegularEncounter && !BossEncounter) ||
                boundRoom != room.RoomId || item == null)
                return 0;

            if (BossEncounter)
            {
                switch (item.Definition.Script)
                {
                    case "c4": case "c5": case "c6": case "c7":
                    case "c8": case "c9": case "ca": case "cb":
                        return bossMotion.OffsetX;
                    default:
                        return 0;
                }
            }

            // Match by script ID so the scheduler's temporary visual copies
            // receive exactly the same translation during attack/death waits.
            switch (item.Definition.Script)
            {
                case "cd": case "ce": case "cf": case "cg":
                case "ch": case "ci": case "cj": case "ck":
                    return Motion.OffsetX;
                default:
                    return 0;
            }
        }

        private void ResetMotion()
        {
            Motion.Reset();
            bossMotion.Reset();
            ResetFeedback();
            aimValid = false;
        }

        private void AdvanceMotion()
        {
            var motion = EncounterMotion;
            if ((!RegularEncounter && !(BossEncounter && BossPatrolEnabled)) ||
                !Controller.CanAdvanceMovement)
            {
                motion.Suspend();
                return;
            }

            if (BossEncounter)
            {
                bossMotion.Speed = BossPatrolSpeed;
                bossMotion.WallMargin = Motion.WallMargin;
            }
            if (!motion.Configured)
            {
                // The boss has two principal body layers. Use their union
                // to keep both layers inside the room when patrol is enabled.
                string[] bodies = BossEncounter ? new[] { "c4", "c5" } : new[] { "cd" };
                int left = int.MaxValue, right = int.MinValue;
                foreach (string id in bodies)
                {
                    var body = room.Objects.SingleOrDefault(item => item.Definition.Script == id);
                    var bounds = body == null ? null : MotionBodyBounds?.Invoke(body);
                    if (!bounds.HasValue) return;
                    left = Math.Min(left, bounds.Value.Left);
                    right = Math.Max(right, bounds.Value.Right);
                }
                if (!motion.Configure(left, right, MotionViewportWidth)) return;
                trace?.Invoke("SH2 MOTION bounds " + left + ".." + right +
                    " roomWidth " + MotionViewportWidth);
            }

            if (motion.Advance(Now))
                focused = aimValid && Controller.IsAimOnTarget(aimX, aimY);
        }


        public Orphan2CombatController Controller { get; }
        public bool DebugBypass { get; private set; }
        public bool TitleRequested => Controller.TitleRequested;
        public bool UsesPipe => room.State.Get("lg") != "$r" && room.State.Quantity("i") > 0;

        // Equivalent to the original target scripts' focus-enter/leave art
        // choices (54/55). Derive it from the same authoritative hit test
        // rather than dispatching extra VM actions on every mouse movement.
        public string WeaponCursorGraphic => UsesPipe
            ? (Focused ? "ct" : "cs")
            : (Focused ? "cu" : "haircross");
        private double Now => room.Scheduler.Now / 1000.0;

        public Orphan2CombatRuntime(RoomRuntime room, Action<string> trace)
        {
            this.room = room;
            this.trace = trace;
            Controller = new Orphan2CombatController(this);
            Controller.InitializeEnemyHealth = (key, maximum) =>
                EnhancedEnemyHealth.Initialize(room.State, key, maximum, EnhancedEnabled && !DebugBypass);
            bypass = new Orphan2CombatBypass(room, trace);
        }

        public override bool Active => DebugBypass ? bypass.Active : Controller.BlocksNormalInteraction;
        public override bool Equipped => !DebugBypass && Controller.Armed;
        public override bool CanEquip => !DebugBypass && (Controller.Armed || Controller.CanEquip);
        public override bool Focused => focused && !room.Busy;
        public override int AimX => aimX;
        public override int AimY => aimY;
        public override bool Reloading => !DebugBypass && Controller.Reloading;
        public override float ReloadProgress => (float)Controller.ReloadProgress(Now);
        public override bool CanReload => !DebugBypass && Controller.CanRequestReload;
        public bool ReloadPending => !DebugBypass && Controller.ReloadPending;

        public override void Reset()
        {
            boundRoom = null;
            ResetMotion();
            focused = false;
            Controller.ResetForRoom(null);
            bypass.Reset();
        }

        private void EnsureRoom()
        {
            if (boundRoom == room.RoomId)
                return;

            boundRoom = room.RoomId;
            ResetMotion();
            Controller.ResetForRoom(boundRoom);
            focused = false;
        }

        internal void NativeOpcode(int opcode)
        {
            EnsureRoom();
            switch (opcode)
            {
                case 30:
                    if (!DebugBypass)
                        Controller.EnterNativeWeaponMode();
                    break;
                case 39:
                    Controller.ExitNativeWeaponMode();
                    break;
                case 38:
                    Controller.RequestTitle();
                    break;
            }
        }

        internal bool Advance()
        {
            EnsureRoom();
            if (TitleRequested)
                return true;
            if (DebugBypass)
                return bypass.AdvanceBypass();

            if (Timing.Active && EnhancedEnabled)
            {
                Controller.SuspendZoneClock();
                EncounterMotion.Suspend();
                return true;
            }
            ResumeAim();
            // A queued shot must resolve against the position the player saw.
            // Translate only after the existing controller resolves that input.
            if (!Controller.CanAdvanceMovement)
                EncounterMotion.Suspend();
            bool wasReloading = Controller.Reloading;
            Controller.Step(Now, confirmedAim);
            if (!Controller.HasQueuedFire)
            {
                criticalShot = confirmedAim = false;
                lockedTarget = null;
            }
            if (!wasReloading && Controller.Reloading)
                ReloadStarted();
            AdvanceMotion();
            return Active || room.Busy || TitleRequested;
        }

        public bool CanToggleDebugBypass => !room.Busy && room.Error == null &&
            !TitleRequested && room.RoomId != null &&
            (!DebugBypass || !room.RoomId.StartsWith("combat", StringComparison.Ordinal));

        internal bool ToggleDebugBypass()
        {
            if (!CanToggleDebugBypass)
                return false;

            DebugBypass = !DebugBypass;
            Reset();
            trace?.Invoke("SH2 DEBUG BYPASS " + DebugBypass);
            return true;
        }

        internal void RequestWeaponTargetBypass()
        {
            if (DebugBypass)
                bypass.RequestWeaponTargetBypass();
        }

        public override void ToggleWeapon()
        {
            if (DebugBypass || room.Busy)
                return;
            EnsureRoom();
            if (Controller.ToggleWeapon())
            {
                CancelAim();
                room.Sound(Equipped ? "combat.equip" : "combat.holster");
            }
        }

        public override void Input(int x, int y, bool valid, bool fire)
        {
            // Preserve both coordinates and the critical result until the controller
            // consumes the queued shot, even if several input frames intervene.
            if (Controller.HasQueuedFire && EnhancedEnabled && confirmedAim) return;
            bool wasAiming = Timing.Active;
            aimX = wasAiming ? Timing.X : x;
            aimY = wasAiming ? Timing.Y : y;
            aimValid = valid;
            if (room.ForegroundBusy)
            {
                Controller.SuspendZoneClock();
                EncounterMotion.Suspend();
            }
            var currentTarget = valid && !DebugBypass && !wasAiming
                ? Controller.AimTarget(aimX, aimY) as RoomObjectState : null;
            focused = valid && !DebugBypass && (wasAiming ? lockedTarget != null : currentTarget != null);
            bool critical = false;
            if (EnhancedEnabled && Controller.HasEnemyHealth && !DebugBypass)
            {
                bool available = valid && room.Scheduler.Now >= aimRetryAt && Controller.CanQueueFire(Now);
                fire = Timing.Filter(room.Scheduler.Now, available, focused, fire, aimX, aimY,
                    key => room.Sound(key), out critical);
                if (Timing.Active)
                {
                    if (!wasAiming) lockedTarget = currentTarget;
                    BeginAimPause();
                    return;
                }
                if (!fire && wasAiming) CancelAim();
            }
            else CancelAim();
            if (valid && fire && !DebugBypass)
            {
                if (Controller.QueueFire(aimX, aimY, Now))
                {
                    criticalShot = critical;
                    confirmedAim = wasAiming;
                }
                else CancelAim();
            }
            if (AimPaused && !Controller.HasQueuedFire) CancelAim();
        }

        public override void RequestReload()
        {
            if (DebugBypass || room.Error != null)
                return;

            bool accepted = Controller.RequestReload(Now);
            trace?.Invoke("SH2 RELOAD REQUEST " + (accepted ? "accepted" : "rejected") +
                " loaded=" + Controller.LoadedAmmo + "/" + Controller.Capacity +
                " reserve=" + Controller.ReserveAmmo + " pending=" + Controller.ReloadPending);
            if (accepted)
            {
                CancelAim();
                if (Controller.Reloading) ReloadStarted();
            }
        }

        private void ReloadStarted()
        {
            room.Sound("combat.reload.start");
            trace?.Invoke("SH2 RELOAD START");
        }

        bool IOrphan2CombatHost.ForegroundBusy => room.ForegroundBusy;
        bool IOrphan2CombatHost.TransitionPending => room.Scheduler.Host.TransitionRoom != null;
        bool IOrphan2CombatHost.InputAllowed => !room.Busy && room.Error == null;
        bool IOrphan2CombatHost.IsVincent => room.State.Get("lg") == "$r";
        bool IOrphan2CombatHost.BattleMode
        {
            get => room.State.BattleMode;
            set => room.State.BattleMode = value;
        }

        int IOrphan2CombatHost.ReadInt(string key) => ScriptValue.Int(room.State.Get(key));
        void IOrphan2CombatHost.WriteInt(string key, int value)
        {
            room.State.Set(key, value);
            if (key == "sys_enemy_anim")
            {
                trace?.Invoke("SH2 ANIM " + value);
            }
            if (key == "sys_enemy_zone")
            {
                focused = false;
                trace?.Invoke("SH2 ZONE " + value);
            }
        }
        int IOrphan2CombatHost.ItemCount(string itemId) => room.State.Quantity(itemId);

        int IOrphan2CombatHost.TransferReserveToLoaded(int requested)
        {
            int loaded = ScriptValue.Int(room.State.Get("sys_ammo"));
            int capacity = ScriptValue.Int(room.State.Get("le"));
            int count = Math.Min(requested, Math.Min(room.State.Quantity("invAmmo"),
                Math.Max(0, capacity - loaded)));
            if (count <= 0)
                return 0;

            room.State.Remove("invAmmo", count);
            room.State.Set("sys_ammo", loaded + count);
            room.Sound("combat.reload.complete", "combat.reload.end");
            trace?.Invoke("SH2 RELOAD " + count);
            return count;
        }

        object IOrphan2CombatHost.FindRoomObject(string scriptId) => room.Objects.SingleOrDefault(
            item => item.Definition.Script == scriptId);

        bool IOrphan2CombatHost.IsEligible(object owner) => owner is RoomObjectState item &&
            room.Objects.Contains(item) && item.Eligible;

        bool IOrphan2CombatHost.ContainsVisibleWeakPoint(object owner, float x, float y) =>
            owner is RoomObjectState item && room.Objects.Contains(item) && item.Active && item.Eligible &&
            x == aimX && y == aimY && (confirmedAim ? ReferenceEquals(lockedTarget, item) :
                TargetTest != null && TargetTest(item));

        bool IOrphan2CombatHost.TryStartCombatSlot(object owner, int slot, object seed)
        {
            if (room.Busy || room.Error != null || TitleRequested ||
                !(owner is RoomObjectState item) || !room.Objects.Contains(item) ||
                !item.Eligible || !room.HasSlot(item, slot))
                return false;

            if (slot == 27 && item.Definition.Script != "9n" && !item.Active)
                return false;

            if (item.Definition.Script != "9n")
            {
                string healthKey;
                string defeatKey;
                switch (room.RoomId)
                {
                    case "combatEnemy1": healthKey = "rh"; defeatKey = "pf"; break;
                    case "combatEnemy2": healthKey = "rk"; defeatKey = "ph"; break;
                    case "combatEnemy3": healthKey = "rm"; defeatKey = "pd"; break;
                    case "combatBoss": healthKey = "re"; defeatKey = "p9"; break;
                    default: return false;
                }
                if (room.State.Get("rf") != healthKey ||
                    (room.RoomId != "combatBoss" && room.State.Get("enemy_dead") != defeatKey) ||
                    ScriptValue.Int(room.State.Get(healthKey)) <= 0 ||
                    ScriptValue.Int(room.State.Get(defeatKey)) != 0)
                    throw new InvalidOperationException("SH2 combat: invalid original encounter pointers in " + room.RoomId);
            }

            trace?.Invoke("SH2 COMBAT " + item.Definition.Script + ":" + slot);
            if (slot == 29)
                room.Sound("monster.attack." + item.Definition.Script, "combat.monster.attack", "monster.attack");
            int before = slot == 27 && Controller.HasEnemyHealth ? Controller.EnemyHealth : -1;
            int maximum = before >= 0 ? Controller.EnemyMaxHealth : 0;
            string criticalHealthKey = before >= 0 ? Controller.EnemyHealthKey : null;
            bool criticalHit = criticalHealthKey != null && criticalShot && EnhancedEnabled;
            float multiplier = criticalHit ? CriticalMultiplier : 1f;

            var hitContext = room.CombatSlot(
                item,
                slot,
                seed,
                criticalHealthKey,
                multiplier
            );
            if (slot == 27)
            {
                LastAttackDebug = before >= 0
                    ? CombatAttackDebug.FromScript(hitContext, before, maximum, criticalHit, multiplier)
                    : CombatAttackDebug.TargetHit();
            }
            if (slot == 27) criticalShot = false;
            if (slot == 27)
            {
                hitDispatched = true;
                if (before >= 0)
                {
                    int after = Controller.EnemyHealth;
                    LastShotResult = after < before ? "HIT" : "NO DAMAGE";
                    trace?.Invoke("SH2 SHOT " + LastShotResult + " HP " + before + " -> " + after);
                    if (after < before)
                    {
                        if (EnhancedEnabled)
                        {
                            enemyFlashStart = Now;
                            enemyFlashEnd = Now + Math.Max(.01, EnemyFlashDuration);
                        }
                        room.Sound("monster.hurt." + item.Definition.Script, "combat.monster.hurt", "monster.hurt");
                        if (before > 0 && after == 0)
                            room.Sound("monster.death." + item.Definition.Script, "combat.monster.death", "monster.death");
                    }
                }
                else
                {
                    LastShotResult = "TARGET HIT";
                    trace?.Invoke("SH2 SHOT TARGET " + item.Definition.Script);
                }
            }
            return true;
        }

        void IOrphan2CombatHost.RequestObjectRefresh() => room.State.Dirty = true;

        void IOrphan2CombatHost.PlayWeaponFeedback(Orphan2Weapon weapon)
        {
            // This is called once for each accepted swing or shot, after the
            // original target dispatch. Never change the actual mouse aim.
            recoilStart = Now;
            recoilEnd = Now + Math.Max(0.01, RecoilDuration);
            recoilMagnitude = Math.Max(0, weapon == Orphan2Weapon.Handgun ? GunRecoilPixels : PipeRecoilPixels);
            if (!hitDispatched)
            {
                LastShotResult = "MISS";
                LastAttackDebug = CombatAttackDebug.Miss(Controller.HasEnemyHealth ? (int?)EnemyHealth : null,
                    Controller.HasEnemyHealth ? (int?)EnemyMaxHealth : null);
                trace?.Invoke("SH2 SHOT MISS");
            }
            hitDispatched = false;
            criticalShot = false;
            shotResultEnd = Now + 0.75;
            string sound = room.State.Get("soundShot");
            if (sound != "0")
                room.Effects?.Invoke(null, 57, new object[] { sound });
            else
                room.Sound(weapon == Orphan2Weapon.SteelPipe ? "combat.pipe.swing" : "combat.gunshot");
        }

        void IOrphan2CombatHost.SetWeaponPresentation(Orphan2Weapon weapon)
        {
            if (weapon == Orphan2Weapon.None)
                focused = false;
        }
    }
}
