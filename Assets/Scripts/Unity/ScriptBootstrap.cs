using System.IO;
using UnityEngine;
using SilentHillPort.Core;
namespace SilentHillPort.Unity
{
    public sealed partial class ScriptBootstrap : MonoBehaviour
    {
        [SerializeField] string gameDataFolder = "GameData";
        [SerializeField] string language = "en";
        [Header("Cursor offsets (room pixels)")]
        [Tooltip("Visual offset from centered cursor. Positive X = right, positive Y = down.")]
        public Vector2 idleCursorOffset = Vector2.zero;
        public Vector2 pointCursorOffset = Vector2.zero;
        public Vector2 crosshairCursorOffset = Vector2.zero;
        public Vector2 backCursorOffset = Vector2.zero;
        public Vector2 forwardCursorOffset = Vector2.zero;
        public Vector2 forwardLeftCursorOffset = Vector2.zero;
        public Vector2 forwardRightCursorOffset = Vector2.zero;
        [Header("Orphan 1 puzzle cursor offsets (room pixels)")]
        [Tooltip("Offset from centered chalk icon. Positive X = right, positive Y = down. Default puts the lower-left tip near the pointer.")]
        public Vector2 blackboardChalkCursorOffset = new Vector2(6f, -5.5f);
        [Header("Orphan 2 puzzle cursor offsets (room pixels)")]
        public Vector2 crayonCursorOffset = Vector2.zero;

        // Normalized top-left image coordinates, fitted to the native inspection bounds.
        internal static readonly Rect DefaultOpenSafeSource = new Rect(.56f, .12f, .185f, .185f);
        [Header("Orphan 1 open safe close-up")]
        [Tooltip("Crop of the solved safe background: X/Y = top-left position, W/H = visible image fraction (0–1). Smaller W/H zooms in. Adjust live during Play Mode; copy the values back after stopping to keep them.")]
        public Rect openSafeSource = DefaultOpenSafeSource;
        public LocalizationDatabase Localization { get; private set; }
        public ScriptDatabase Database { get; private set; }
        private GameObject session;
        private string error;
        private bool selecting = true;
        private int selectionIndex;
        private bool keyboardSelection;

        private void OnEnable()
        {
            MigrateOrphan3CursorOffsets();
            if (selecting)
            {
                PCGamepadInput.RestoreSystemCursor();
                ResourceResolver.GraphicsOverridesEnabled = true;
            }
            RefreshInstallations();
            OverrideConfigurationInitializer.InitializeInstalled(GameDataRoot, Debug.Log, Debug.LogWarning);
            InitializeLauncherAudio();
            LauncherHook("ui.launch");
            LauncherHook("ui.selector.open");
        }

        private void OnDisable()
        {
            PCGamepadInput.RestoreSystemCursor();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && selecting) PCGamepadInput.RestoreSystemCursor();
            if (focused && selecting && !importOpen && !modManagerOpen)
                RefreshInstallations();
        }

        private void Update()
        {
            if (!selecting) return;
            PCGamepadInput.Sample(PadContext.Menu, importOpen ? "import" : generalOptionsOpen ? "general:" + generalPage : modManagerOpen ? "mods" : "launcher");
            if (importOpen)
            {
                UpdateImporter();
                return;
            }
            var keys = PCKeyboardInput.Read();
            if (PCGamepadInput.MenuPressed && !modManagerOpen) { if (generalOptionsOpen) GeneralBack(); else OpenGeneralOptions(); return; }
            if (generalOptionsOpen)
            {
                HandleGeneralOptionsInput(keys);
                return;
            }
            if (modManagerOpen)
            {
                HandleModManagerInput(keys);
                return;
            }
            if (keys.Direction >= 0)
            {
                int delta = keys.Direction == 0 || keys.Direction == 3 ? -1 : 1;
                MoveSelection(delta);
                keyboardSelection = true;
            }
            else if (keys.Home || keys.End)
            {
                selectionIndex = keys.Home ? 0 : SelectionCount - 1;
                if (!SelectionEnabled(selectionIndex)) MoveSelection(1);
                keyboardSelection = true;
            }
            else if (keys.Confirm || keys.Continue)
                ActivateSelection(selectionIndex);
        }

