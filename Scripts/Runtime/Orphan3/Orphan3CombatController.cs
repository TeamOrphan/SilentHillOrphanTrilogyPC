using System;
using System.Linq;
using SilentHillPort.Core;

namespace SilentHillPort.Orphan3
{
    /// <summary>Independent SH3 combat simulation. All clocks use milliseconds; no Unity or legacy VM dependencies.</summary>
    public sealed class Orphan3CombatController
    {
        public enum Phase { Inactive, Entry, Idle, Windup, Attack, Recovery, Reaction, Defeat, Dead }

        private readonly Orphan3GameState state;
        private readonly Func<int, int, int> clipDuration;
        private readonly Action<string> trace;
        private readonly Func<int, bool, bool> completeVictory;
        private readonly Random random;
        private float remaining, attackClock, movementClock, reloadClock, impactClock, flashClock;
        private float aimClock, aimDuration, initialSeparation;
        private int reloadPool, aimWeapon, direction, entryScenario, entryWorld;
        private bool strongAttack, testVictory, guardAtAim;
        public int EventId { get; private set; } = -1;
        public int Category { get; private set; }
        public int EnemyHealth { get; private set; }
        public CombatAttackDebug LastAttackDebug { get; private set; }
        public int Position { get; private set; }
        public int Slot { get; private set; }
        public float ClipTime { get; private set; }
        public float HorizontalOffset { get; private set; }
        public int AimPoint { get; private set; } = -1;
        public int ImpactPoint { get; private set; } = -1;
        public float EncounterClock { get; private set; }
        public int EnhancedMarkerPoint => Aiming ? AimPoint : (int)(EncounterClock / 1500f) % 3;
        public float ImpactX { get; private set; }
        public float ImpactY { get; private set; }
        private float aimX, aimY;
        public Phase CurrentPhase { get; private set; }
        public bool Active => CurrentPhase != Phase.Inactive;
        public bool Dead => CurrentPhase == Phase.Dead;
        public bool Aiming => AimPoint >= 0;
        public float VisualAimProgress => Aiming && aimDuration > 0 ? aimClock / aimDuration : 0f;
        public bool Aligned => Aiming && aimClock >= aimDuration / 2 && aimClock <= aimDuration * .75f;
        public float Separation => Aiming ? Math.Max(0, initialSeparation * (aimDuration / 2 - aimClock) / aimDuration) : 0;
        public bool Reloading => reloadPool != 0;
        public float ReloadProgress => Reloading ? 1 - Math.Max(0, reloadClock) / ReloadDuration(reloadPool) : 0;
        public float ImpactTime => impactClock > 0 ? 787 - impactClock : -1;
        public float FlashTime => flashClock > 0 ? 400 - flashClock : -1;
        public string Feedback { get; private set; } = "";
        public Action<int> SoundCue;
        public Action<string[]> AudioHook;
        private void Sound(params string[] keys) => AudioHook?.Invoke(keys);

        private static readonly int[][] Factors = {
            new[] { 0, 0, 0 }, new[] { 30, 30, 20 }, new[] { 30, 15, 20 },
            new[] { 30, 20, 15 }, new[] { 30, 20, 15 }
        };
        private static readonly int[][] Reductions = {
            new[] { 0, 0, 0 }, new[] { 20, 10, 0 }, new[] { 50, 40, 30 },
            new[] { 80, 60, 50 }, new[] { 100, 70, 60 }
        };
        public static int WeaponPool(int item) => item == 111 ? 1 : item == 120 ? 2 : 0;
        public static int Capacity(int pool) => pool == 1 ? 15 : pool == 2 ? 5 : 0;
        public static int ReloadDuration(int pool) => pool == 1 ? 2500 : 5000;
        public static int PointDuration(int category, int point) => category <= 2 && point != 0 ? 1500 : 1000;
        public static int Damage(int category, int pool, int point, bool aligned, bool guard)
        {
            if (category < 1 || category > 4 || pool < 0 || pool > 2 || point < 0 || point > 2) return 0;
            int value = pool == 0 ? 10 : pool == 1 ? 20 : 35;
            if (category == 3 && guard) value /= 2;
            if (aligned) value = value * Factors[category][point] / 10;
            return value * (100 - Reductions[category][pool]) / 100;
        }

