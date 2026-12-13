using System;

namespace SilentHillPort
{
    public enum Orphan2Weapon
    {
        None,
        SteelPipe,
        Handgun
    }

    // Implement this interface using the actual room runtime, VM state,
    // foreground scheduler, inventory and presentation services of 0.11.
    // No reference to the Orphan 1 CombatController is required.
    public interface IOrphan2CombatHost
    {
        bool ForegroundBusy { get; }
        bool TransitionPending { get; }
        bool InputAllowed { get; }
        bool IsVincent { get; }
        bool BattleMode { get; set; }

        int ReadInt(string key);
        void WriteInt(string key, int value);
        int ItemCount(string itemId);

        // Must atomically remove up to requested reserve rounds and add
        // that exact quantity to sys_ammo, respecting capacity le.
        int TransferReserveToLoaded(int requested);

        // Return current ROOM OBJECT instances, not global script assets.
        object FindRoomObject(string scriptId);
        bool IsEligible(object owner);
        bool ContainsVisibleWeakPoint(object owner, float x, float y);

        // Start the existing foreground scheduler with this owner/seed.
        // True means accepted, including synchronous completion or yield.
        // False means rejected without executing any bytecode.
        bool TryStartCombatSlot(object owner, int slot, object seed);

        void RequestObjectRefresh();
        void PlayWeaponFeedback(Orphan2Weapon weapon);
        void SetWeaponPresentation(Orphan2Weapon weapon);
    }

    public sealed class Orphan2CombatController
    {
        private sealed class Encounter
        {
            public readonly string Health;
            public readonly string Defeated;
            public readonly string[] Bodies;
            public readonly string[] DamageZones;
            public readonly string Attack;

            public Encounter(string health, string defeated, string[] bodies,
                string[] damageZones, string attack)
            {
                Health = health;
                Defeated = defeated;
                Bodies = bodies;
                DamageZones = damageZones;
                Attack = attack;
            }
        }

        private static readonly Encounter Enemy1 = new Encounter(
            "rh", "pf", new[] { "cd" }, new[] { "ch", "ci", "cj" }, "ck");
        private static readonly Encounter Enemy2 = new Encounter(
            "rk", "ph", new[] { "cd" }, new[] { "ch", "ci", "cj" }, "ck");
        private static readonly Encounter Enemy3 = new Encounter(
            "rm", "pd", new[] { "cd" }, new[] { "ch", "ci", "cj" }, "ck");
        private static readonly Encounter Boss = new Encounter(
            "re", "p9", new[] { "c4", "c5" }, new[] { "c8", "c9", "ca" }, "cb");

        private readonly IOrphan2CombatHost host;
        private string roomId;
        private Encounter encounter;
        private readonly Random zoneRandom;
        private object[] damageOwners = new object[0];
        private double zoneRemaining;
        private double lastZoneStep = double.NaN;
        private object attackOwner;
        private object netOwner;
        private bool bound;
        private bool armedIntent;
        private bool attackInProgress;
        private bool hitInProgress;
        private bool titleRequested;
        private bool fireQueued;
        private float fireX;
        private float fireY;
        private const int IdleAnimation = 0;
        private const int HitAnimation = 2;
        private const int DeathAnimation = 3;
        private const int AttackAnimation = 4;
        private double reactionEnd = double.NaN;
        private double nextAttack;
        private double nextFire;
        private double reloadEnd;
        private double reloadStart;
        private bool reloadRequested;

        public Orphan2CombatController(IOrphan2CombatHost host, Random zoneRandom = null)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            this.host = host;
            this.zoneRandom = zoneRandom ?? new Random();
        }