        private bool SelectionButton(Rect rect, string label, int index)
        {
            Color old = GUI.color;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && SelectionEnabled(index);
            if (GUI.enabled && !PCGamepadInput.Active && keyboardSelection && selectionIndex == index)
                GUI.color = new Color(1f, 0.72f, 0.38f, 1f);
            ObserveLauncherHover(rect, index);
            bool clicked = LauncherButton(rect, label);
            GUI.color = old;
            GUI.enabled = enabled;
            return clicked;
        }

        public void ReturnToSelection()
        {
            if (session != null)
            {
                session.SetActive(false);
                Destroy(session);
                session = null;
            }
            selecting = true;
            ResourceResolver.GraphicsOverridesEnabled = true;
            PCGamepadInput.RestoreSystemCursor();
            RefreshInstallations();
            InitializeLauncherAudio();
            LauncherHook("ui.selector.open");
        }

        private void OnGUI()
        {
            if (!selecting) return;
            if (!PCGamepadInput.BeginGUI()) return;
            try { DrawInputGUI(); } finally { PCGamepadInput.EndGUI(); }
        }

        private void DrawInputGUI()
        {
            if (!selecting)
                return;
            // The importer owns text entry and its keyboard events. The other
            // selection screens use the shared contextual keyboard router.
            if (importOpen)
            {
                DrawImporter();
                return;
            }
            if (generalOptionsOpen)
            {
                if (Event.current.isKey && generalPage != 4 && generalPage != 5) Event.current.Use();
                DrawGeneralOptions();
                return;
            }
            if (Event.current.isKey) Event.current.Use();
            if (modManagerOpen)
            {
                DrawModManager();
                return;
            }
            DrawGameSelection();
        }

        private void Launch(bool sequel)
        {
            try
            {
                string root = GameDataRoot;
                OriginalGame title = sequel ? OriginalGame.Orphan2 : OriginalGame.Orphan;
                if (!OriginalGameAvailability.CanLaunch(root, title))
                {
                    RefreshInstallations();
                    error = "Original game data is missing or incomplete. Import its JAR first.";
                    return;
                }
                // Re-read saved configuration at every launch, before any loader
                // snapshots the resource roots or audio maps.
                CreateModCatalog().Apply();
                ControllerPromptAssets.Configure(GameDataRoot);
                AtmosphereOptions.Reload();
                ResourceResolver.GraphicsOverridesEnabled = TrilogyPreferences.Graphics(sequel ? 1 : 0);
                var profile = GameRuntimeBase.Create(root, sequel);
                Database = ScriptAudit.LoadAndExport(root, profile);
                Localization = LocalizationDatabase.LoadAndExport(
                    root, PlayerPrefs.GetString(profile.PreferencePrefix + "Language", language), profile,
                    Path.Combine(Application.streamingAssetsPath, "DefaultOverrides"));
                Localization.PCKeyFormatter = PCKeyBindings.Format;
                Localization.UseGamepadOverrides = () => PCGamepadInput.Active;
                if (!sequel)
                {
                    Debug.Log(BootstrapProbe.Run(root, Database));
                    Debug.Log(SchedulerProbe.Run(root, Database, Localization));
                }
                else if (Localization.Entries.Length != 434)
                    throw new InvalidDataException("Expected 434 sequel localization entries.");
                var rooms = RoomDatabase.Load(root, Database, profile);
                session = new GameObject("Silent Hill session");
                session.transform.SetParent(transform, false);
                session.AddComponent<RoomPreview>().Initialize(root, rooms, Database, Localization, profile);
                selecting = false;
                error = null;
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex, this);
                ReturnToSelection();
                error = "Unable to load game. See Unity Console and GameData/log.";
            }
        }
    }
}