        public Orphan3CombatController(Orphan3GameState state, Func<int, int, int> duration,
            Func<int, bool, bool> victory, Action<string> logger, int? seed = null)
        {
            this.state = state;
            clipDuration = duration;
            completeVictory = victory;
            trace = logger;
            random = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public void Reset()
        {
            CurrentPhase = Phase.Inactive;
            EncounterClock = 0;
            EventId = -1;
            AimPoint = ImpactPoint = -1;
            reloadPool = 0;
            reloadClock = impactClock = flashClock = 0;
            Feedback = "";
            LastAttackDebug = null;
        }

        public bool Begin(int eventId, int category)
        {
            if (Active || eventId < 0 || eventId >= state.CompletedEvents.Length || category < 1 || category > 4 ||
                state.BattlePending != eventId || state.Event != eventId || state.CompletedEvents[eventId]) return false;
            EventId = eventId;
            EncounterClock = 0;
            Category = category;
            entryScenario = state.Scenario;
            entryWorld = state.World;
            EnemyHealth = 100;
            LastAttackDebug = null;
            Position = category == 4 ? 2 : 0;
            HorizontalOffset = 0;
            direction = 1;
            movementClock = category == 2 ? 4000 : 3000;
            attackClock = Cadence;
            strongAttack = testVictory = false;
            AimPoint = ImpactPoint = -1;
            reloadPool = 0;
            flashClock = impactClock = 0;
            if (!state.HasItem(state.EquippedItem)) AutoEquip(false);
            SetPhase(Phase.Entry, IdleSlot, 500);
            Feedback = "Encounter";
            Sound("combat.enter." + EventId, "combat.enter");
            Log("BEGIN");
            return true;
        }

        private int Cadence => Category == 2 ? 1500 : Category == 4 ? 3000 : 2000;
        private int IdleSlot => Category == 2 ? Position : Category == 4 ? new[] { 4, 0, 8, 12 }[Position] : 0;
        private int AttackSlot => Category == 1 ? 1 : Category == 2 ? 4 : Category == 3 ? (strongAttack ? 2 : 1) : new[] { 5, 1, 9, 13 }[Position];
        private int RecoverySlot => Category == 1 ? 2 : Category == 2 ? 8 : Category == 3 ? 1 : new[] { 4, 3, 11, 15 }[Position];
        private int DefeatSlot => Category == 1 ? 3 : Category == 2 ? 9 : Category == 3 ? 4 : new[] { 6, 2, 10, 14 }[Position];
        private int Duration(int slot) => Math.Max(100, clipDuration(Category, slot));
        private void SetPhase(Phase phase, int slot, float duration = 0)
        {
            Phase previous = CurrentPhase;
            CurrentPhase = phase;
            if (phase != previous)
            {
                if (phase == Phase.Windup) Sound("monster.windup." + EventId, "monster.windup");
                else if (phase == Phase.Recovery) Sound("monster.recover." + EventId, "monster.recover");
            }
            Slot = slot;
            ClipTime = 0;
            remaining = duration;
        }
        private void Log(string message) => trace?.Invoke($"{message} event={EventId} B={state.Scenario} C={state.World} cat={Category} phase={CurrentPhase} slot={Slot} pos={Position} point={AimPoint} enemy={EnemyHealth} hp={state.Health} weapon={state.EquippedItem} loaded={state.Loaded[1]}/{state.Loaded[2]} total={state.Counters[1]}/{state.Counters[2]}");
        private bool CanAct => Active && CurrentPhase != Phase.Entry && CurrentPhase != Phase.Defeat && !Dead;

        public bool CycleWeapon()
        {
            if (!CanAct || Aiming) return false;
            int[] weapons = {118, 111, 120};
            int start = Array.IndexOf(weapons, state.EquippedItem);
            for (int i = 1; i <= weapons.Length; i++)
            {
                int item = weapons[(Math.Max(start, 0) + i) % weapons.Length];
                if (!state.HasItem(item)) continue;
                if (item != state.EquippedItem)
                {
                    reloadPool = 0;
                    state.EquippedItem = item;
                    Feedback = "Weapon changed";
                    Sound("combat.weapon.change." + item, "combat.equip");
                    Log("EQUIP");
                    AutoReload();
                }
                return true;
            }
            return false;
        }

        private void AutoEquip(bool requireAmmo)
        {
            foreach (int item in new[] {120, 111, 118})
            {
                if (!state.HasItem(item)) continue;
                int pool = WeaponPool(item);
                if (requireAmmo && pool > 0 && state.Counters[pool] <= 0) continue;
                state.EquippedItem = item;
                reloadPool = 0;
                return;
            }
        }

        // Both exploration and combat draw from the native total (which includes
        // loaded rounds), so reloading never changes that total.
        public static int ReloadAmount(Orphan3GameState state, int pool)
        {
            int weapon = pool == 1 ? 111 : pool == 2 ? 120 : -1;
            if (!state.HasItem(weapon)) return 0;
            return Math.Max(0, Math.Min(Capacity(pool) - state.Loaded[pool],
                state.Counters[pool] - state.Loaded[pool]));
        }

        public static int TransferReload(Orphan3GameState state, int pool)
        {
            int amount = ReloadAmount(state, pool);
            if (amount > 0) state.Loaded[pool] += amount;
            return amount;
        }

        public bool CanRequestReload => CanAct && !Aiming && !Reloading &&
            ReloadAmount(state, WeaponPool(state.EquippedItem)) > 0;

        public bool RequestReload()
        {
            if (!CanRequestReload) return false;
            int pool = WeaponPool(state.EquippedItem);
            reloadPool = pool;
            reloadClock = ReloadDuration(pool);
            Feedback = "Reloading";
            Sound("combat.reload.start");
            Log("RELOAD START");
            return true;
        }

        private void AutoReload()
        {
            int pool = WeaponPool(state.EquippedItem);
            if (!CanAct || Aiming || Reloading || pool == 0 || state.Loaded[pool] > 0) return;
            if (state.Counters[pool] <= 0)
            {
                AutoEquip(true);
                if (WeaponPool(state.EquippedItem) != pool) { Log("AUTO EQUIP"); AutoReload(); }
                return;
            }
            RequestReload();
        }

        public bool Heal()
        {
            if (!CanAct || Aiming || state.Health >= state.HealthLimit) return false;
            int item = state.HasItem(6) ? 6 : state.HasItem(114) ? 114 : -1;
            if (item < 0) return false;
            state.RemoveItem(item);
            state.SetHealth(item == 6 ? 100 : state.Health + 50);
            Sound("combat.player.heal", "ui.firstaid");
            Log("HEAL " + item);
            return true;
        }

        /// <summary>First press spends one round. Second press resolves the retained point, not the new mouse position.</summary>
        public bool Fire(int point, float pointX, float pointY = 160)
        {
            if (!CanAct) return false;
            if (Aiming) { ResolveAim(Aligned); return true; }
            if (Reloading) { Sound("combat.fire.blocked"); return false; }
            if (!state.HasItem(state.EquippedItem)) { AutoEquip(true); if (!state.HasItem(state.EquippedItem)) return false; }
            int pool = WeaponPool(state.EquippedItem);
            if (pool > 0)
            {
                if (state.Loaded[pool] <= 0 || state.Counters[pool] <= 0) { Sound("combat.dryfire"); AutoReload(); return false; }
                state.Loaded[pool]--;
                state.Counters[pool]--;
            }
            SoundCue?.Invoke(pool == 0 ? 4 : pool);
            if (point < 0 || point > 2 || Category == 2 && pool == 2 && (Position == 1 || Position == 2))
            {
                Feedback = "Miss";
                LastAttackDebug = CombatAttackDebug.Miss(EnemyHealth, 100);
                Sound("combat.miss");
                Log("BODY/MISSED SHOT (zero damage)");
                AutoReload();
                return true;
            }
            AimPoint = point;
            aimX = pointX; aimY = pointY;
            aimWeapon = pool;
            guardAtAim = Category == 3 && Slot == 3;
            aimDuration = PointDuration(Category, point);
            aimClock = 0;
            initialSeparation = Math.Max(24, Math.Min(pointX, 360 - pointX));
            // Lock movement while aiming. PC implementation retains current pose,
            // rather than reproducing every native idle/reset branch mid-attack.
            Feedback = "Click when crosshairs meet";
            Sound("combat.aim.start");
            Log("AIM START");
            return true;
        }

        private void ResolveAim(bool aligned)
        {
            int point = AimPoint, pool = aimWeapon;
            Sound(aligned ? "combat.timing.critical" : aimClock > aimDuration * .75f ? "combat.timing.late" : "combat.timing.early");
            AimPoint = -1;
            // In native code early/timeout resolution rechecks the loaded gate.
            // Aligned follow-up may resolve the last round without a second spend.
            int damage = !aligned && pool > 0 && state.Loaded[pool] <= 0 ? 0 : Damage(Category, pool, point, aligned, guardAtAim);
            int previousHealth = EnemyHealth;
            EnemyHealth = Math.Max(0, EnemyHealth - damage);
            float multiplier = aligned ? Factors[Category][point] / 10f : 1f;
            LastAttackDebug = CombatAttackDebug.Resolved(previousHealth, EnemyHealth, 100, aligned, multiplier);
            ImpactPoint = point;
            ImpactX = aimX; ImpactY = aimY;
            impactClock = damage > 0 ? 787 : 0;
            Feedback = damage == 0 ? "No damage" : (aligned ? "Aligned: " : "Early: ") + damage;
            if (damage > 0) Sound("monster.hurt." + EventId, aligned ? "combat.hit.critical" : "combat.hit.weakpoint", "combat.monster.hurt", "monster.hurt");
            else Sound("combat.miss");
            Log($"HIT point={point} aligned={aligned} damage={damage}");
            if (EnemyHealth == 0) { BeginDefeat(false); return; }
            // Reaction never invokes the player-hit callback. Category-2 slot 4
            // is shared between reaction and attack in the original assets.
            if (aligned && damage > 0)
            {
                if (Category == 2) SetPhase(Phase.Reaction, new[] {4,5,6,4}[Position], 600);
                else SetPhase(Phase.Reaction, IdleSlot, 250);
                attackClock = Math.Max(attackClock, 300);
            }
            AutoReload();
        }

        public bool RequestTestVictory()
        {
            if (!Active || Dead || CurrentPhase == Phase.Defeat) return false;
            BeginDefeat(true);
            return true;
        }

        private void BeginDefeat(bool test)
        {
            testVictory = test;
            EnemyHealth = 0;
            AimPoint = -1;
            reloadPool = 0;
            SetPhase(Phase.Defeat, DefeatSlot, 3000);
            Feedback = "Enemy defeated";
            if (!test) Sound("monster.death." + EventId, "combat.monster.death", "monster.death");
            Log(test ? "TEST LETHAL" : "LETHAL");
        }

        public void Tick(float ms)
        {
            if (!Active || Dead || ms <= 0) return;
            if (state.BattlePending != EventId || state.Event != EventId || state.Scenario != entryScenario || state.World != entryWorld)
            { Reset(); return; }
            ms = Math.Min(ms, 100);
            EncounterClock += ms;
            ClipTime += ms;
            impactClock = Math.Max(0, impactClock - ms);
            flashClock = Math.Max(0, flashClock - ms);
            if (CurrentPhase == Phase.Defeat)
            {
                remaining -= ms;
                if (remaining < 0)
                {
                    int id = EventId;
                    bool test = testVictory;
                    if (completeVictory(id, test))
                    {
                        if (!test) Sound("combat.victory");
                        Reset();
                    }
                    else { remaining = float.PositiveInfinity; Feedback = "Victory transition blocked; inspect combat log"; Log("VICTORY REJECTED"); }
                }
                return;
            }
            if (CurrentPhase == Phase.Entry)
            {
                remaining -= ms;
                if (remaining <= 0) { SetPhase(Phase.Idle, IdleSlot); AutoReload(); }
                return;
            }
            if (Reloading)
            {
                reloadClock -= ms;
                if (reloadClock < 0)
                {
                    int pool = reloadPool;
                    reloadPool = 0;
                    TransferReload(state, pool);
                    Feedback = "Reloaded";
                    Sound("combat.reload.complete", "combat.reload.end");
                    Log("RELOAD END");
                }
            }
            if (Aiming)
            {
                bool wasAligned = Aligned;
                aimClock += ms;
                if (!wasAligned && Aligned) Sound("combat.timing.ready");
                if (aimClock > aimDuration * .75f) ResolveAim(false);
                return;
            }
            switch (CurrentPhase)
            {
                case Phase.Windup:
                    remaining -= ms;
                    if (remaining <= 0) StartAttack();
                    break;
                case Phase.Attack:
                    remaining -= ms;
                    if (remaining <= 0) ApplyEnemyAttack();
                    break;
                case Phase.Recovery:
                case Phase.Reaction:
                    remaining -= ms;
                    if (remaining <= 0) SetPhase(Phase.Idle, IdleSlot);
                    break;
                case Phase.Idle:
                    TickIdle(ms);
                    break;
            }
        }

        private void TickIdle(float ms)
        {
            movementClock -= ms;
            attackClock -= ms;
            if (Category == 1)
            {
                HorizontalOffset += direction * ms * .025f;
                if (Math.Abs(HorizontalOffset) >= 65 || movementClock <= 0)
                {
                    HorizontalOffset = Math.Max(-65, Math.Min(65, HorizontalOffset));
                    direction = -direction;
                    movementClock = 3000;
                    SoundCue?.Invoke(6);
                }
            }
            else if (Category == 2 && movementClock <= 0)
            {
                // Native position 3 attacks; guarantee periodic visits in the PC prototype.
                Position = Position == 3 ? random.Next(3) : 3;
                movementClock = 4000;
                attackClock = Cadence;
                SetPhase(Phase.Idle, IdleSlot);
                SoundCue?.Invoke(6);
                Log("REPOSITION");
            }
            if (attackClock > 0 || Category == 2 && Position != 3) return;
            if (Category == 3)
            {
                int roll = random.Next(100);
                strongAttack = roll < 35;
                if (strongAttack) { SetPhase(Phase.Windup, 5, 2500); Log("WINDUP"); return; }
                if (roll >= 80) { SetPhase(Phase.Reaction, 3, 1000); attackClock = Cadence; return; }
            }
            if (Category == 4)
            {
                Position = (Position + random.Next(1, 4)) % 4;
                strongAttack = Position == 2;
            }
            StartAttack();
        }

        private void StartAttack()
        {
            int slot = AttackSlot;
            float duration = Duration(slot);
            if (Category == 3) duration = Math.Max(duration, strongAttack ? 900 : 600);
            SetPhase(Phase.Attack, slot, duration);
            Feedback = "Enemy attacking";
            if (strongAttack)
                Sound("monster.attack.strong." + EventId, "monster.attack.strong", "monster.attack." + EventId, "combat.monster.attack", "monster.attack");
            else Sound("monster.attack." + EventId, "combat.monster.attack", "monster.attack");
            Log("ATTACK START");
        }

        private void ApplyEnemyAttack()
        {
            int damage = Category == 1 ? 5 : Category == 2 ? 10 : Category == 3 ? (strongAttack ? 20 : 10) : (strongAttack ? 25 : 15);
            int previous = state.Health;
            state.SetHealth(previous - damage);
            flashClock = 400;
            Sound("combat.player.hurt", "player.hurt");
            if (previous > 25 && state.Health > 0 && state.Health <= 25) Sound("player.health.low");
            Log($"PLAYER HIT old={previous} new={state.Health} damage={damage}");
            strongAttack = false;
            if (state.Health <= 0)
            {
                if (Reloading) Sound("combat.reload.cancel");
                if (Aiming) Sound("combat.aim.cancel");
                reloadPool = 0;
                AimPoint = -1;
                SetPhase(Phase.Dead, IdleSlot);
                Feedback = "Game over";
                Sound("combat.player.death");
                Log("PLAYER DEAD");
                return;
            }
            SetPhase(Phase.Recovery, RecoverySlot, Duration(RecoverySlot));
            attackClock = Cadence;
            Feedback = "Player hurt";
        }
    }
}
