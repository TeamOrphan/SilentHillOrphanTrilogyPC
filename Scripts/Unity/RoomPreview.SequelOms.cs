using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private const string OmsMenu = "OMS_menu";
        private const string OmsSymbols = "OMS_symbols";
        private const string OmsSelected = "OMS_selected";
        private Rect sequelOmsMenuRect, sequelOmsSymbolsRect;
        // Native positions, relative to the center of the menu image.
        // Order: Eye (top), Item (left), Hand (right).
        private Rect[] sequelOmsHitRects;
        private string sequelOmsLayoutReport = "OMS layout unavailable";
        private readonly HashSet<string> sequelNavigationTags = new HashSet<string>();

        private bool HasSequelOmsArt => images.ContainsKey(OmsMenu) && images.ContainsKey(OmsSymbols);

        private static bool IsOmsGraphic(RoomObjectDefinition item, string id)
        {
            return item.Type == 1 && ScriptValue.Str(item.Graphic) == id;
        }

        private static bool IsOmsGraphic(RoomObjectState item, string id)
        {
            return item.Definition.Type == 1 &&
                (ScriptValue.Str(item.Graphic) == id || IsOmsGraphic(item.Definition, id));
        }

        private Rect OmsRect(string id, Vector2 anchor)
        {
            Texture2D texture = images[id];
            Vector2Int offset = anchors[id];
            return new Rect(anchor.x - offset.x, anchor.y - offset.y, W(texture), H(texture));
        }

        private static Rect OffsetOmsRect(Rect rect, Vector2 offset)
        {
            rect.position += offset;
            return rect;
        }

        private void InitializeSequelOmsLayout()
        {
            if (!HasSequelOmsArt) return;
            // Prefer the authored tutorial's native placements over assumptions
            // about the size of the sequel's triangular selector atlas.
            var control = debugRooms.Rooms.Values
                .Where(room => room.Id == "control" || room.Id == "control2")
                .FirstOrDefault(room => room.Objects.Any(o => IsOmsGraphic(o, OmsMenu)));
            var menu = control?.Objects.FirstOrDefault(o => IsOmsGraphic(o, OmsMenu));
            Vector2 menuAnchor = menu == null ? Vector2.zero : new Vector2(menu.X, menu.Y);
            Rect menuRect = OmsRect(OmsMenu, menuAnchor);
            Vector2 center = menuRect.center;
            sequelOmsMenuRect = OffsetOmsRect(menuRect, -center);
            var symbols = control?.Objects.FirstOrDefault(o => IsOmsGraphic(o, OmsSymbols));
            // When a tutorial has no separate symbol object, align the two
            // artwork images around the menu's visual center.
            sequelOmsSymbolsRect = symbols != null
                ? OffsetOmsRect(OmsRect(OmsSymbols, new Vector2(symbols.X, symbols.Y)), -center)
                : new Rect(-W(images[OmsSymbols]) / 2f, -H(images[OmsSymbols]) / 2f,
                    W(images[OmsSymbols]), H(images[OmsSymbols]));

            var selections = control?.Objects.Where(o => IsOmsGraphic(o, OmsSelected)).ToArray();
            bool authored = selections != null && selections.Length == 3 && images.ContainsKey(OmsSelected);
            if (authored)
            {
                var eye = selections.OrderBy(o => o.Y).First();
                var lower = selections.Where(o => o != eye).OrderBy(o => o.X).ToArray();
                sequelOmsHitRects = new[] { eye, lower[0], lower[1] }.Select(o =>
                    OffsetOmsRect(OmsRect(OmsSelected, new Vector2(o.X, o.Y)), -center)).ToArray();
                // Do not trust a malformed modded tutorial to provide live
                // button positions outside the menu or overlapping hit areas.
                for (int i = 0; i < sequelOmsHitRects.Length; i++)
                {
                    if (!sequelOmsMenuRect.Contains(sequelOmsHitRects[i].center)) authored = false;
                    for (int j = 0; j < i; j++)
                        if (sequelOmsHitRects[i].Overlaps(sequelOmsHitRects[j])) authored = false;
                }
            }
            if (!authored)
            {
                float w = menuRect.width, h = menuRect.height;
                float buttonW = images.TryGetValue(OmsSelected, out var highlight) ? W(highlight) : w * .4f;
                float buttonH = highlight != null ? H(highlight) : h * .4f;
                // Fallback matches the triangular menu shown by the tutorial.
                // Actual authored placements are preferred whenever available.
                sequelOmsHitRects = new[] { new Vector2(0, -h * .26f),
                    new Vector2(-w * .24f, h * .24f), new Vector2(w * .24f, h * .24f) }
                    .Select(c => new Rect(c.x - buttonW / 2f, c.y - buttonH / 2f, buttonW, buttonH)).ToArray();
            }
            sequelOmsLayoutReport = "OMS sheets loaded; layout=" + (authored ? control.Id : "provisional triangle") +
                " menu=" + sequelOmsMenuRect + " symbols=" + sequelOmsSymbolsRect +
                " Eye/Item/Hand=" + string.Join("; ", sequelOmsHitRects.Select(x => x.ToString()));
            trace?.WriteLine(sequelOmsLayoutReport);
        }

        // Tutorial only: paint the native symbol layer over the circles and
        // highlight, even when a property callback hides its standalone object.
        // The tutorial's current menu visibility remains the gate.
        private bool DrawSequelTutorialObjects(IEnumerable<RoomObjectState> objects)
        {
            if (!HasSequelOmsArt || (runtime.RoomId != "control" && runtime.RoomId != "control2"))
                return false;
            var list = objects.ToList();
            RoomObjectState menu = list.FirstOrDefault(o => o.Active && IsOmsGraphic(o, OmsMenu));
            if (menu == null) return false;
            bool menuFrame = false;
            VisitObjectFrames(menu, (id, x, y, t) => { if (ScriptValue.Str(id) == OmsMenu) menuFrame = true; });
            if (!menuFrame) return false;
            RoomObjectState symbols = list.FirstOrDefault(o => IsOmsGraphic(o, OmsSymbols));
            foreach (var item in list)
            {
                if (!IsOmsGraphic(item, OmsSymbols)) DrawEnhancedObject(item);
            }
            if (symbols != null)
            {
                DrawImage(OmsSymbols, symbols.Definition.X, symbols.Definition.Y, symbols.Definition.A);
            }
            else
            {
                // Keep the original logical room projection and the menu's
                // actual current anchor when synthesizing the missing layer.
                VisitObjectFrames(menu, (id, x, y, t) =>
                {
                    if (ScriptValue.Str(id) != OmsMenu) return;
                    Rect nativeMenu = OmsRect(OmsMenu, new Vector2(x, y));
                    Rect nativeSymbols = OffsetOmsRect(sequelOmsSymbolsRect, nativeMenu.center);
                    GUI.DrawTexture(ProjectRoomRect(nativeSymbols), InterfacePalette.TextureFor(images[OmsSymbols]));
                });
            }
            return true;
        }

        private Rect SequelOmsAt(Vector2 center, Rect rect)
        {
            float scale = Mathf.Min(1f, 92f / Mathf.Max(sequelOmsMenuRect.width, sequelOmsMenuRect.height));
            return new Rect(center.x + rect.x * scale, center.y + rect.y * scale,
                rect.width * scale, rect.height * scale);
        }

        private bool DrawSequelOmsSelector(Vector2 center, bool canAct, bool eye, int hand)
        {
            if (!HasSequelOmsArt || sequelOmsHitRects == null) return false;
            // Share the native hit layout with the controller's directional focus.
            Rect At(Rect rect) => SequelOmsAt(center, rect);
            bool[] available = { canAct && eye, canAct && !IsMapView && runtime.State.Inventory.Count > 0,
                canAct && hand != 0 };
            GUI.DrawTexture(At(sequelOmsMenuRect), InterfacePalette.TextureFor(images[OmsMenu]));
            if (images.TryGetValue(OmsSelected, out var highlight))
            {
                for (int i = 0; i < available.Length; i++)
                    if (available[i] && At(sequelOmsHitRects[i]).Contains(PCGamepadInput.Position))
                        GUI.DrawTexture(At(sequelOmsHitRects[i]), highlight);
            }
            GUI.DrawTexture(At(sequelOmsSymbolsRect), InterfacePalette.TextureFor(images[OmsSymbols]));
            if (!images.ContainsKey(OmsSelected))
            {
                for (int i = 0; i < available.Length; i++)
                    if (available[i] && At(sequelOmsHitRects[i]).Contains(PCGamepadInput.Position))
                        DrawControllerSelectorOutline(At(sequelOmsHitRects[i]));
            }

            bool previousEnabled = GUI.enabled;
            try
            {
                for (int i = 0; i < available.Length; i++)
                {
                    GUI.enabled = previousEnabled && available[i];
                    string action = i == 0 ? "Eye" : i == 1 ? "Item" : "Hand";
                    if (!ActionButton(At(sequelOmsHitRects[i]), new GUIContent("", action), GUIStyle.none,
                        i == 1 ? "" : null)) continue;
                    if (i == 0) Act(9);
                    else if (i == 1) OpenInventory();
                    else Act(hand);
                    return true;
                }
            }
            finally { GUI.enabled = previousEnabled; }
            return true;
        }

        private void ReportSequelNavigationTag(RoomObjectState item, string tag, string cursor)
        {
            string key = item.Definition.Script + ":" + tag;
            if (sequelNavigationTags.Add(key))
                trace?.WriteLine("SH2 NAV slot 30 " + key + " -> " + (cursor ?? "unmapped") +
                    " room=" + runtime.RoomId);
        }

        private string AvailableSequelNavigationArt(string cursor)
        {
            if (cursor == null || images.ContainsKey(cursor)) return cursor;
            if (cursor == "cursorUpStairsLeft" || cursor == "cursorDownStairsLeft") return "cursorForwardLeft";
            if (cursor == "cursorUpStairsRight" || cursor == "cursorDownStairsRight") return "cursorForwardRight";
            return cursor;
        }
    }
}
