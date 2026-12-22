using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class ScriptBootstrap
    {
        private readonly Dictionary<string, Texture2D> launcherArt = new Dictionary<string, Texture2D>();
        private readonly GameState launcherSkinState = new GameState();
        private DialogueSkin launcherSkin;

        private void RefreshLauncherSkin()
        {
            ReleaseLauncherSkin();
            if (!installed[0]) return;
            string[] names = { "corner_top_left", "corner_top_right", "corner_bottom_left", "corner_bottom_right",
                "border_top", "border_bottom", "border_left", "border_right" };
            try
            {
                foreach (string name in names)
                {
                    foreach (string folder in new[] { "sh/gfx/transform0", "sh/gfx" })
                    {
                        string path = Path.Combine(GameDataRoot, folder, name + ".png");
                        if (!File.Exists(path)) continue;
                        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (!texture.LoadImage(File.ReadAllBytes(path)))
                        {
                            Destroy(texture);
                            continue;
                        }
                        texture.filterMode = FilterMode.Point;
                        texture.wrapMode = TextureWrapMode.Clamp;
                        launcherArt.Add(name, texture);
                        break;
                    }
                }
                if (launcherArt.ContainsKey("corner_top_right") && launcherArt.ContainsKey("corner_bottom_right") &&
                    launcherArt.ContainsKey("border_right") && launcherArt.ContainsKey("border_top") && launcherArt.ContainsKey("border_bottom"))
                    launcherSkin = new DialogueSkin(launcherArt, t => t.width, t => t.height);
            }
            catch (Exception ex)
            {
                ReleaseLauncherSkin();
                Debug.LogWarning("Launcher UI skin unavailable: " + ex.Message);
            }
        }

        private void ReleaseLauncherSkin()
        {
            launcherSkin = null;
            InterfacePalette.Clear();
            foreach (var texture in launcherArt.Values)
                if (texture != null) Destroy(texture);
            launcherArt.Clear();
        }

        private static void LauncherFill(Rect bounds, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private bool LauncherButton(Rect bounds, string label, GUIStyle source = null)
        {
            bool active = GUI.enabled;
            bool selected = active && (bounds.Contains(PCGamepadInput.Position) || GUI.color.b < .8f);
            // The classic frame uses GUI groups internally; invoke it for
            // every IMGUI event so its control sequence remains stable.
            if (launcherSkin != null)
                launcherSkin.SymmetricFrame(bounds, launcherSkinState, selected);
            if (Event.current.type == EventType.Repaint)
            {
                if (launcherSkin == null)
                {
                    LauncherFill(bounds, InterfacePalette.Tint(new Color32(64, 55, 44, 255)));
                    LauncherFill(new Rect(bounds.x + 2, bounds.y + 2, bounds.width - 4, bounds.height - 4), InterfacePalette.Tint(new Color32(155, 141, 112, 255)));
                    LauncherFill(new Rect(bounds.x + 4, bounds.y + 4, bounds.width - 8, bounds.height - 8),
                        selected ? (Color)new Color32(235, 163, 74, 255) : InterfacePalette.Tint(new Color32(234, 226, 178, 255)));
                }
                if (!active) LauncherFill(bounds, new Color(0.12f, 0.11f, 0.09f, .55f));
            }
            bool clicked = PCGamepadInput.Button(bounds, GUIContent.none, GUIStyle.none);
            if (Event.current.type == EventType.Repaint)
            {
                var buttonStyle = source ?? GUI.skin.button;
                var style = new GUIStyle(GUI.skin.label)
                {
                    alignment = buttonStyle.alignment,
                    fontSize = buttonStyle.fontSize,
                    fontStyle = buttonStyle.fontStyle,
                    clipping = buttonStyle.clipping,
                    padding = new RectOffset(7, 7, 2, 2),
                    richText = false
                };
                Color ink = InterfacePalette.Tint(active ? new Color32(32, 28, 22, 255) : new Color32(209, 203, 184, 255));
                foreach (var state in new[] { style.normal, style.hover, style.active, style.focused,
                    style.onNormal, style.onHover, style.onActive, style.onFocused })
                {
                    state.background = null;
                    state.textColor = ink;
                }
                Color previous = GUI.color;
                GUI.color = Color.white;
                GUI.enabled = true;
                GUI.Label(bounds, label, style);
                GUI.enabled = active;
                GUI.color = previous;
            }
            return clicked;
        }

        private void LauncherPanel(Rect bounds, string title)
        {
            if (launcherSkin != null)
                launcherSkin.SymmetricFrame(bounds, launcherSkinState);
            if (Event.current.type != EventType.Repaint) return;
            if (launcherSkin == null) LauncherFill(bounds, InterfacePalette.Tint(new Color32(64, 55, 44, 255)));
            float inset = launcherSkin != null ? 6 : 2;
            LauncherFill(new Rect(bounds.x + inset, bounds.y + inset, bounds.width - 2 * inset, bounds.height - 2 * inset),
                InterfacePalette.Tint(new Color32(234, 226, 178, 255)));
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(bounds.x + 4, bounds.y + 2, bounds.width - 8, 20), title, style);
        }

        private static void LauncherLabel(Rect bounds, string text, GUIStyle source = null)
        {
            var style = new GUIStyle(source ?? GUI.skin.label);
            foreach (var state in new[] { style.normal, style.hover, style.active, style.focused,
                style.onNormal, style.onHover, style.onActive, style.onFocused })
                state.textColor = Color.black;
            GUI.Label(bounds, text, style);
        }

        private void OnDestroy()
        {
            ReleaseLauncherSkin();
        }
    }
}
