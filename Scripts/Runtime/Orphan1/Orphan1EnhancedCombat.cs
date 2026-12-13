using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SilentHillPort.Core
{
    /// <summary>Presentation and targeting only. Orphan 1's VM still owns combat rules.</summary>
    public sealed class Orphan1EnhancedCombat
    {
        private readonly Random random = new Random();
        private long lastAdvance = -1;
        private long zoneRemaining;
        private long zoneStart;
        private long attackStart = -1, hitStart = -1, shotStart = -1;
        private long damageStart = -1, damageEnd;
        private RoomObjectDefinition body;
        private bool dead;

        public bool Enabled { get; set; }
        public Orphan2EnemyMotion Motion { get; } = new Orphan2EnemyMotion();
        public long ZoneIntervalMilliseconds { get; set; } = 3000;
        public long HitDurationMilliseconds { get; set; } = 250;
        public long AttackWindupMilliseconds { get; set; } = 700;
        public double GunRecoilPixels { get; set; } = 8;
        public long RecoilMilliseconds { get; set; } = 150;
        public int Zone { get; private set; } = -1;
        public int MaxHealth { get; private set; }
        public string LastShotResult { get; private set; }
        public string DamageGraphic { get; private set; }
        public int DamageColor { get; private set; }
        public bool HasBody => Enabled && body != null;
        public bool Alive => HasBody && !dead;
        public long ZoneElapsed(long now) => Math.Max(0, now - zoneStart);
        public long AttackElapsed(long now) => Math.Max(0, now - attackStart);
        public long HitElapsed(long now) => Math.Max(0, now - hitStart);
        public bool IsAttacking(long now) => Alive && attackStart >= 0 &&
            now - attackStart < Math.Max(1, AttackWindupMilliseconds);
        public bool IsReacting(long now) => Alive && hitStart >= 0 &&
            now - hitStart < Math.Max(1, HitDurationMilliseconds);

        private static double Fade(long now, long start, long duration)
        {
            if (start < 0 || now < start || duration <= 0) return 0;
            return Math.Max(0, 1.0 - (now - start) / (double)duration);
        }

        public double RecoilOffsetY(long now) => Alive ? -GunRecoilPixels * Fade(now, shotStart, RecoilMilliseconds) : 0;
        public double DamageStrength(long now) => HasBody ? Fade(now, damageStart, damageEnd - damageStart) : 0;
        public double HitStrength(long now) => Alive ? Fade(now, hitStart, HitDurationMilliseconds) : 0;
        public bool ShowShotResult(long now) => HasBody && shotStart >= 0 && now - shotStart < 1100;

        public void Begin(RoomObjectState monster, int hp, long now)
        {
            Reset();
            if (!Enabled || monster == null) return;
            body = monster.Definition;
            MaxHealth = Math.Max(1, hp);
            Zone = random.Next(3);
            zoneRemaining = Math.Max(1, ZoneIntervalMilliseconds);
            zoneStart = now;
        }

        public void Reset()
        {
            Motion.Reset();
            body = null;
            dead = false;
            Zone = -1;
            MaxHealth = 0;
            lastAdvance = -1;
            zoneRemaining = zoneStart = 0;
            attackStart = hitStart = shotStart = damageStart = -1;
            damageEnd = 0;
            DamageGraphic = LastShotResult = null;
            DamageColor = 0;
        }

        public void FreezeForDeath()
        {
            if (!HasBody) return;
            dead = true;
            Zone = -1;
            attackStart = hitStart = -1;
            Suspend();
        }

        public bool IsLayer(RoomObjectState item)
        {
            if (!HasBody || item == null || item.Definition.Type != 1) return false;
            var d = item.Definition;
            // Room graph audit: these scripts form the original monster's layered art.
            // Require the same anchor for auxiliary layers to avoid moving unrelated art.
            if (ReferenceEquals(d, body)) return true;
            if (d.X != body.X || d.Y != body.Y) return false;
            switch (d.Script)
            {
                case "6y": case "70": case "71": case "72": case "73":
                case "new_monster_hurt1": case "new_monster_hurt2":
                    return true;
                default: return false;
            }
        }

        public int OffsetX(RoomObjectState item) => IsLayer(item) ? Motion.OffsetX : 0;
        public int OffsetY(RoomObjectState item, long now)
        {
            if (!IsLayer(item) || !Alive) return 0;
            if (IsAttacking(now))
            {
                double p = AttackElapsed(now) / (double)Math.Max(1, AttackWindupMilliseconds);
                return -(int)Math.Round(8 * Math.Sin(Math.PI * p));
            }
            if (IsReacting(now))
                return (int)Math.Round(3 * Math.Sin(HitElapsed(now) / 22.0) * HitStrength(now));
            return 0;
        }

        public void Suspend()
        {
            Motion.Suspend();
            lastAdvance = -1;
        }

        public void ResumeAfterAim(long elapsed)
        {
            zoneStart += elapsed;
            if (attackStart >= 0) attackStart += elapsed;
            if (hitStart >= 0) hitStart += elapsed;
            if (shotStart >= 0) shotStart += elapsed;
            if (damageStart >= 0)
            {
                damageStart += elapsed;
                damageEnd += elapsed;
            }
            Suspend();
        }

        public void Advance(long now, bool equipped, bool shotPending,
            Func<(int Left, int Right)?> bounds, int viewportWidth)
        {
            if (!Alive || IsAttacking(now) || IsReacting(now)) { Suspend(); return; }
            // A click must resolve against the marker and patrol pose last shown.
            if (shotPending) { Suspend(); return; }
            if (!Motion.Configured)
            {
                var range = bounds?.Invoke();
                if (range.HasValue)
                {
                    int left = Math.Max(0, range.Value.Left);
                    int right = Math.Min(viewportWidth, range.Value.Right);
                    double margin = Motion.WallMargin;
                    if (!Motion.Configure(left, right, viewportWidth))
                    {
                        Motion.WallMargin = 0;
                        Motion.Configure(left, right, viewportWidth);
                        Motion.WallMargin = margin;
                    }
                }
            }
            Motion.Advance(now / 1000.0);
            long elapsed = lastAdvance < 0 ? 0 : Math.Min(250, Math.Max(0, now - lastAdvance));
            lastAdvance = now;
            if (!equipped) return;
            zoneRemaining -= elapsed;
            if (zoneRemaining > 0) return;
            // Choose another of the three zones, never the current one.
            Zone = (Zone + 1 + random.Next(2)) % 3;
            zoneRemaining = Math.Max(1, ZoneIntervalMilliseconds);
            zoneStart = now;
        }

        public void Attack(long now)
        {
            if (!Alive) return;
            attackStart = now;
            Suspend();
        }

        public void Shot(long now, bool focused)
        {
            if (!Alive) return;
            shotStart = now;
            LastShotResult = focused ? "NO DAMAGE" : "MISS";
        }

        public void ConfirmDamage(long now, int previous, int current)
        {
            if (!Alive || current >= previous) return;
            LastShotResult = "HIT";
            if (current > 0) hitStart = now;
            Suspend();
        }

        public void DamageEffect(long now, object[] operands)
        {
            if (!Alive) return;
            DamageGraphic = operands.Length > 0 ? ScriptValue.Str(operands[0]) : null;
            DamageColor = operands.Length > 1 ? ScriptValue.Int(operands[1]) : 0xff0000;
            long first = operands.Length > 2 ? Math.Max(0, ScriptValue.Int(operands[2])) : 100;
            long second = operands.Length > 3 ? Math.Max(0, ScriptValue.Int(operands[3])) : 150;
            long repeat = operands.Length > 4 ? Math.Max(1, ScriptValue.Int(operands[4])) : 1;
            damageStart = now;
            damageEnd = now + (long)Math.Max(150, Math.Min(1200, (first + second) * (double)repeat));
        }
    }

    /// <summary>Reads the sequel's original target frame sequences without executing gameplay.</summary>
    public static class Orphan2WeakPointSource
    {
        public sealed class Frame
        {
            public string Graphic;
            public int Duration, X, Y;
        }

        private sealed class ReadOnlyHost : IScriptHost
        {
            public object Execute(ScriptExecutionContext context, int opcode, object[] operands)
            {
                throw new InvalidOperationException("Unexpected marker presentation opcode " + opcode);
            }
        }

        public static Frame[] ReadZone(RoomObjectDefinition marker, ScriptDefinition script, int zone)
        {
            if (marker == null || marker.Type != 1 || zone < 1 || zone > 3)
                throw new InvalidDataException("Invalid sequel weak-point record");
            // Independent state; no original-game VM, inventory, checkpoint or audio is touched.
            var state = new GameState { CurrentRoom = "combatEnemy1", BattleMode = true };
            state.Set("enemy_dead", "pf"); state.Set("pf", 0);
            state.Set("rf", "rh"); state.Set("rh", 4);
            state.Set("sys_maxAttackZones", 3); state.Set("sys_enemy_zone", zone);
            state.Set("sys_enemy_anim", 0); state.Set("sys_battleState", 2);
            state.Set("lz", 1); state.Set("lf", "dark"); state.Set("sys_health", 5);
            state.Add("i", 1);
            var vm = new GameScriptInterpreter(state, new ReadOnlyHost());
            var owner = new RoomObjectState { Definition = marker, Graphic = marker.Graphic };
            var sequence = vm.ExecuteEntry(script, 18, null, owner);
            if (sequence.Status == ExecutionStatus.Faulted)
                throw new InvalidDataException(sequence.Error);
            if (sequence.Status == ExecutionStatus.Returned && sequence.Result is object[] frames && frames.Length > 0)
            {
                if (frames.Length % 4 != 0) throw new InvalidDataException("Invalid weak-point frame array");
                var result = new List<Frame>();
                for (int n = 0; n < frames.Length; n += 4)
                {
                    long ms = Math.Abs((long)ScriptValue.Int(frames[n + 1]));
                    if (ms == 0) continue;
                    result.Add(new Frame { Graphic = ScriptValue.Str(frames[n]), Duration = (int)Math.Min(60000, ms),
                        X = ScriptValue.Int(frames[n + 2]), Y = ScriptValue.Int(frames[n + 3]) });
                }
                if (result.Count > 0) return result.ToArray();
            }
            var graphic = vm.ExecuteEntry(script, 3, marker.Graphic, owner);
            if (graphic.Status == ExecutionStatus.Faulted) throw new InvalidDataException(graphic.Error);
            string id = graphic.Status == ExecutionStatus.Returned && graphic.Result != null
                ? ScriptValue.Str(graphic.Result) : ScriptValue.Str(marker.Graphic);
            // If a build uses a static sprite, blink its original art rather than synthesize a marker.
            return new[] { new Frame { Graphic = id, Duration = 450 }, new Frame { Duration = 150 } };
        }

        public static Frame[][] Load(string root, out string resourceFolder)
        {
            var profile = new Orphan2GameRuntime(root);
            resourceFolder = profile.ResourceFolder;
            string rom = Path.Combine(root, resourceFolder, "rom");
            string scr = Path.Combine(root, resourceFolder, "scr");
            string gfx = Path.Combine(root, resourceFolder, "gfx", "transform0");
            if (!File.Exists(Path.Combine(rom, "setup.bin")) || !File.Exists(Path.Combine(scr, "setupScript.bin")) ||
                !Directory.Exists(gfx) || !Directory.Exists(Path.Combine(root, profile.LanguageFolder)) ||
                !Directory.EnumerateFiles(Path.Combine(root, profile.LanguageFolder), "*.lan").Any())
                throw new FileNotFoundException("Orphan 2 extracted game data is incomplete");
            var room = RoomDecoder.Decode("combatEnemy1", File.ReadAllBytes(Path.Combine(rom, "combatEnemy1.bin")), profile);
            string[] ids = { "ch", "ci", "cj" };
            var zones = new Frame[ids.Length][];
            for (int i = 0; i < ids.Length; i++)
            {
                var marker = room.Objects.Single(o => o.Script == ids[i]);
                var script = ScriptDecoder.Decode(ids[i], File.ReadAllBytes(Path.Combine(scr, ids[i] + ".bin")));
                zones[i] = ReadZone(marker, script, i + 1);
            }
            return zones;
        }
    }
}
