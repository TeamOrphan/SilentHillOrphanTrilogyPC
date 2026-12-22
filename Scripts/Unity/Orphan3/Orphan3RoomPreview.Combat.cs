using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using SilentHillPort.Core;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private Orphan3CombatController Combat => Play.Combat;
        private Orphan3CombatGraphics CombatArt => Play.CombatGraphics;
        private bool combatArtMissing;

        private void CombatUiLog(string message)
        {
            try { File.AppendAllText(Path.Combine(runtime.LogDirectory, "combat.txt"), message + "\n"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void PlayCombatMidi(int action) => PlayNativeCue(action);
        private void StopCombatAudio() => sessionAudio?.StopNativeCue();
        private void DisposeCombatAudio()
        {
            if (runtime != null)
            {
                Play.Combat.SoundCue = null;
                Play.Combat.AudioHook = null;
                Play.AudioHook = null;
                Play.Puzzle.AudioHook = null;
                Play.NativeAudioCue = null;
            }
            sessionAudio?.Stop();
        }

        private void LeaveCombatToTitle()
        {
            StopCombatAudio();
            if (runtime != null) { Play.CancelExplorationReload(false); Combat.Reset(); }
            ClearSelection();
            inventoryOpen = mapOpen = false;
            pauseOpen = false;
            title = true;
            sessionAudio?.Stop();
            ResetAudioObservation();
        }

        private void RetryCombat()
        {
            LeaveCombatToTitle();
            if (runtime.Checkpoints.Exists) ContinueGame();
        }

        private static bool CombatMouse(out Vector2 native)
        {
            // Same normal-room matrix and fit used by OnGUI.
            const float panelWidth = PlayPanelWidth, panelHeight = PlayPanelHeight, roomSize = Orphan3Compositor.PcRoomSize;
            float scale = Mathf.Min(Screen.width / panelWidth, Screen.height / panelHeight);
            float artScale = Orphan3Compositor.FitScale(roomSize, roomSize);
            Vector2 mouse = new Vector2(PCGamepadInput.MousePosition.x, Screen.height - PCGamepadInput.MousePosition.y);
            mouse -= new Vector2((Screen.width - panelWidth * scale) / 2, (Screen.height - panelHeight * scale) / 2);
            mouse /= scale;
            mouse -= new Vector2(PlayRoomX, PlayRoomY);
            mouse -= new Vector2((roomSize - 360 * artScale) / 2, (roomSize - 320 * artScale) / 2);
            native = mouse / artScale;
            return native.x >= 0 && native.x < 360 && native.y >= 0 && native.y < 320;
        }

        private void UpdateCombat(PCKeyboardInput keys)
        {
            if (!Play.BeginEncounterIfNeeded()) return;
            PullSequence();
            if (narrative >= 0 || HasMessage) return;
            if (Combat.Dead)
            {
                if (keys.Confirm || keys.Continue) RetryCombat();
                else if (keys.Escape) LeaveCombatToTitle();
                return;
            }
            if (keys.EquipOrUse || keys.WeaponTrigger) Combat.CycleWeapon();
            else if (keys.Reload) Play.ReloadEquipped();
            else if (keys.FirstAid) Combat.Heal();
            else
            {
                bool inside = CombatMouse(out var mouse);
                bool fire = (inside || PCGamepadInput.Active && Combat.Aiming) && PCGamepadInput.MouseDown(0) || (keys.Confirm || keys.Continue) && (inside || Combat.Aiming);
                if (fire)
                {
                    if (PCGamepadInput.Active) PCGamepadInput.ConsumePointer();
                    var pose = CombatArt.GetPose(Combat);
                    if (pose != null)
                    {
                        int point = inside ? pose.Hit(Mathf.FloorToInt(mouse.x), Mathf.FloorToInt(mouse.y)) : -1;
                        Combat.Fire(point, point >= 0 ? pose.Centers[point][0] : mouse.x,
                            point >= 0 ? pose.Centers[point][1] : mouse.y);
                    }
                    else if (Combat.Aiming) Combat.Fire(-1, 180);
                }
            }
            Combat.Tick(Time.unscaledDeltaTime * 1000);
            if (!Combat.Active)
            {
                combatArtMissing = false;
                StopCombatAudio();
                ClearSelection();
                eventView = runtime.State.EventActive;
            }
            PullSequence();
        }

        private void DrawEffect(Orphan3SceneLayer layer, Vector2 origin, float scale)
        {
            if (layer != null) DrawLayer(layer, origin, scale);
        }

        private BorrowedCombatArt borrowedWeakPointArt;

        private void DrawBorrowedWeakPoint(Orphan3CombatGraphics.Pose pose, Vector2 origin, float scale)
        {
            if (!TrilogyPreferences.Combat(2) || Combat.Aiming || pose.Centers.Length == 0 || Event.current.type != EventType.Repaint) return;
            if (borrowedWeakPointArt == null)
            {
                borrowedWeakPointArt = new BorrowedCombatArt();
                borrowedWeakPointArt.LoadMarkers(runtime.DataRoot);
            }
            int point = Combat.EnhancedMarkerPoint % pose.Centers.Length;
            var texture = borrowedWeakPointArt.Marker(point, Combat.EncounterClock % 1500f);
            if (texture == null) return;
            int[] center = pose.Centers[point];
            // Use the original visible marker footprint; cap to the native target size.
            float fit = Mathf.Min(1f, pose.Side * 1.5f / Mathf.Max(texture.width, texture.height));
            DrawFittedTexture(texture, CenteredRect(origin + new Vector2(center[0], center[1]) * scale,
                texture.width * scale * fit, texture.height * scale * fit));
        }

        private void DrawCombatScene(Vector2 origin, float scale)
        {
            if (!Combat.Active || Combat.Dead) return;
            var pose = CombatArt.GetPose(Combat);
            combatArtMissing = pose == null;
            if (combatArtMissing) return;
            DrawLayer(pose.Layer, origin, scale);
            if (Combat.Category == 3 && Combat.CurrentPhase == Orphan3CombatController.Phase.Attack)
            {
                int clip = Combat.Slot == 2 ? 0x01000146 : 0x01000145;
                DrawEffect(CombatArt.Effect(0x0100021d, clip, Combat.ClipTime, 180, 170 + pose.VerticalOffset), origin, scale);
            }
            if (Combat.ImpactTime >= 0 && Combat.ImpactPoint >= 0)
            {
                DrawEffect(CombatArt.Effect(0x01000172, 0x010000b0, Combat.ImpactTime, (int)Combat.ImpactX, (int)Combat.ImpactY), origin, scale);
            }
            if (Combat.FlashTime >= 0)
            {
                // Solid full-room damage flash plus the original animated overlay.
                Color previous = GUI.color;
                GUI.color = new Color(.65f, .02f, .02f, .35f * (1 - Combat.FlashTime / 400));
                worldAtmosphere.Draw(new Rect(origin.x, origin.y, 360 * scale, 320 * scale), Texture2D.whiteTexture);
                GUI.color = previous;
                DrawEffect(CombatArt.Effect(0x0100017e, 0x01000038, Combat.FlashTime, 180, 160), origin, scale);
            }
        }

        private void DrawCombatIndicators(Vector2 origin, float scale)
        {
            if (!Combat.Active || Combat.Dead || combatArtMissing) return;
            var pose = CombatArt.GetPose(Combat);
            if (pose == null) return;
            if (narrative >= 0 || HasMessage || Combat.CurrentPhase == Orphan3CombatController.Phase.Entry || Combat.CurrentPhase == Orphan3CombatController.Phase.Defeat) return;
            DrawBorrowedWeakPoint(pose, origin, scale);
            bool inside = CombatMouse(out var mouse);
            int hoveredPoint = inside ? pose.Hit(Mathf.FloorToInt(mouse.x), Mathf.FloorToInt(mouse.y)) : -1;
            if (Combat.Aiming)
            {
                int[] p = pose.Centers[Combat.AimPoint];
                if (CriticalTimingVisual.Draw(origin + new Vector2(p[0], p[1]) * scale, scale, Combat.VisualAimProgress, .75f, Combat.Aligned)) return;
                float y = origin.y + p[1] * scale;
                Color color = Combat.Aligned ? new Color(.3f, 1f, .4f) : new Color(1f, .25f, .2f);
                int separation = Mathf.RoundToInt(Combat.Separation);
                DrawEffect(CombatArt.Effect(0x0100017d, 0x01000035, Combat.ClipTime, p[0] - separation, p[1], true), origin, scale);
                DrawEffect(CombatArt.Effect(0x0100017d, 0x01000035, Combat.ClipTime, p[0] + separation, p[1], true), origin, scale);
                // High-contrast PC reticles also make the alignment window visible
                // when the native atlas has unusual transparent or multipart frames.
                DrawCombatCrosshair(new Vector2(origin.x + (p[0] - separation) * scale, y), 8, color);
                DrawCombatCrosshair(new Vector2(origin.x + (p[0] + separation) * scale, y), 8, color);
            }
            else
            {
                if (showCombatHitboxes) for (int i = 0; i < pose.Centers.Length; i++)
                {
                    var point = pose.Centers[i];
                    float side = pose.Side * scale;
                    var rect = new Rect(origin.x + point[0] * scale - side / 2, origin.y + point[1] * scale - side / 2, side, side);
                    Color color = i == hoveredPoint ? new Color(1f,.25f,.2f,.95f) : new Color(.9f,.75f,.52f,.6f);
                    DrawCombatBox(rect, color);
                }
                if (inside) { DrawCombatCrosshair(origin + mouse * scale, 5, hoveredPoint >= 0 ? Color.red : Color.white); PCGamepadInput.NativePointerDrawn(); }
            }
        }

        private static void DrawCombatBox(Rect r, Color color)
        {
            Fill(new Rect(r.x, r.y, r.width, 1), color);
            Fill(new Rect(r.x, r.yMax - 1, r.width, 1), color);
            Fill(new Rect(r.x, r.y, 1, r.height), color);
            Fill(new Rect(r.xMax - 1, r.y, 1, r.height), color);
        }

        private static void DrawCombatCrosshair(Vector2 p, float radius, Color color)
        {
            Fill(new Rect(p.x - radius, p.y - .5f, radius * 2, 1), color);
            Fill(new Rect(p.x - .5f, p.y - radius, 1, radius * 2), color);
        }

        private void DrawCombatInterface(float w, float h)
        {
            if (Combat.Dead)
            {
                DrawTiledPanel(new Rect(8, h - 94, w - 16, 86));
                GUI.Label(new Rect(8 + DialogueTextInset,h-88,w-DialogueTextInset-28,42), runtime.Localization.Resolve(479), PanelText(12));
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && runtime.Checkpoints.Exists;
                if (PanelButton(new Rect(8+DialogueTextInset,h-39,90,24),runtime.Localization.Resolve(478))) RetryCombat();
                GUI.enabled = enabled;
                if (PanelButton(new Rect(w-120,h-39,106,24),runtime.Localization.Resolve(441))) LeaveCombatToTitle();
                return;
            }
            if (!Combat.Active)
            {
                GUI.Label(new Rect(12,h-52,w-24,40), showLiveDiagnostics ? "Preparing encounter. See combat.txt / F8." : "", new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=11});
                return;
            }
            if (combatArtMissing)
            {
                Fill(new Rect(8,h-70,w-16,62),new Color(.13f,.12f,.10f,.95f));
                GUI.Label(new Rect(14,h-66,w-28,56), showLiveDiagnostics ? "Enemy artwork unavailable. See combat.txt / F8." : "Enemy artwork unavailable.",new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=11});
                return;
            }
            string instruction = Combat.Aiming ? (Combat.Aligned ? "NOW — click again!" : (CriticalTimingVisual.Mode == 1 ? "Click in the colored sector" : CriticalTimingVisual.Mode == 2 ? "Click when the circles overlap" : "Click when the crosshairs meet")) :
                Combat.Reloading ? "Reloading…" : Combat.CurrentPhase == Orphan3CombatController.Phase.Defeat ? "Enemy defeated" : "Aim at a weak point and click when the cursor turns red";
            Fill(new Rect(0,0,w,22),new Color(0,0,0,.78f));
            GUI.Label(new Rect(8,2,w-16,20), instruction, new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=11});
            if (showLiveDiagnostics && !string.IsNullOrEmpty(Combat.Feedback))
                GUI.Label(new Rect(6,h-22,w-12,20), Combat.Feedback, new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=11});
            CombatDebugOverlay.Draw(2, new Rect(6, h - 68, 216, 44), Combat.LastAttackDebug);
        }

    }
}
