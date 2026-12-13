using System;
using System.IO;
using System.Linq;

namespace SilentHillPort.Core
{
    /// <summary>
    /// Checks the original data tree, not mods or loose overrides. This is a
    /// lightweight installation check; the normal runtime audits still validate
    /// the contents when a game launches.
    /// </summary>
    public static class OriginalGameAvailability
    {
        public static bool IsInstalled(string root, OriginalGame game)
        {
            try
            {
                switch (game)
                {
                    case OriginalGame.Orphan:
                        return HasClassicData(root, "sh", "sh/lan", 112, 533);
                    case OriginalGame.Orphan2:
                        string folder = Directory.Exists(Path.Combine(root, "sh2", "scr"))
                            ? "sh2" : Path.Combine("sh2", "a");
                        return HasClassicData(root, folder, "sh2/lan", 39, 446);
                    case OriginalGame.Orphan3:
                        // The third runtime also requires original class tables and raw locale banks.
                        string third = Path.Combine(root, "sh3");
                        return Nonempty(Path.Combine(third, "raw", "b.mbf")) &&
                            Nonempty(Path.Combine(third, "raw", "p.mbf")) &&
                            new[] { "GameMidlet", "a", "b", "k" }.All(name => Nonempty(Path.Combine(third, "raw", name + ".class"))) &&
                            Directory.Exists(Path.Combine(third, "volumes", "01")) &&
                            Directory.Exists(Path.Combine(third, "volumes", "02")) &&
                            Directory.EnumerateFiles(Path.Combine(third, "volumes", "01")).Count() +
                            Directory.EnumerateFiles(Path.Combine(third, "volumes", "02")).Count() == 1004 &&
                            new[] { "english", "french", "german", "italian", "portuguese", "spanish" }
                                .All(lang => Nonempty(Path.Combine(third, "loc", "TRAD_" + lang + ".json")) &&
                                    Nonempty(Path.Combine(third, "raw", "TRAD_" + lang + ".loc")));
                    default:
                        return false;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static bool CanLaunch(string root, OriginalGame game)
        {
            return IsInstalled(root, game);
        }

        private static bool HasClassicData(string root, string folder, string languages, int rooms, int scripts)
        {
            string gameRoot = Path.Combine(root, folder);
            string roomDir = Path.Combine(gameRoot, "rom");
            string scriptDir = Path.Combine(gameRoot, "scr");
            string graphicsDir = Path.Combine(gameRoot, "gfx", "transform0");
            string languageDir = Path.Combine(root, languages);
            return Nonempty(Path.Combine(roomDir, "setup.bin")) &&
                Nonempty(Path.Combine(scriptDir, "setupScript.bin")) &&
                Directory.EnumerateFiles(roomDir, "*.bin").Count() >= rooms &&
                Directory.EnumerateFiles(scriptDir, "*.bin").Count() >= scripts &&
                Directory.Exists(graphicsDir) && Directory.EnumerateFiles(graphicsDir, "*.png").Any(Nonempty) &&
                Directory.Exists(languageDir) && Directory.EnumerateFiles(languageDir, "*.lan").Any(Nonempty);
        }

        private static bool Nonempty(string path)
        {
            return File.Exists(path) && new FileInfo(path).Length > 0;
        }
    }
}
