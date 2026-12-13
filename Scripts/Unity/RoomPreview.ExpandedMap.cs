using System;
using System.Collections.Generic;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private readonly Dictionary<(Texture2D, string), Texture2D> expandedMaps =
            new Dictionary<(Texture2D, string), Texture2D>();
        private readonly HashSet<(Texture2D, string)> failedExpandedMaps =
            new HashSet<(Texture2D, string)>();
        private Texture2D mapBase, expandedMap;
        private Rect originalMapBounds, expandedMapBounds;
        private float expandedMapScale;
        private Vector2 expandedMapOffset;

        [Header("Orphan 1 open safe close-up")]
        [SerializeField] private Rect openSafeSource = new Rect(0f, 0f, 1f, 1f);

        // Locate the original map layer using the room's decoded active graphics.
        // Only the large square paper layer is replaced; all smaller overlays,
        // including the original compass marker, use the same display projection.
        private void PrepareExpandedMap(List<RoomObjectState> objects)
        {
            expandedMap = null;
            mapBase = null;
            if (gameRuntime.IsSequel || !ExpandedOrphanMap.Enabled || !ExpandedOrphanMap.Supports(runtime.RoomId)) return;
            if (Event.current.type != EventType.Repaint) return;
            float bestArea = 0f;
            foreach (var item in objects)
            {
                if (item.Definition.Type != 1 || !item.Active || item.Definition.Script == "2l") continue;
                VisitObjectFrames(item, (id, x, y, transform) =>
                {
                    if (id == null || transform != 0 || !images.TryGetValue(ScriptValue.Str(id), out var texture)) return;
                    if (!TryCombatFrameBounds(id, x, y, transform, out var bounds)) return;
                    float ratio = bounds.width / Mathf.Max(1f, bounds.height);
                    if (bounds.width < 100f || bounds.height < 100f || bounds.width > 230f ||
                        bounds.height > 230f || ratio < .8f || ratio > 1.25f) return;
                    float area = bounds.width * bounds.height;
                    if (area <= bestArea) return;
                    bestArea = area;
                    mapBase = texture;
                    originalMapBounds = bounds;
                });
            }
            if (mapBase == null) return;
            var key = (mapBase, runtime.RoomId);
            if (failedExpandedMaps.Contains(key)) return;
            if (!expandedMaps.TryGetValue(key, out expandedMap))
            {
                try
                {
                    expandedMap = ExpandedOrphanMap.Build(mapBase, runtime.RoomId);
                    expandedMaps.Add(key, expandedMap);
                }
                catch (Exception ex)
                {
                    failedExpandedMaps.Add(key);
                    Debug.LogWarning("Expanded map unavailable; using original: " + ex.Message);
                    expandedMap = null;
                    return;
                }
            }
            float extension = originalMapBounds.width * (expandedMap.width - mapBase.width) / mapBase.width;
            float totalWidth = originalMapBounds.width + extension;
            // Fit the expanded paper in the existing viewport without moving the controls.
            expandedMapScale = Mathf.Min(1f, Mathf.Min(248f / totalWidth, 192f / originalMapBounds.height));
            expandedMapBounds = new Rect(128f - totalWidth * expandedMapScale / 2f,
                originalMapBounds.center.y - originalMapBounds.height * expandedMapScale / 2f,
                totalWidth * expandedMapScale, originalMapBounds.height * expandedMapScale);
            expandedMapOffset = expandedMapBounds.position + new Vector2(extension * expandedMapScale, 0f)
                - originalMapBounds.position * expandedMapScale;
        }

        private bool DrawExpandedMapFrame(Texture2D texture, Rect bounds, int transform)
        {
            if (expandedMap == null) return false;
            if (texture == mapBase && transform == 0 && bounds == originalMapBounds)
            {
                GUI.DrawTexture(expandedMapBounds, expandedMap);
                return true;
            }
            // Apply the same transformation to the existing map markers/overlays.
            Rect projected = new Rect(bounds.position * expandedMapScale + expandedMapOffset,
                bounds.size * expandedMapScale);
            GUI.DrawTexture(projected, TransformedRoomImage(texture, transform));
            return true;
        }

        private void ReleaseExpandedMaps()
        {
            foreach (var texture in expandedMaps.Values) Destroy(texture);
            expandedMaps.Clear();
            failedExpandedMaps.Clear();
            expandedMap = mapBase = null;
        }

        private void DrawSolvedSafeCloseup()
        {
            if (gameRuntime.IsSequel || preparingRoom || runtime.RoomId != "safePuzzle" ||
                ScriptValue.Int(runtime.State.Get("var_safePuzzleSolved")) == 0) return;
            var destination = new Rect(64, 85, 128, 86);
            Color previous = GUI.color;
            GUI.color = new Color32(40, 35, 29, 255);
            GUI.DrawTexture(destination, white);
            GUI.color = previous;
            if (images.TryGetValue("he", out var safe))
            {
                // Inspector UVs use bottom-left Unity texture coordinates. Crop to
                // cover the original inspection bounds; note coordinates stay native.
                Rect uv = openSafeSource;
                uv.xMin = Mathf.Clamp01(uv.xMin);
                uv.yMin = Mathf.Clamp01(uv.yMin);
                uv.xMax = Mathf.Clamp01(uv.xMax);
                uv.yMax = Mathf.Clamp01(uv.yMax);
                if (uv.width <= 0f || uv.height <= 0f) uv = new Rect(0, 0, 1, 1);
                float sourceAspect = safe.width * uv.width / (safe.height * uv.height);
                float targetAspect = destination.width / destination.height;
                if (sourceAspect > targetAspect)
                {
                    float width = uv.width * targetAspect / sourceAspect;
                    uv = new Rect(uv.center.x - width / 2f, uv.y, width, uv.height);
                }
                else
                {
                    float height = uv.height * sourceAspect / targetAspect;
                    uv = new Rect(uv.x, uv.center.y - height / 2f, uv.width, height);
                }
                GUI.DrawTextureWithTexCoords(destination, safe, uv);
            }
            else if (images.TryGetValue("hi", out var fallback)) DrawFit(destination, fallback);
            if (images.TryGetValue("k6", out var letter)) DrawFit(new Rect(74, 118, 22, 28), letter);
        }
    }
}
