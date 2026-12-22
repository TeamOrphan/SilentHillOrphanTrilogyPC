using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private readonly Dictionary<string, bool> sequelDocuments = new Dictionary<string, bool>(StringComparer.Ordinal);
        private string crayonGraphic;
        private bool searchedCrayon;

        private string OriginalItemName(string id)
        {
            return lan.ResolveOriginalEnglish(runtime.PreviewItemProperty(id, 1)) ?? "";
        }

        private bool IsSequelDocument(string id)
        {
            if (sequelDocuments.TryGetValue(id, out bool document)) return document;
            string name = OriginalItemName(id).Trim();
            // Explicit semantic categories, independent of the currently selected language or body length.
            // Do not classify maps, puzzles, drawings, keys or other ordinary inventory objects as files.
            document = Regex.IsMatch(name, @"\b(notepad|note\s*pad|notebook|note\s*book|diary|journal|letter|memo|document|report|file|records?|newspaper|article|logbook|log\s*book|book|notes?)\b", RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(name, @"\b(key|lock|crayon|drawing|map|code|blank|empty|tool|padlock)\b", RegexOptions.IgnoreCase);
            if (id.IndexOf("notepad", StringComparison.OrdinalIgnoreCase) >= 0) document = true;
            sequelDocuments[id] = document;
            trace?.WriteLine("SH2 DOCUMENT CLASS " + id + " name=" + name + " document=" + document);
            return document;
        }

        private void ActivatePuzzleExit(RoomObjectState exit)
        {
            if (exit != null)
                runtime.Activate(exit, 32);
            else if (gameRuntime.IsSequel && runtime.RoomId == "lightWaitingRoomDrawing" && runtime.History.Count > 0 && !runtime.Busy)
            {
                // The native navigation owner is preferred; use recorded room history only if absent.
                string previous = runtime.History[runtime.History.Count - 1];
                runtime.History.RemoveAt(runtime.History.Count - 1);
                runtime.Load(previous);
                preparingRoom = true;
                dissolveRemaining = 0;
                entryVisuals = null;
                audioPlayer?.Hook("navigation.lightWaitingRoomDrawing." + previous, "navigation.move");
            }
            focus = target = null;
        }

        private string FindCrayonGraphic()
        {
            if (searchedCrayon) return crayonGraphic;
            searchedCrayon = true;
            // Inventory item descriptors are external original scripts. Read their name and graphic properties
            // on a copy, so a consumed crayon can still be located without altering the live VM.
            var ids = runtime.State.Inventory.Keys.Concat(debugScripts.Scripts.Keys).Distinct();
            foreach (string id in ids)
            {
                if (!debugScripts.Scripts.TryGetValue(id, out var script)) continue;
                if (!script.Entries.ContainsKey(1) || !script.Entries.ContainsKey(4) || !script.Entries.ContainsKey(9)) continue;
                string name = OriginalItemName(id);
                if (name.IndexOf("crayon", StringComparison.OrdinalIgnoreCase) < 0 && id.IndexOf("crayon", StringComparison.OrdinalIgnoreCase) < 0) continue;
                string graphic = runtime.PreviewItemProperty(id, 4);
                if (graphic == null || !images.ContainsKey(graphic)) continue;
                crayonGraphic = graphic;
                trace?.WriteLine("SH2 CRAYON CURSOR " + id + " graphic=" + graphic);
                break;
            }
            return crayonGraphic;
        }

        private bool TryDrawCrayonCursor(Vector2 position, bool dialogue)
        {
            if (!gameRuntime.IsSequel || runtime.RoomId != "puzzleDrawing" || dialogue || inventoryOpen || target != null ||
                !ready || preparingRoom || dissolveRemaining > 0 || !InsideRoom(position) || new Rect(4, 4, 26, 26).Contains(position)) return false;
            // Locate the centered drawing by its rendered bitmap bounds. Tiny puzzle marks and full-screen masks are excluded.
            Rect picture = Rect.zero;
            float area = 0;
            foreach (var item in runtime.Objects)
            {
                if (!item.Active || item.Definition.Type != 1) continue;
                VisitObjectFrames(item, (id, x, y, transform) =>
                {
                    if (!TryCombatFrameBounds(id, x, y, transform, out var bounds)) return;
                    if (bounds.width < SceneWidth * .25f || bounds.width > SceneWidth * .8f ||
                        bounds.height < SceneHeight * .18f || bounds.height > SceneHeight * .75f ||
                        !bounds.Contains(new Vector2(SceneWidth / 2, SceneHeight / 2))) return;
                    if (bounds.width * bounds.height > area)
                    {
                        area = bounds.width * bounds.height;
                        picture = bounds;
                    }
                });
            }
            if (area <= 0 || !picture.Contains(ToRoom(position))) return false;
            string graphic = FindCrayonGraphic();
            if (graphic == null || !images.TryGetValue(graphic, out var texture)) return false;
            PCGamepadInput.RequestSystemCursor(false);
            if (cursorSettings == null) cursorSettings = GetComponentInParent<ScriptBootstrap>();
            Vector2 offset = cursorSettings != null ? cursorSettings.crayonCursorOffset * RoomScale : Vector2.zero;
            Vector2 center = position + offset;
            float w = W(texture) * RoomScale, h = H(texture) * RoomScale;
            GUI.DrawTexture(new Rect(center.x - w / 2, center.y - h / 2, w, h), texture);
            return true;
        }
    }
}
