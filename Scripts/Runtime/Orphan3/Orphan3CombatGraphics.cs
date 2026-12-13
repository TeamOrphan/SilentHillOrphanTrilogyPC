using System;
using System.Collections.Generic;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    /// <summary>Audited native animation IDs, with a provisional PC-space placement adapter.</summary>
    public sealed class Orphan3CombatGraphics
    {
        private readonly Orphan3GameRuntime game;
        private readonly Action<string> log;
        private readonly HashSet<string> logged = new HashSet<string>();
        private readonly Dictionary<string, int[]> bounds = new Dictionary<string, int[]>();
        private readonly Dictionary<int, int[]> atlasSizes = new Dictionary<int, int[]>();
        private readonly HashSet<string> rejected = new HashSet<string>();
        private static readonly int[] Descriptors = {0, 0x010001b6, 0x0100021e, 0x0100021c, 0x010001b0};
        private static readonly int[][] Clips = {
            new int[0], new[] {0xaf,0xac,0xae,0xad},
            new[] {0x14d,0x14e,0x150,0x14d,0x14b,0x14f,0x151,0x149,0x14c,0x14a},
            new[] {0x147,0x141,0x148,0x142,0x143,0x144},
            new[] {0x70,0x6e,0x6f,0x70,0x73,0x71,0x72,0x73,0x76,0x74,0x75,0x76,0x79,0x77,0x78,0x79}
        };

        public Orphan3CombatGraphics(Orphan3GameRuntime game, Action<string> log)
        {
            this.game = game;
            this.log = log;
        }

        public static int Descriptor(int category) => Descriptors[category];
        public static int Animation(int category, int slot) => 0x01000000 | Clips[category][slot];
        public static bool Wrap(int category, int slot) => category == 1 && slot == 0 || category == 2 && slot <= 3;
        public static int GroupAt(Orphan3Animation animation, float time, bool wrap)
        {
            if (animation.Groups.Length == 0) return 0;
            int duration = animation.Groups.Sum(g => Math.Max(1, g.Duration));
            float elapsed = Math.Max(0, time);
            if (wrap) elapsed %= duration;
            for (int i = 0; i < animation.Groups.Length; i++)
            {
                elapsed -= Math.Max(1, animation.Groups[i].Duration);
                if (elapsed < 0) return i;
            }
            return animation.Groups.Length - 1;
        }

        private void Once(string message)
        {
            if (logged.Add(message)) log?.Invoke(message);
        }

        public int Duration(int category, int slot)
        {
            try { return game.Visuals.Animation(Animation(category, slot)).Groups.Sum(g => Math.Max(1, g.Duration)); }
            catch (Exception ex) { Once("COMBAT CLIP ERROR: " + ex.Message); return 600; }
        }

        public sealed class Pose
        {
            public Orphan3SceneLayer Layer;
            public int[] Bounds;
            public int[][] Centers;
            public int Side;
            public int VerticalOffset;
            public bool NativePoints;
            public int Hit(int x, int y)
            {
                int result = -1;
                for (int i = 0; i < Centers.Length; i++)
                {
                    int left = Centers[i][0] - Side / 2, top = Centers[i][1] - Side / 2;
                    if (x >= left && x < left + Side && y >= top && y < top + Side) result = i;
                }
                return result;
            }
        }

        private int[] FirstBounds(int descriptor, int animation)
        {
            string key = descriptor.ToString("x8") + ":" + animation.ToString("x8");
            if (bounds.TryGetValue(key, out var result)) return result;
            if (rejected.Contains(key)) throw new InvalidOperationException("Previously rejected combat clip " + key);
            try
            {
                var sprite = game.Visuals.Sprite(descriptor);
                var clip = game.Visuals.Animation(animation);
                if (!atlasSizes.TryGetValue(sprite.PngId, out var size))
                {
                    size = Orphan3Compositor.PngSize(game.Resources.Read(sprite.PngId, "png"));
                    atlasSizes.Add(sprite.PngId, size);
                }
                var zero = new Orphan3SceneLayer { Descriptor = descriptor, Animation = animation };
                int[] first = null;
                for (int group = 0; group < clip.Groups.Length; group++)
                {
                    var parts = Orphan3Compositor.Compose(zero, sprite, clip, group, true);
                    foreach (var part in parts) Orphan3Compositor.ValidateCrop(part, size[0], size[1]);
                    if (first != null || parts.Count == 0) continue;
                    result = new[] { parts.Min(p => p.X), parts.Min(p => p.Y), parts.Max(p => p.X + p.Width), parts.Max(p => p.Y + p.Height) };
                    if (result[2] > result[0] && result[3] > result[1]) first = result;
                }
                if (first == null) throw new InvalidOperationException("Combat clip contains no drawable group.");
                bounds[key] = first;
                Once($"COMBAT CLIP {key} png={sprite.PngId:x8} groups={clip.Groups.Length} bounds={string.Join(",",first)}");
                return first;
            }
            catch
            {
                rejected.Add(key);
                throw;
            }
        }

        private int[][] LocalPoints(int category, int slot, int position)
        {
            int[] x, y;
            switch (category)
            {
                case 1:
                    x = game.Tables.CombatPointRow("k.r.[I"); y = game.Tables.CombatPointRow("k.s.[I"); break;
                case 2:
                    if (slot >= 4)
                    {
                        x = game.Tables.CombatPointRow("k.z.[I"); y = game.Tables.CombatPointRow("k.A.[I");
                    }
                    else
                    {
                        x = game.Tables.CombatPointRow("k.g.[[I", position); y = game.Tables.CombatPointRow("k.h.[[I", position);
                    }
                    break;
                case 3:
                    x = game.Tables.CombatPointRow("k.i.[[I", slot); y = game.Tables.CombatPointRow("k.j.[[I", slot); break;
                default:
                    x = game.Tables.CombatPointRow("k.k.[[I", slot); y = game.Tables.CombatPointRow("k.l.[[I", slot); break;
            }
            return x.Length >= 3 && y.Length >= 3 ? Enumerable.Range(0, 3).Select(i => new[] {x[i], y[i]}).ToArray() : null;
        }

        public const int ElevatorGroundOffset = 25;

        // The ordinary battle camera faces outward, opposite the room entrance.
        // All ordinary poses use the same ground line; only the elevator view
        // needs a lower line. Keep the original boss and all other views intact.
        public static int GroundLine(int area, int entranceFacing, int category)
        {
            bool elevator = category >= 1 && category <= 3 &&
                Orphan3CorridorPlans.IsElevatorView(area, (entranceFacing + 2) % 4);
            return 245 + (elevator ? ElevatorGroundOffset : 0);
        }

        public Pose GetPose(Orphan3CombatController combat)
        {
            try
            {
                int category = combat.Category, slot = combat.Slot;
                int descriptor = Descriptor(category), animation = Animation(category, slot);
                int[] b = FirstBounds(descriptor, animation);
                int w = b[2] - b[0], h = b[3] - b[1];
                // Original anchors depend on handset metrics. Place the native-size
                // pose in the PC room, retaining all authored multipart offsets.
                int cx = 180 + (int)combat.HorizontalOffset;
                if (category == 2) cx = new[] {180,100,260,180}[combat.Position];
                if (category == 4) cx = new[] {180,140,180,220}[combat.Position];
                int left = Math.Max(0, Math.Min(360 - w, cx - w / 2));
                int ground = GroundLine(game.State.Area, game.State.Facing, category);
                int top = Math.Max(0, Math.Min(320 - h, ground - h));
                int originalTop = Math.Max(0, Math.Min(320 - h, 245 - h));
                var layer = new Orphan3SceneLayer {
                    Label = "SH3 enemy", Descriptor = descriptor, Animation = animation,
                    X = left - b[0], Y = top - b[1], PreferredGroup = GroupAt(game.Visuals.Animation(animation), combat.ClipTime, Wrap(category, slot))
                };
                var points = LocalPoints(category, slot, combat.Position);
                bool native = points != null && points.All(p => p[0] >= 0 && p[0] < w && p[1] >= 0 && p[1] < h);
                if (!native)
                {
                    // If the native point-to-pose origin cannot be validated, use
                    // accessible PC targets on the displayed sprite, never offscreen.
                    points = new[] { new[] {w / 2, h / 5}, new[] {w / 2, h / 2}, new[] {w / 5, 2 * h / 5} };
                    Once($"PC POINT FALLBACK cat={category} slot={slot} bounds={w}x{h}");
                }
                else Once($"NATIVE POINT ROW cat={category} slot={slot} pos={combat.Position} local={string.Join(";", points.Select(p => string.Join(",",p)))} bounds={w}x{h}");
                return new Pose {
                    Layer = layer, Bounds = new[] {left,top,left+w,top+h}, NativePoints = native,
                    VerticalOffset = top - originalTop,
                    Centers = points.Select(p => new[] {Math.Max(1, Math.Min(358,left+p[0])), Math.Max(1,Math.Min(318,top+p[1]))}).ToArray(),
                    Side = category == 1 ? 12 : category == 3 ? 17 : category == 4 && slot <= 1 ? 32 : 15
                };
            }
            catch (Exception ex) { Once("COMBAT POSE ERROR: " + ex.Message); return null; }
        }

        public Orphan3SceneLayer Effect(int descriptor, int animation, float elapsed, int cx, int cy, bool wrap = false)
        {
            try
            {
                var b = FirstBounds(descriptor, animation);
                return new Orphan3SceneLayer {
                    Label = "SH3 combat effect", Descriptor = descriptor, Animation = animation,
                    X = cx - (b[0]+b[2])/2, Y = cy - (b[1]+b[3])/2,
                    PreferredGroup = GroupAt(game.Visuals.Animation(animation), elapsed, wrap)
                };
            }
            catch (Exception ex) { Once("COMBAT EFFECT ERROR: " + ex.Message); return null; }
        }
    }
}
