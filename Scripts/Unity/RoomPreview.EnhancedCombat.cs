using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SilentHillPort.Core;
using UnityEngine;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        [Header("Orphan 1 Enhanced Combat (optional)")]
        [SerializeField, Min(0f)] private float enhancedEnemySpeed = 30f;
        [SerializeField, Min(0f)] private float enhancedWallMargin = 40f;
        [SerializeField, Min(0f)] private float enhancedWeakPointPadding = 8f;
        [SerializeField, Min(0.1f)] private float enhancedZoneInterval = 3f;
        // Provisional native channel selection: 18 keeps the original idle renderer.
        [SerializeField, Range(18, 23)] private int enhancedAttackAnimationSlot = 19;
        [SerializeField, Range(18, 23)] private int enhancedHitAnimationSlot = 20;
        [SerializeField] private bool enhancedDamageEffects = true;

        [Header("Trilogy Enhanced Combat timing")]
        [SerializeField, Min(100f)] private float criticalTimingDuration = 1000f;
        [SerializeField, Range(.51f, 1f)] private float criticalTimingWindowEnd = .75f;
        [SerializeField, Range(1f, 4f)] private float criticalDamageMultiplier = 2f;
        [SerializeField, Min(.01f)] private float sequelEnemyFlashDuration = .22f;
        [SerializeField, Range(0f, 1f)] private float sequelEnemyFlashIntensity = .85f;
        private BorrowedCombatArt borrowedTimingArt;

        private string EnhancedCombatPreference => TrilogyPreferences.CombatKey(gameRuntime.IsSequel ? 1 : 0);
        private readonly Dictionary<string, MarkerImage> enhancedMarkerImages = new Dictionary<string, MarkerImage>(StringComparer.Ordinal);
        private MarkerSequence[] enhancedMarkers;
        private bool EnhancedCombatAvailable => gameRuntime.IsSequel || enhancedMarkers != null;
        private bool EnhancedCombatRequested => EnhancedCombatAvailable && PlayerPrefs.GetInt(EnhancedCombatPreference, 0) != 0;

        private sealed class MarkerImage
        {
            public Texture2D Texture;
            public Vector2Int Anchor;
            public Rect VisiblePixels;
            public bool Visible => VisiblePixels.width > 0 && VisiblePixels.height > 0;
        }

        private sealed class MarkerFrame
        {
            public MarkerImage Image;
            public Rect DrawBounds;
            public int Duration;
        }

        private sealed class MarkerSequence
        {
            public MarkerFrame[] Frames;
            public Rect VisibleBounds;
            public Vector2 Center => VisibleBounds.center;
            public int Duration;

            public MarkerFrame At(long elapsed)
            {
                long at = Math.Max(0, elapsed) % Math.Max(1, Duration);
                foreach (var frame in Frames)
                {
                    if (at < frame.Duration) return frame;
                    at -= frame.Duration;
                }
                return Frames[0];
            }
        }

        private static Rect UnionBounds(Rect a, Rect b) => Rect.MinMaxRect(
            Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
            Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private static Rect VisiblePixels(Texture2D texture)
        {
            var pixels = texture.GetPixels32();
            int left = texture.width, top = texture.height, right = -1, bottom = -1;
            for (int y = 0; y < texture.height; y++)
            {
                for (int x = 0; x < texture.width; x++)
                {
                    if (pixels[(texture.height - 1 - y) * texture.width + x].a == 0) continue;
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
            }
            return right < left ? Rect.zero : Rect.MinMaxRect(left, top, right + 1, bottom + 1);
        }

        private MarkerImage LoadEnhancedMarkerImage(string root, string folder, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id != Path.GetFileName(id) || id.Contains("..")) throw new InvalidDataException("Invalid marker image ID");
            if (enhancedMarkerImages.TryGetValue(id, out var existing)) return existing;
            // Explicitly load from SH2; graphic IDs overlap between the two titles.
            string path = Path.Combine(root, folder, "gfx", "transform0", id + ".png");
            if (!File.Exists(path))
            {
                if (id == "0") return null; // script blank frame
                throw new FileNotFoundException("Missing original Orphan 2 marker graphic: " + id, path);
            }
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                if (!texture.LoadImage(bytes)) throw new InvalidDataException("Invalid weak-point PNG " + id);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                var marker = new MarkerImage { Texture = texture, Anchor = ReadAnchor(bytes), VisiblePixels = VisiblePixels(texture) };
                enhancedMarkerImages.Add(id, marker);
                return marker;
            }
            catch { Destroy(texture); throw; }
        }

        private void LoadEnhancedCombatResources(string root)
        {
            if (gameRuntime.IsSequel) return;
            try
            {
                var zones = Orphan2WeakPointSource.Load(root, out string folder);
                var loaded = new MarkerSequence[zones.Length];
                for (int z = 0; z < zones.Length; z++)
                {
                    var frames = new List<MarkerFrame>();
                    Rect? visible = null;
                    foreach (var frame in zones[z])
                    {
                        var image = LoadEnhancedMarkerImage(root, folder, frame.Graphic);
                        Rect draw = image == null ? Rect.zero : new Rect(frame.X - image.Anchor.x,
                            frame.Y - image.Anchor.y, image.Texture.width, image.Texture.height);
                        if (image != null && image.Visible)
                        {
                            var bounds = new Rect(draw.position + image.VisiblePixels.position, image.VisiblePixels.size);
                            visible = visible.HasValue ? UnionBounds(visible.Value, bounds) : bounds;
                        }
                        frames.Add(new MarkerFrame { Image = image, DrawBounds = draw, Duration = frame.Duration });
                    }
                    if (!visible.HasValue || frames.Count == 0)
                        throw new InvalidDataException("Orphan 2 zone " + (z + 1) + " has no visible marker frames");
                    loaded[z] = new MarkerSequence { Frames = frames.ToArray(), VisibleBounds = visible.Value,
                        Duration = frames.Sum(f => f.Duration) };
                    trace?.WriteLine("SH1 ENHANCED ZONE ART " + (z + 1) + ": " +
                        string.Join(",", zones[z].Select(f => f.Graphic ?? "blank")));
                }
                enhancedMarkers = loaded;
                trace?.WriteLine("SH1 ENHANCED AVAILABLE (original SH2 marker resources validated)");
            }
            catch (Exception ex)
            {
                ReleaseEnhancedCombatResources();
                trace?.WriteLine("SH1 ENHANCED UNAVAILABLE: " + ex.Message);
            }
        }

        private void ReleaseEnhancedCombatResources()
        {
            enhancedMarkers = null;
            foreach (var marker in enhancedMarkerImages.Values) Destroy(marker.Texture);
            enhancedMarkerImages.Clear();
        }

        private void ApplyEnhancedCombatSettings(RoomRuntime room)
        {
            if (room.Combat is Orphan2CombatRuntime sequel)
            {
                sequel.EnhancedEnabled = EnhancedCombatRequested;
                sequel.Timing.DurationMilliseconds = criticalTimingDuration;
                sequel.Timing.WindowEnd = criticalTimingWindowEnd;
                sequel.CriticalMultiplier = criticalDamageMultiplier;
                sequel.EnemyFlashDuration = sequelEnemyFlashDuration;
                return;
            }
            if (!(room.Combat is Orphan1CombatRuntime combat)) return;
            combat.Timing.DurationMilliseconds = criticalTimingDuration;
            combat.Timing.WindowEnd = criticalTimingWindowEnd;
            combat.CriticalMultiplier = criticalDamageMultiplier;
            // Never change the target rules or reset the patrol halfway through a fight.
            if (!combat.Active && !room.DeathInProgress)
                combat.Enhanced.Enabled = EnhancedCombatRequested;
            combat.Enhanced.Motion.Speed = enhancedEnemySpeed;
            combat.Enhanced.Motion.WallMargin = enhancedWallMargin;
            combat.Enhanced.ZoneIntervalMilliseconds = Math.Max(100, (long)(enhancedZoneInterval * 1000f));
            combat.EnhancedBodyBounds = EnhancedMotionBounds;
            if (room.ForegroundBusy) combat.Enhanced.Suspend();
        }

        private void DrawEnhancedCombatOption(Rect bounds)
        {
            if (!EnhancedCombatAvailable) return;
            bool old = GUI.enabled;
            GUI.enabled = old && !runtime.Combat.Active && !runtime.DeathInProgress;
            if (ActionButton(bounds, T("Enhanced combat") + ": " + T(EnhancedCombatRequested ? "On" : "Off")))
            {
                PlayerPrefs.SetInt(EnhancedCombatPreference, EnhancedCombatRequested ? 0 : 1);
                PlayerPrefs.Save();
                ApplyEnhancedCombatSettings(runtime);
            }
            GUI.enabled = old;
        }

        private (int Left, int Right)? EnhancedMotionBounds(RoomObjectState monster)
        {
            int left = int.MaxValue, right = int.MinValue;
            foreach (var item in runtime.Objects)
            {
                if (item != monster && (item.Definition.Script != "6y" ||
                    item.Definition.X != monster.Definition.X || item.Definition.Y != monster.Definition.Y)) continue;
                if (!item.Active) continue;
                var bounds = CombatMotionBodyBounds(item);
                if (!bounds.HasValue) continue;
                left = Math.Min(left, bounds.Value.Left);
                right = Math.Max(right, bounds.Value.Right);
            }
            return left < right ? (left, right) : ((int Left, int Right)?)null;
        }

        private bool TryEnhancedMarker(Orphan1CombatRuntime combat, out MarkerSequence marker, out Vector2 center)
        {
            marker = null;
            center = Vector2.zero;
            if (!combat.Enhanced.Alive || !combat.Equipped || enhancedMarkers == null || combat.Monster == null ||
                combat.Enhanced.Zone < 0 || combat.Enhanced.Zone >= enhancedMarkers.Length ||
                combat.Enhanced.IsAttacking(combat.PresentationTime(runtime.Scheduler.Now)) || combat.Enhanced.IsReacting(combat.PresentationTime(runtime.Scheduler.Now))) return false;
            // Locate the marker on the *current rendered body* in logical SH1 room pixels.
            Rect? body = null;
            foreach (var item in runtime.Objects)
            {
                if (!item.Active || !combat.Enhanced.IsLayer(item) ||
                    (item.Definition.Script != "6z" && item.Definition.Script != "6y")) continue;
                VisitObjectFrames(item, (id, x, y, transform) =>
                {
                    if (TryCombatFrameBounds(id, x, y, transform, out var bounds))
                        body = body.HasValue ? UnionBounds(body.Value, bounds) : bounds;
                });
            }
            if (!body.HasValue) return false;
            Rect b = body.Value;
            float left = Mathf.Max(0, b.xMin), top = Mathf.Max(0, b.yMin);
            float right = Mathf.Min(SceneWidth, b.xMax), bottom = Mathf.Min(SceneHeight, b.yMax);
            if (right <= left || bottom <= top) return false;
            // The three body-relative placements are deliberately SH1-specific,
            // not copied from SH2's differently proportioned enemy sprites.
            int zone = combat.Enhanced.Zone;
            float fx = zone == 0 ? .50f : zone == 1 ? .42f : .58f;
            float fy = zone == 0 ? .22f : zone == 1 ? .49f : .75f;
            center = new Vector2(Mathf.Lerp(left, right, fx), Mathf.Lerp(top, bottom, fy));
            marker = enhancedMarkers[zone];
            return true;
        }

        private bool? EnhancedTargetHit(Orphan1CombatRuntime combat)
        {
            if (!combat.Enhanced.Alive) return null;
            if (!combat.Equipped || combat.Enhanced.IsAttacking(combat.PresentationTime(runtime.Scheduler.Now)) ||
                combat.Enhanced.IsReacting(combat.PresentationTime(runtime.Scheduler.Now))) return false;
            if (!TryEnhancedMarker(combat, out var marker, out var center))
                return null; // Fail safely to original body targeting if there is no resolvable body pose.
            var bounds = marker.VisibleBounds;
            bounds.position += center - marker.Center;
            float padding = Mathf.Max(0f, enhancedWeakPointPadding);
            bounds.xMin -= padding; bounds.xMax += padding;
            bounds.yMin -= padding; bounds.yMax += padding;
            // The union of visible marker frames remains targetable during its brief off-frame.
            return bounds.Contains(new Vector2(combat.AimX, combat.AimY));
        }

        private void DrawEnhancedMarker()
        {
            if (!(runtime.Combat is Orphan1CombatRuntime combat) || !combat.Active ||
                inventoryOpen || preparingRoom || dissolveRemaining > 0 || runtime.ForegroundBusy ||
                !TryEnhancedMarker(combat, out var marker, out var center)) return;
            var frame = marker.At(combat.Enhanced.ZoneElapsed(combat.PresentationTime(runtime.Scheduler.Now)));
            if (frame.Image == null || !frame.Image.Visible) return;
            var rect = frame.DrawBounds;
            rect.position += center - marker.Center;
            GUI.DrawTexture(rect, frame.Image.Texture);
        }

        private int EnhancedAnimationChannel(RoomObjectState item)
        {
            if (!(runtime.Combat is Orphan1CombatRuntime combat) || !combat.Enhanced.Alive ||
                !combat.Enhanced.IsLayer(item)) return 0;
            long now = combat.PresentationTime(runtime.Scheduler.Now);
            int slot = combat.Enhanced.IsAttacking(now) ? enhancedAttackAnimationSlot :
                combat.Enhanced.IsReacting(now) ? enhancedHitAnimationSlot : 18;
            int channel = Mathf.Clamp(slot - 18, 0, 5);
            var frames = item.Animations[channel];
            if (channel == 0 || frames == null || frames.Length == 0) return 0;
            for (int i = 0; i < frames.Length; i += 4)
            {
                string id = ScriptValue.Str(frames[i]);
                if (id != null && images.ContainsKey(id) && ScriptValue.Int(frames[i + 1]) != 0)
                    return channel;
            }
            return 0;
        }

        private long EnhancedAnimationElapsed()
        {
            var combat = (Orphan1CombatRuntime)runtime.Combat;
            var enhanced = combat.Enhanced;
            long now = combat.PresentationTime(runtime.Scheduler.Now);
            return enhanced.IsAttacking(now) ? enhanced.AttackElapsed(now) : enhanced.HitElapsed(now);
        }

        private void DrawEnhancedObject(RoomObjectState item)
        {
            if (runtime.Combat is Orphan2CombatRuntime sequel && sequel.IsEnemyBody(item) && sequel.EnemyFlashStrength > 0)
            {
                Color previous = GUI.color;
                try
                {
                    float intensity = Mathf.Clamp01((float)sequel.EnemyFlashStrength * sequelEnemyFlashIntensity);
                    GUI.color = previous * Color.Lerp(Color.white, new Color(1f, .12f, .12f, 1f), intensity);
                    DrawObject(item);
                }
                finally { GUI.color = previous; }
                return;
            }
            if (!(runtime.Combat is Orphan1CombatRuntime combat) || !combat.Enhanced.IsLayer(item) ||
                !combat.Enhanced.IsReacting(combat.PresentationTime(runtime.Scheduler.Now))) { DrawObject(item); return; }
            Color old = GUI.color;
            try
            {
                float hit = (float)combat.Enhanced.HitStrength(combat.PresentationTime(runtime.Scheduler.Now));
                GUI.color = old * Color.Lerp(Color.white, new Color(1f, .48f, .48f, 1f), hit);
                DrawObject(item);
            }
            finally { GUI.color = old; }
        }

        private void DrawLegacyCriticalTiming()
        {
            if (Event.current.type != EventType.Repaint || preparingRoom || inventoryOpen || runtime.ForegroundBusy || !runtime.Combat.Active) return;
            CriticalHitTiming timing = runtime.Combat is Orphan1CombatRuntime one ? one.Timing :
                runtime.Combat is Orphan2CombatRuntime two ? two.Timing : null;
            if (timing == null || !timing.Active) return;
            long now = runtime.Scheduler.Now;
            Vector2 center = ToDisplay(new Vector2(timing.X, timing.Y));
            if (CriticalTimingVisual.Draw(center, RoomScale, timing.Progress(now), timing.VisualWindowEnd, timing.Aligned(now))) return;
            float distance = timing.Separation(now) * RoomScale;
            Color ink = timing.Aligned(now) ? new Color(.25f, 1f, .3f) : new Color(1f, .25f, .2f);
            if (borrowedTimingArt == null)
            {
                borrowedTimingArt = new BorrowedCombatArt();
                borrowedTimingArt.LoadTiming(resourceRoot);
            }
            var icon = borrowedTimingArt.Timing(timing.Progress(now) * timing.DurationMilliseconds);
            Color previous = GUI.color;
            try
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2 point = center + new Vector2(side * distance, 0);
                    if (icon != null)
                    {
                        GUI.color = Color.white;
                        DrawFit(new Rect(point.x - 8, point.y - 8, 16, 16), icon);
                    }
                    GUI.color = ink;
                    GUI.DrawTexture(new Rect(point.x - 7, point.y - .5f, 14, 1), white);
                    GUI.DrawTexture(new Rect(point.x - .5f, point.y - 7, 1, 14), white);
                }
                GUI.color = Color.white;
                InteractionNameLabel.Draw(new Rect(20, 7, 216, 18), timing.Aligned(now) ? "NOW — click again!" : "Click when the icons meet", 10, TextAnchor.MiddleCenter);
            }
            finally { GUI.color = previous; }
        }

        private void DrawEnhancedFeedback()
        {
            if (!(runtime.Combat is Orphan1CombatRuntime combat) || !combat.Enhanced.HasBody ||
                preparingRoom || dissolveRemaining > 0) return;
            var enhanced = combat.Enhanced;
            long now = runtime.Scheduler.Now;
            float damage = (float)enhanced.DamageStrength(now);
            Color old = GUI.color;
            try
            {
                if (enhancedDamageEffects && damage > 0)
                {
                    var rect = new Rect(0, 0, SceneWidth, SceneHeight);
                    Color tint = enhanced.DamageColor == 0 ? Color.red : Rgb(enhanced.DamageColor);
                    tint.a = .32f * damage;
                    // Draw a uniform translucent flash. The original damage sprite
                    // may contain a dithered pattern, so do not stretch it over the room.
                    GUI.color = tint;
                    GUI.DrawTexture(rect, white);
                }
                if (debugEnemyHealthBars && (combat.Active || runtime.DeathInProgress))
                {
                    int hp = combat.EnemyHealth;
                    int max = Math.Max(1, enhanced.MaxHealth);
                    var bar = new Rect(80, 6, 96, 9);
                    GUI.color = new Color(0, 0, 0, .85f); GUI.DrawTexture(bar, white);
                    GUI.color = new Color(.75f, .16f, .12f, 1);
                    GUI.DrawTexture(new Rect(bar.x + 1, bar.y + 1, (bar.width - 2) * Mathf.Clamp01(hp / (float)max), bar.height - 2), white);
                    GUI.color = Color.white;
                    var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10 };
                    style.normal.textColor = Color.white;
                    GUI.Label(new Rect(48, 15, 160, 18), "Enemy HP: " + hp + "/" + max +
                        (enhanced.ShowShotResult(now) ? "  " + enhanced.LastShotResult : ""), style);
                }
            }
            finally { GUI.color = old; }
        }
    }
}
