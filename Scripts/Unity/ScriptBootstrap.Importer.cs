using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class ScriptBootstrap
    {
        // Keep in sync with the release version in README.md.
        private const string PortVersion = "0.5.5.1";
        private const float LauncherVersionFooter = 32f;
        private const int ModsSelectionIndex = 6;
        private const int GeneralOptionsSelectionIndex = 7;
        private const int RefreshSelectionIndex = 8;
        private const int QuitSelectionIndex = 9;
        private const int SelectionCount = 10;
        private static readonly string[] GameNames =
        {
            "Silent Hill: Orphan", "Silent Hill: Orphan 2", "Silent Hill: Orphan 3"
        };
        private readonly bool[] installed = new bool[3];
        private bool importOpen;
        private OriginalGame importGame;
        private string importPath = "";
        private string browseDirectory;
        private string[] browseFolders = Array.Empty<string>();
        private string[] browseJars = Array.Empty<string>();
        private Vector2 browseScroll;
        private string importMessage;
        private string selectionMessage;
        private Task<OriginalGameUnpackResult> importTask;

        private void RefreshInstallations()
        {
            for (int i = 0; i < installed.Length; i++)
                installed[i] = OriginalGameAvailability.IsInstalled(GameDataRoot, (OriginalGame)i);
            RefreshLauncherSkin();
            if (!SelectionEnabled(selectionIndex)) MoveSelection(1);
        }

        private bool SelectionEnabled(int index)
        {
            if (index < 0 || index >= SelectionCount) return false;
            if (index == 0 || index == 2 || index == 4) return installed[index / 2];
            return true;
        }

        private void MoveSelection(int delta)
        {
            int candidate = selectionIndex;
            while (true)
            {
                candidate += delta;
                if (candidate < 0 || candidate >= SelectionCount) return;
                if (!SelectionEnabled(candidate)) continue;
                selectionIndex = candidate;
                return;
            }
        }

        private void ActivateSelection(int index)
        {
            if (!SelectionEnabled(index))
            {
                LauncherHook("ui.selector.unavailable");
                return;
            }
            if (index == 0 || index == 2 || index == 4)
                LauncherHook("ui.selector.game.SH" + (index / 2 + 1), "ui.select");
            else if (index == 1 || index == 3 || index == 5)
                LauncherHook("ui.import.open", "ui.select");
            else if (index == RefreshSelectionIndex) LauncherHook("ui.selector.refresh", "ui.select");
            else if (index == QuitSelectionIndex) LauncherHook("ui.menu.back", "ui.back");
            selectionIndex = index;
            switch (index)
            {
                case 0: Launch(false); break;
                case 1: OpenImporter(OriginalGame.Orphan); break;
                case 2: Launch(true); break;
                case 3: OpenImporter(OriginalGame.Orphan2); break;
                case 4: LaunchOrphan3(); break;
                case 5: OpenImporter(OriginalGame.Orphan3); break;
                case ModsSelectionIndex: OpenModManager(); break;
                case GeneralOptionsSelectionIndex: OpenGeneralOptions(); break;
                case RefreshSelectionIndex:
                    RefreshInstallations();
                    selectionMessage = "Installation status refreshed.";
                    error = null;
                    break;
                case QuitSelectionIndex: Application.Quit(); break;
            }
        }

        private static Matrix4x4 FrontEndMatrix(float width, float height, float bottomMargin = 0f)
        {
            float availableHeight = Mathf.Max(1f, Screen.height - bottomMargin);
            float scale = Mathf.Min(1.5f, Mathf.Min(Screen.width / width, availableHeight / height));
            float top = Mathf.Min((Screen.height - height * scale) / 2f, availableHeight - height * scale);
            return Matrix4x4.TRS(new Vector3((Screen.width - width * scale) / 2f,
                top, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        }

        private void DrawGameSelection()
        {
            const float width = 620f, height = 370f;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = FrontEndMatrix(width, height, LauncherVersionFooter);
            try
            {
                LauncherPanel(new Rect(0, 0, width, height), "Select Game");
                LauncherLabel(new Rect(18, 25, 584, 22), "Choose a game or import your own original JAR.");
                for (int i = 0; i < GameNames.Length; i++)
                {
                    float y = 55 + i * 69;
                    string title = GameNames[i];
                    if (SelectionButton(new Rect(18, y, 407, 36), title, i * 2))
                        ActivateSelection(i * 2);
                    if (SelectionButton(new Rect(435, y, 167, 36), installed[i] ? "Import JAR Again" : "Import JAR...", i * 2 + 1))
                        ActivateSelection(i * 2 + 1);
                    string status = installed[i] ? "Original data detected" : "Original data missing or incomplete";
                    LauncherLabel(new Rect(22, y + 38, 580, 24), status);
                }
                if (SelectionButton(new Rect(18, 267, 137, 36), "Mods", ModsSelectionIndex)) ActivateSelection(ModsSelectionIndex);
                if (SelectionButton(new Rect(167, 267, 137, 36), "General Options", GeneralOptionsSelectionIndex)) ActivateSelection(GeneralOptionsSelectionIndex);
                if (SelectionButton(new Rect(316, 267, 137, 36), "Refresh Games", RefreshSelectionIndex)) ActivateSelection(RefreshSelectionIndex);
                if (SelectionButton(new Rect(465, 267, 137, 36), "Quit to Desktop", QuitSelectionIndex)) ActivateSelection(QuitSelectionIndex);
                var label = new GUIStyle(GUI.skin.label) { wordWrap = true };
                LauncherLabel(new Rect(18, 309, 584, 54), error ?? selectionMessage ?? "Original files are required, even when mods are installed.", label);
            }
            finally { GUI.matrix = previous; }
            DrawLauncherVersion();
        }

        private static void DrawLauncherVersion()
        {
            if (Event.current.type != EventType.Repaint) return;
            Matrix4x4 previous = GUI.matrix;
            Color oldColor = GUI.color;
            Color oldContentColor = GUI.contentColor;
            try
            {
                // Screen space, independent of the centered launcher panel's scale.
                GUI.matrix = Matrix4x4.identity;
                GUI.color = Color.white;
                GUI.contentColor = Color.white;
                var style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleRight,
                    fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 55f), 12, 16),
                    wordWrap = false,
                    clipping = TextClipping.Clip,
                    padding = new RectOffset(0, 0, 0, 0)
                };
                var content = new GUIContent("Experimental " + PortVersion);
                float width = Mathf.Min(style.CalcSize(content).x + 2f, Mathf.Max(0f, Screen.width - 24f));
                var bounds = new Rect(Screen.width - 12f - width, Screen.height - 26f, width, 20f);
                // A subtle shadow keeps the label readable against the launcher background.
                style.normal.textColor = Color.black;
                GUI.Label(new Rect(bounds.x + 1f, bounds.y + 1f, bounds.width, bounds.height), content, style);
                style.normal.textColor = InterfacePalette.Tint(new Color32(234, 226, 178, 255));
                GUI.Label(bounds, content, style);
            }
            finally
            {
                GUI.matrix = previous;
                GUI.color = oldColor;
                GUI.contentColor = oldContentColor;
            }
        }

        private void OpenImporter(OriginalGame game)
        {
            importGame = game;
            importOpen = true;
            importMessage = null;
            importPath = "";
            string initial = browseDirectory;
            if (string.IsNullOrEmpty(initial) || !Directory.Exists(initial))
                initial = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(initial) || !Directory.Exists(initial))
                initial = Path.GetDirectoryName(GameDataRoot);
            BrowseTo(initial);
        }

        private void BrowseTo(string directory)
        {
            try
            {
                string full = Path.GetFullPath(directory);
                string[] folders = Directory.GetDirectories(full).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
                string[] jars = Directory.GetFiles(full).Where(p => string.Equals(Path.GetExtension(p), ".jar", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
                browseDirectory = full;
                browseFolders = folders;
                browseJars = jars;
                browseScroll = Vector2.zero;
                importMessage = null;
            }
            catch (Exception ex) { importMessage = "Unable to browse: " + ex.Message; }
        }

        private void OpenTypedLocation()
        {
            try
            {
                string path = Path.GetFullPath(importPath.Trim().Trim('"'));
                if (Directory.Exists(path)) BrowseTo(path);
                else if (File.Exists(path))
                {
                    importPath = path;
                    BrowseTo(Path.GetDirectoryName(path));
                }
                else importMessage = "Enter an existing directory or JAR path.";
            }
            catch (Exception ex) { importMessage = "Invalid path: " + ex.Message; }
        }

        private void StartImport()
        {
            if (importTask != null) return;
            try
            {
                string jar = Path.GetFullPath(importPath.Trim().Trim('"'));
                if (!File.Exists(jar) || !string.Equals(Path.GetExtension(jar), ".jar", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Select an existing .jar file.");
                string root = GameDataRoot;
                OriginalGame game = importGame;
                importMessage = "Importing original game data. Please do not close the application.";
                // The supplied unpacker uses only managed I/O; no Unity API calls
                // occur on the worker. Completion and GUI updates run on Update.
                importTask = Task.Run(() => OriginalGameUnpacker.Unpack(jar, root, game));
            }
            catch (Exception ex) { LauncherHook("ui.import.fail"); importMessage = "Import failed: " + ex.Message; }
        }

        private void UpdateImporter()
        {
            if (importTask == null)
            {
                // Do not process remapped gameplay keys while entering a path.
                if (Input.GetKeyDown(KeyCode.Escape) || PCGamepadInput.BackPressed) importOpen = false;
                return;
            }
            if (!importTask.IsCompleted) return;
            try
            {
                OriginalGameUnpackResult result = importTask.GetAwaiter().GetResult();
                RefreshInstallations();
                OverrideConfigurationInitializer.InitializeInstalled(GameDataRoot, Debug.Log, Debug.LogWarning);
                if (result.AudioMapEntriesAdded > 0)
                    Debug.Log("Created override audio map: " + AudioHookRegistry.MapPath(GameDataRoot, (int)importGame));
                launcherAudio?.ReloadMappings();
                selectionMessage = GameNames[(int)importGame] + ": imported " + result.FilesInstalled +
                    " new files, " + result.ChunkResourceCount + " resources/slots.";
                selectionMessage += " Audio map: " + result.AudioMapEntriesAdded + " new hooks.";
                if (!string.IsNullOrEmpty(result.AudioMapWarning)) selectionMessage += " Audio catalog warning: " + result.AudioMapWarning;
                if (!installed[(int)importGame]) selectionMessage += " Installation check still reports incomplete data.";
                if (importGame == OriginalGame.Orphan3) selectionMessage += " Opening preview available when installation is complete.";
                error = null;
                importOpen = false;
                LauncherHook("ui.import.success");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                LauncherHook("ui.import.fail");
                importMessage = "Import failed: " + ex.Message;
                RefreshInstallations();
            }
            finally { importTask = null; }
        }

        private void DrawImporter()
        {
            const float width = 720f, height = 505f;
            Matrix4x4 previous = GUI.matrix;
            bool enabled = GUI.enabled;
            GUI.matrix = FrontEndMatrix(width, height);
            try
            {
                LauncherPanel(new Rect(0, 0, width, height), "Import " + GameNames[(int)importGame]);
                var label = new GUIStyle(GUI.skin.label) { wordWrap = true };
                LauncherLabel(new Rect(18, 28, 684, 38), "Select your original .jar file. Existing files with different contents will not be overwritten.", label);
                GUI.enabled = enabled && importTask == null;
                GUI.SetNextControlName("OriginalJarPath");
                importPath = GUI.TextField(new Rect(18, 73, 542, 28), importPath);
                if (LauncherButton(new Rect(568, 73, 134, 28), "Open Location")) OpenTypedLocation();
                LauncherLabel(new Rect(18, 107, 510, 36), browseDirectory ?? "No directory selected", label);
                if (LauncherButton(new Rect(540, 108, 78, 28), "Up"))
                {
                    if (!string.IsNullOrEmpty(browseDirectory))
                    {
                        DirectoryInfo parent = Directory.GetParent(browseDirectory);
                        if (parent != null) BrowseTo(parent.FullName);
                    }
                }
                if (LauncherButton(new Rect(626, 108, 76, 28), "Refresh") && browseDirectory != null) BrowseTo(browseDirectory);
                // Snapshot these arrays for this IMGUI pass: entering a folder
                // may replace the lists while drawing the old one.
                string[] folders = browseFolders;
                string[] jars = browseJars;
                const float rowHeight = 28f;
                browseScroll = PCGamepadInput.BeginScrollView(new Rect(18, 145, 684, 240), browseScroll,
                    new Rect(0, 0, 660, Mathf.Max(240, (folders.Length + jars.Length) * rowHeight)));
                var rowStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
                int row = 0;
                foreach (string folder in folders)
                {
                    if (LauncherButton(new Rect(0, row++ * rowHeight, 660, 26), "[Folder] " + Path.GetFileName(folder), rowStyle)) BrowseTo(folder);
                }
                foreach (string jar in jars)
                {
                    Color old = GUI.color;
                    if (string.Equals(importPath, jar, StringComparison.Ordinal)) GUI.color = new Color(1f, 0.72f, 0.38f);
                    if (LauncherButton(new Rect(0, row++ * rowHeight, 660, 26), Path.GetFileName(jar), rowStyle)) importPath = jar;
                    GUI.color = old;
                }
                PCGamepadInput.EndScrollView();
                if (folders.Length == 0 && jars.Length == 0)
                    LauncherLabel(new Rect(22, 151, 650, 30), "No folders or JAR files here.");
                GUI.enabled = enabled;
                LauncherLabel(new Rect(18, 392, 684, 65), importMessage ?? "Destination: " + GameDataRoot, label);
                GUI.enabled = enabled && importTask == null;
                if (LauncherButton(new Rect(18, 465, 160, 30), "Back")) importOpen = false;
                if (LauncherButton(new Rect(522, 465, 180, 30), "Import Selected JAR")) StartImport();
            }
            finally { GUI.enabled = enabled; GUI.matrix = previous; }
        }
    }
}