        // Seconds on the host's monotonic, unscaled scheduler clock.
        public double AttackInterval { get; set; } = 1.75;
        // The boss already has its own 1300 ms scripted attack wind-up.
        // Null inherits the regular interval for existing host/test callers.
        public double? BossAttackInterval { get; set; }
        private double CurrentAttackInterval => encounter == Boss
            ? BossAttackInterval ?? AttackInterval : AttackInterval;
        // Provisional native reaction duration; original script frame art is used.
        public double HitReactionDuration { get; set; } = 0.25;
        public bool ReactingToHit => !double.IsNaN(reactionEnd);
        // Original host counts 60 combat updates, nominally 50 ms each.
        // Use elapsed eligible simulation time instead of Unity render frames.
        public double ZoneInterval { get; set; } = 3.0;
        public double PipeCooldown { get; set; } = 0.65;
        public double GunCooldown { get; set; } = 0.35;
        public double ReloadDuration { get; set; } = 1.0;

        public Orphan2Weapon Weapon { get; private set; }
        public bool Armed => Weapon != Orphan2Weapon.None;
        public bool Reloading { get; private set; }
        public bool ReloadPending => reloadRequested;
        // Reloading is an inventory/weapon action, not an aiming mode.
        // A manual request may be queued while an attack owns the scheduler.
        private bool HasReloadSupplies => CanEquip &&
            OwnedWeapon() == Orphan2Weapon.Handgun && !host.TransitionPending &&
            LoadedAmmo < Capacity && ReserveAmmo > 0;
        public bool CanRequestReload => HasReloadSupplies && !Reloading && !reloadRequested;
        public bool TitleRequested => titleRequested;
        // Read-only debug view of the original encounter variables, including
        // zero HP during the scripted death continuation. No parallel HP state.
        public bool HasEnemyHealth => encounter != null && bound &&
            host.ReadInt(encounter.Defeated) == 0 &&
            (encounter != Boss || host.ReadInt("rc") != 0);
        public int EnemyHealth => HasEnemyHealth ? Math.Max(0, host.ReadInt(encounter.Health)) : 0;
        private int encounterMaximum = 4;
        public Func<string, int, int> InitializeEnemyHealth { get; set; }
        public int EnemyMaxHealth => HasEnemyHealth ? encounterMaximum : 0;

        public int LoadedAmmo => host.ReadInt("sys_ammo");
        public int ReserveAmmo => host.ItemCount("invAmmo");
        public int Capacity => Math.Max(0, host.ReadInt("le"));

        // Lock navigation across the entire scripted lethal continuation,
        // even after opcode 39 holsters the weapon.
        public bool EncounterLocked => encounter != null &&
            (!bound || hitInProgress || attackInProgress ||
             host.ReadInt(encounter.Defeated) == 0 || host.TransitionPending);

        public bool BlocksNormalInteraction => EncounterLocked || Armed;

        // Motion runs independently of equipped weapon, but never during
        // a foreground attack, a hit continuation, entry or defeat.
        public bool CanAdvanceMovement => IsLiveEncounter() && !titleRequested &&
            !host.ForegroundBusy && !host.TransitionPending && host.InputAllowed &&
            !hitInProgress && !attackInProgress && !ReactingToHit &&
            host.ReadInt("sys_health") > 0;

        // Equipment is an input mode, not an encounter or target property.
        // Ordinary exploration permits both weapons, including after the net falls.
        public bool CanEquip => bound && !titleRequested &&
            host.ReadInt("sys_health") > 0 && OwnedWeapon() != Orphan2Weapon.None &&
            (encounter != null ? IsLiveEncounter() : IsExplorationRoom(roomId));

