using System;
using System.Collections.Generic;
using System.IO;

namespace SilentHillPort.Core
{
    // Register future override INI templates here. Initialization never edits
    // existing files, even if they contain no entries or custom exact hooks.
    public static class OverrideConfigurationInitializer
    {
        public static string OverrideRoot(string gameDataRoot)
        {
            return Path.Combine(Directory.GetParent(Path.GetFullPath(gameDataRoot)).FullName, "Overrides");
        }

        private static IEnumerable<(string Path, Func<int> Create)> Templates(string root, int? game)
        {
            string path = game.HasValue ? AudioHookRegistry.MapPath(root, game.Value) : AudioHookRegistry.SharedMapPath(root);
            yield return (path, () => AudioMapFile.CreateMissing(path, AudioHookRegistry.GenericHooks));
            if (game.HasValue)
            {
                string folder = new[] { "sh", "sh2", "sh3" }[game.Value];
                string strings = Path.Combine(OverrideRoot(root), StringOverrides.Relative(folder));
                yield return (strings, () => StringOverrides.CreateMissing(strings));
            }
            string display = Path.Combine(OverrideRoot(root), game.HasValue ? new[] { "sh", "sh2", "sh3" }[game.Value] : "shared", "display", "post_processing.ini");
            yield return (display, () => AtmosphereCatalog.CreateMissing(display, !game.HasValue));
        }

        private static int InitializeScope(string root, int? game, Action<string> log, Action<string> warning)
        {
            int count = 0;
            try
            {
                foreach (var template in Templates(root, game))
                {
                    if (File.Exists(template.Path)) continue;
                    try
                    {
                        int added = template.Create();
                        if (Path.GetFileName(template.Path) == "audio_map.ini") count += added;
                        if (added > 0) log?.Invoke("Created override configuration: " + template.Path);
                    }
                    catch (Exception ex)
                    {
                        warning?.Invoke("Could not initialize " + template.Path + ": " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                warning?.Invoke("Override configuration initialization failed: " + ex.Message);
            }
            return count;
        }

        public static int InitializeTitle(string root, int game, Action<string> log = null, Action<string> warning = null)
        {
            return InitializeScope(root, game, log, warning);
        }

        public static int InitializeShared(string root, Action<string> log = null, Action<string> warning = null)
        {
            return InitializeScope(root, null, log, warning);
        }

        public static int InitializeInstalled(string root, Action<string> log = null, Action<string> warning = null)
        {
            int count = InitializeShared(root, log, warning);
            for (int game = 0; game < 3; game++)
            {
                if (OriginalGameAvailability.IsInstalled(root, (OriginalGame)game))
                    count += InitializeTitle(root, game, log, warning);
                else
                {
                    // String override templates are useful even before importing a title.
                    try { StringOverrides.CreateMissing(Path.Combine(OverrideRoot(root), StringOverrides.Relative(new[] { "sh", "sh2", "sh3" }[game]))); }
                    catch (Exception ex) { warning?.Invoke("Could not initialize string overrides: " + ex.Message); }
                }
            }
            return count;
        }
    }
}
