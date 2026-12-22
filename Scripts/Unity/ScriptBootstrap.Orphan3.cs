using System;
using System.IO;
using UnityEngine;
using SilentHillPort.Core;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class ScriptBootstrap
    {
        [Header("Orphan 3 foundation (diagnostic)")]
        [Tooltip("Reference art extent is 360x320. Smaller values crop the diagnostic view.")]
        [SerializeField] private Vector2 orphan3PreviewSize = new Vector2(360, 320);

        [Header("Orphan 3 cursor offsets (room pixels)")]
        [Tooltip("Idle offset for atlas 0200003e. Positive X = right, positive Y = down. Read live during play.")]
        [UnityEngine.Serialization.FormerlySerializedAs("orphan3Cursor3eOffset")]
        public Vector2 orphan3Cursor3eIdleOffset = Vector2.zero;
        [Tooltip("Pointer offset for atlas 0200003e, including inventory and staircase cursors.")]
        public Vector2 orphan3Cursor3ePointerOffset = Vector2.zero;
        [Tooltip("Idle offset for atlas 0200003a. Positive X = right, positive Y = down. Read live during play.")]
        [UnityEngine.Serialization.FormerlySerializedAs("orphan3Cursor3aOffset")]
        public Vector2 orphan3Cursor3aIdleOffset = Vector2.zero;
        [Tooltip("Pointer offset for atlas 0200003a, including inventory and staircase cursors.")]
        public Vector2 orphan3Cursor3aPointerOffset = Vector2.zero;
        [SerializeField, HideInInspector] private bool orphan3CursorOffsetsMigrated;

        [Header("Orphan 3 puzzle diagnostics")]
        [Tooltip("Optional imported localization entry for the pearl note. -1 uses automatic detection. Read live during play.")]
        public int orphan3PearlClueLocalizationIndex = -1;

        private void OnValidate()
        {
            MigrateOrphan3CursorOffsets();
        }

        private void MigrateOrphan3CursorOffsets()
        {
            if (orphan3CursorOffsetsMigrated) return;
            orphan3Cursor3ePointerOffset = orphan3Cursor3eIdleOffset;
            orphan3Cursor3aPointerOffset = orphan3Cursor3aIdleOffset;
            orphan3CursorOffsetsMigrated = true;
        }

        public Vector2 Orphan3CursorOffset(bool alternate, bool pointer)
        {
            if (alternate)
                return pointer ? orphan3Cursor3aPointerOffset : orphan3Cursor3aIdleOffset;
            return pointer ? orphan3Cursor3ePointerOffset : orphan3Cursor3eIdleOffset;
        }

        private void LaunchOrphan3()
        {
            try
            {
                string root = GameDataRoot;
                if (!OriginalGameAvailability.CanLaunch(root, OriginalGame.Orphan3))
                {
                    RefreshInstallations();
                    error = "Orphan 3 original data is incomplete. Import its verified JAR first.";
                    return;
                }
                CreateModCatalog().Apply();
                ControllerPromptAssets.Configure(GameDataRoot);
                AtmosphereOptions.Reload();
                ResourceResolver.GraphicsOverridesEnabled = TrilogyPreferences.Graphics(2);
                // Never enter the boolean legacy factory or its script/room audits.
                var game = new Orphan3GameRuntime(root, PlayerPrefs.GetString("SilentHillPort.sh3.Language", language));
                game.Localization.PCKeyFormatter = PCKeyBindings.Format;
                game.Localization.UseGamepadOverrides = () => PCGamepadInput.Active;
                Localization = null;
                Database = null;
                session = new GameObject("Silent Hill Orphan 3 session");
                session.transform.SetParent(transform, false);
                session.AddComponent<Orphan3RoomPreview>().Initialize(game, ReturnToSelection, orphan3PreviewSize, this);
                selecting = false;
                error = null;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                try
                {
                    string logs = Path.Combine(GameDataRoot, "log", "sh3", "foundation");
                    Directory.CreateDirectory(logs);
                    File.WriteAllText(Path.Combine(logs, "load_error.txt"), ex.ToString());
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                ReturnToSelection();
                error = "Orphan 3 foundation failed to load: " + ex.Message;
            }
        }
    }
}