        private static bool IsExplorationRoom(string id)
        {
            // Keep the existing HUD-less setup, narrative, map and puzzle panels
            // interactive in their own mode; the hanging net is in normal room c.
            return !string.IsNullOrEmpty(id) && id != "setup" && id != "control" &&
                !id.StartsWith("start", StringComparison.OrdinalIgnoreCase) &&
                !id.StartsWith("end", StringComparison.OrdinalIgnoreCase) &&
                id.IndexOf("map", StringComparison.OrdinalIgnoreCase) < 0 &&
                id.IndexOf("puzzle", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public double ReloadProgress(double now)
        {
            if (!Reloading)
            {
                return 0;
            }

            return Math.Max(0, Math.Min(1,
                (now - reloadStart) / (reloadEnd - reloadStart)));
        }

        // Call BEFORE starting slot 7 for the new room. Do not write
        // script battle/HP/defeat variables during room reset.
        public void ResetForRoom(string newRoomId)
        {
            roomId = newRoomId;
            encounter = GetEncounter(newRoomId);
            encounterMaximum = 4;
            damageOwners = new object[0];
            zoneRemaining = Delay(ZoneInterval);
            lastZoneStep = double.NaN;
            attackOwner = null;
            netOwner = null;
            bound = false;
            armedIntent = false;
            attackInProgress = false;
            hitInProgress = false;
            titleRequested = false;
            reactionEnd = double.NaN;
            nextAttack = 0;
            nextFire = 0;
            ClearWeapon();
            host.BattleMode = false;
        }

        // Opcode 30: synchronously enable mode for opcode 31. Do not
        // reenter the scheduler from inside a native opcode.
        public void EnterNativeWeaponMode()
        {
            host.BattleMode = true;
            armedIntent = true;
        }

        public int QueryNativeWeaponMode()
        {
            return host.BattleMode ? 1 : 0;
        }

        // Opcode 39: do not cancel a pending slot 27 or 29.
        public void ExitNativeWeaponMode()
        {
            host.BattleMode = false;
            armedIntent = false;
            lastZoneStep = double.NaN;
            ClearWeapon();
        }

        // Opcode 38: defer title presentation until the current VM
        // continuation has actually finished. Never touch checkpoints.
        public void RequestTitle()
        {
            titleRequested = true;
            ExitNativeWeaponMode();
        }

        public bool ConsumeTitleRequest()
        {
            if (!titleRequested || host.ForegroundBusy)
            {
                return false;
            }

            titleRequested = false;
            return true;
        }

        // Call after the scheduler and the room's stable object pass.
        // Retry incomplete bindings rather than starting a broken fight.
        public bool BindAfterEntry(double now)
        {
            if (bound)
            {
                return true;
            }

            if (host.ForegroundBusy || host.TransitionPending || titleRequested)
            {
                return false;
            }

            if (encounter != null && host.ReadInt(encounter.Defeated) == 0)
            {
                if (host.ReadInt("sys_maxAttackZones") <= 0 ||
                    host.ReadInt(encounter.Health) <= 0)
                {
                    return false;
                }

                int count = host.ReadInt("sys_maxAttackZones");
                if (count != encounter.DamageZones.Length)
                {
                    return false;
                }

                damageOwners = new object[count];
                for (int i = 0; i < count; i++)
                {
                    damageOwners[i] = host.FindRoomObject(encounter.DamageZones[i]);
                    if (damageOwners[i] == null)
                    {
                        return false;
                    }
                }

                attackOwner = host.FindRoomObject(encounter.Attack);
                bool foundBody = false;
                foreach (string body in encounter.Bodies)
                {
                    foundBody |= host.FindRoomObject(body) != null;
                }

                if (!foundBody || attackOwner == null)
                {
                    return false;
                }

                encounterMaximum = InitializeEnemyHealth?.Invoke(encounter.Health, 4) ?? 4;
                SelectZone(false);
                lastZoneStep = now;
                nextAttack = now + Delay(CurrentAttackInterval);
            }

            if (roomId == "c")
            {
                netOwner = host.FindRoomObject("9n");
                // The optional puzzle target must not gate weapon availability.
            }

            bound = true;
            ApplyNativeIntent();
            return true;
        }

        public bool ToggleWeapon()
        {
            if (!ReadyForInput())
            {
                return false;
            }

            if (Armed)
            {
                ExitNativeWeaponMode();
                host.WriteInt("sys_battleState", 0);
                host.RequestObjectRefresh();
                return true;
            }

            if (!CanEquip)
            {
                return false;
            }

            EnterNativeWeaponMode();
            ApplyNativeIntent();
            return Armed;
        }

        public bool CanQueueFire(double now) => ReadyForInput() && Armed && !Reloading && !reloadRequested && !fireQueued &&
            now >= nextFire && (Weapon != Orphan2Weapon.Handgun || LoadedAmmo > 0);

        public string EnemyHealthKey => HasEnemyHealth ? encounter.Health : null;
        public bool HasQueuedFire => fireQueued;

        public void ResumeAfterAim(double elapsed)
        {
            elapsed = Math.Max(0, elapsed);
            nextAttack += elapsed;
            if (!double.IsNaN(reactionEnd)) reactionEnd += elapsed;
            lastZoneStep = double.NaN;
        }

        public bool QueueFire(float roomX, float roomY, double now)
        {
            if (!CanQueueFire(now))
            {
                return false;
            }

            fireX = roomX;
            fireY = roomY;
            fireQueued = true;
            return true;
        }

        public bool RequestReload(double now)
        {
            if (!CanRequestReload)
                return false;

            // Preserve the request until the foreground action and its visual
            // refresh finish. Never interrupt or replay the original attack.
            reloadRequested = true;
            fireQueued = false;
            BeginReload(now);
            return true;
        }

        public bool BeginReload(double now)
        {
            if (!ReadyForInput() || !HasReloadSupplies || Reloading)
                return false;

            reloadRequested = false;
            fireQueued = false;
            reloadStart = now;
            reloadEnd = now + Delay(ReloadDuration);
            Reloading = true;
            return true;
        }

        // The room runtime can skip Step while a foreground callback waits.
        // Discard that wall-clock gap instead of rotating immediately on resume.
        public void SuspendZoneClock()
        {
            lastZoneStep = double.NaN;
        }

        public bool IsAimOnTarget(float x, float y)
        {
            return AimTarget(x, y) != null;
        }

        internal object AimTarget(float x, float y)
        {
            return Armed && bound && host.InputAllowed ? ResolveTarget(x, y) : null;
        }

        public void Step(double now, bool preferQueuedShot = false)
        {
            if (host.TransitionPending || titleRequested || host.ForegroundBusy)
            {
                lastZoneStep = double.NaN;
                fireQueued = false;
                return;
            }

            if (!BindAfterEntry(now))
            {
                fireQueued = false;
                return;
            }

            if (attackInProgress)
            {
                attackInProgress = false;
                lastZoneStep = now;
                nextAttack = now + Delay(CurrentAttackInterval);
                if (IsLiveEncounter() && host.ReadInt("sys_health") > 0)
                {
                    SetLiveAnimation(IdleAnimation);
                }
                host.RequestObjectRefresh();
                // Let the normal room pass restore idle visuals before input.
                return;
            }

            if (hitInProgress)
            {
                // The scheduler, not this controller, owns both lethal waits.
                hitInProgress = false;
                lastZoneStep = now;
                host.RequestObjectRefresh();
            }

            if (host.ReadInt("sys_health") <= 0 ||
                (encounter != null && !IsLiveEncounter()))
            {
                fireQueued = false;
                Reloading = false;
                reloadRequested = false;
                return;
            }

            ApplyNativeIntent();
            if (!host.InputAllowed)
            {
                lastZoneStep = double.NaN;
                fireQueued = false;
                return;
            }

            // Complete a due reload before choosing the next attack. A long
            // scripted wait may delay completion, but cannot discard it.
            if (Reloading && now >= reloadEnd)
            {
                Reloading = false;
                int requested = Math.Min(Math.Max(0, Capacity - LoadedAmmo), ReserveAmmo);
                if (OwnedWeapon() == Orphan2Weapon.Handgun && requested > 0)
                {
                    host.TransferReserveToLoaded(requested);
                    host.RequestObjectRefresh();
                }
                return;
            }

            if (reloadRequested && !HasReloadSupplies)
                reloadRequested = false;

            // Auto-reload an empty equipped handgun when reserve rounds exist.
            // Manual reloads also work with the handgun holstered.
            if (reloadRequested || (Armed && LoadedAmmo <= 0 && CanRequestReload))
                BeginReload(now);

            // A nonlethal reaction does not own the VM or change enemy HP.
            // Retire it on the first eligible tick after the configured hold.
            // Do not change the displayed target before resolving a queued shot.
            if (ReactingToHit && now >= reactionEnd && !fireQueued)
            {
                reactionEnd = double.NaN;
                SetLiveAnimation(IdleAnimation);
                return;
            }

            AdvanceZoneClock(now);

            // Attack wins if the player fires on the same frame it is due.
            // Timer is independent of holster state, but cannot overlap VM work.
            if (!(preferQueuedShot && fireQueued) && IsLiveEncounter() && (!ReactingToHit || now >= reactionEnd) && now >= nextAttack &&
                host.IsEligible(attackOwner))
            {
                fireQueued = false;
                attackInProgress = true;
                if (!host.TryStartCombatSlot(attackOwner, 29, null))
                {
                    attackInProgress = false;
                    nextAttack = now + Delay(CurrentAttackInterval);
                }
                else if (IsLiveEncounter())
                {
                    // The accepted callback owns the original 800/1300 ms wait.
                    // Set the presentation state after dispatch so a dirty room
                    // pass cannot reject the foreground start.
                    reactionEnd = double.NaN;
                    SetLiveAnimation(AttackAnimation);
                }

                return;
            }

            if (!fireQueued)
            {
                // Refresh the new marker before admitting a shot against it.
                // A queued shot always resolves against the already displayed zone.
                if (Armed && IsLiveEncounter() && zoneRemaining <= 1e-9)
                {
                    SelectZone(true);
                }
                return;
            }

            fireQueued = false;
            if (!ReadyForInput() || !Armed || Reloading || now < nextFire)
            {
                return;
            }

            Fire(now, fireX, fireY);
            if (ReactingToHit && now >= reactionEnd)
            {
                reactionEnd = double.NaN;
                SetLiveAnimation(IdleAnimation);
            }
        }

        private void Fire(double now, float x, float y)
        {
            bool finite = Weapon == Orphan2Weapon.Handgun;
            int loaded = LoadedAmmo;
            if (finite && loaded <= 0)
            {
                return;
            }

            object target = ResolveTarget(x, y);
            int healthBefore = IsLiveEncounter() ? host.ReadInt(encounter.Health) : 0;
            if (finite)
            {
                host.WriteInt("sys_ammo", loaded - 1);
            }

            if (target != null)
            {
                hitInProgress = true;
                if (!host.TryStartCombatSlot(target, 27, 0))
                {
                    hitInProgress = false;
                    if (finite)
                    {
                        host.WriteInt("sys_ammo", loaded);
                    }

                    return;
                }
            }

            if (target != null && healthBefore > 0 && encounter != null)
            {
                int healthAfter = host.ReadInt(encounter.Health);
                if (healthAfter <= 0 || host.ReadInt("sys_enemy_anim") == DeathAnimation)
                {
                    // Slot 27 owns the lethal state, both waits and transition.
                    reactionEnd = double.NaN;
                }
                else if (healthAfter < healthBefore && IsLiveEncounter())
                {
                    reactionEnd = now + Delay(HitReactionDuration);
                    SetLiveAnimation(HitAnimation);
                }
            }

            // Native callbacks can disarm synchronously. Capture weapon type
            // before they run rather than using the possibly cleared field.
            nextFire = now + Delay(finite ? GunCooldown : PipeCooldown);
            host.PlayWeaponFeedback(finite ? Orphan2Weapon.Handgun : Orphan2Weapon.SteelPipe);
            host.RequestObjectRefresh();
        }

        private void SetLiveAnimation(int animation)
        {
            // Never replace a death pose or touch an exploration room's state.
            if (!IsLiveEncounter() || host.ReadInt("sys_enemy_anim") == DeathAnimation)
                return;

            if (host.ReadInt("sys_enemy_anim") != animation)
            {
                host.WriteInt("sys_enemy_anim", animation);
                host.RequestObjectRefresh();
            }
        }

        private object ResolveTarget(float x, float y)
        {
            if (IsLiveEncounter())
            {
                int zone = host.ReadInt("sys_enemy_zone");
                if (zone > 0 && zone <= damageOwners.Length)
                {
                    object owner = damageOwners[zone - 1];
                    if (owner != null && host.IsEligible(owner) &&
                        host.ContainsVisibleWeakPoint(owner, x, y))
                    {
                        return owner;
                    }
                }
            }

            if (Weapon == Orphan2Weapon.Handgun && host.IsVincent &&
                roomId == "c" && netOwner != null &&
                host.ReadInt("varMeatIsFellDown") == 0 && host.IsEligible(netOwner) &&
                x >= 124 && x < 141 && y >= 81 && y < 99)
            {
                return netOwner;
            }

            return null;
        }

        private void AdvanceZoneClock(double now)
        {
            if (!Armed || !IsLiveEncounter())
            {
                lastZoneStep = double.NaN;
                return;
            }

            if (!double.IsNaN(lastZoneStep))
            {
                zoneRemaining -= Math.Max(0, now - lastZoneStep);
            }

            lastZoneStep = now;
        }

        private void SelectZone(bool excludeCurrent)
        {
            int count = damageOwners.Length;
            if (count == 0)
            {
                return;
            }

            int current = host.ReadInt("sys_enemy_zone");
            int next;
            if (excludeCurrent && current >= 1 && current <= count && count > 1)
            {
                // Uniformly choose from the remaining zones, never repeat.
                next = zoneRandom.Next(1, count);
                if (next >= current)
                {
                    next++;
                }
            }
            else
            {
                next = zoneRandom.Next(1, count + 1);
            }

            host.WriteInt("sys_enemy_zone", next);
            zoneRemaining = Delay(ZoneInterval);
            host.RequestObjectRefresh();
        }

        private bool IsLiveEncounter()
        {
            return encounter != null && bound && damageOwners.Length == encounter.DamageZones.Length &&
                attackOwner != null && host.ReadInt(encounter.Defeated) == 0 &&
                host.ReadInt(encounter.Health) > 0 &&
                host.ReadInt("sys_maxAttackZones") > 0 &&
                (encounter != Boss || host.ReadInt("rc") != 0);
        }

        private bool ReadyForInput()
        {
            return bound && !titleRequested && !host.ForegroundBusy &&
                !host.TransitionPending && host.InputAllowed &&
                !hitInProgress && !attackInProgress && host.ReadInt("sys_health") > 0 &&
                (encounter == null || IsLiveEncounter());
        }

        private Orphan2Weapon OwnedWeapon()
        {
            if (host.IsVincent)
            {
                return host.ItemCount("invGun") > 0 ? Orphan2Weapon.Handgun : Orphan2Weapon.None;
            }

            return host.ItemCount("i") > 0 ? Orphan2Weapon.SteelPipe : Orphan2Weapon.None;
        }

        private void ApplyNativeIntent()
        {
            if (!armedIntent || Armed || !CanEquip)
            {
                return;
            }

            Weapon = OwnedWeapon();
            host.BattleMode = true;
            host.WriteInt("sys_ammoUnlimited", Weapon == Orphan2Weapon.SteelPipe ? 1 : 0);
            host.WriteInt("sys_battleState", 2);
            host.SetWeaponPresentation(Weapon);
            host.RequestObjectRefresh();
        }

        private void ClearWeapon()
        {
            Weapon = Orphan2Weapon.None;
            fireQueued = false;
            reloadRequested = false;
            Reloading = false;
            host.SetWeaponPresentation(Weapon);
        }

        private static double Delay(double seconds)
        {
            return double.IsNaN(seconds) || double.IsInfinity(seconds)
                ? 0.01 : Math.Max(0.01, seconds);
        }

        private static Encounter GetEncounter(string id)
        {
            switch (id)
            {
                case "combatEnemy1": return Enemy1;
                case "combatEnemy2": return Enemy2;
                case "combatEnemy3": return Enemy3;
                case "combatBoss": return Boss;
                default: return null;
            }
        }
    }
}
