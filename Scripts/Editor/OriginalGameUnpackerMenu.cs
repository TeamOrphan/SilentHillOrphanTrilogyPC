using System;
using System.IO;
using SilentHillPort.Core;
using UnityEditor;
using UnityEngine;

namespace SilentHillPort.Editor
{
    internal static class OriginalGameUnpackerMenu
    {
        [MenuItem("Tools/Silent Hill/Import Orphan JAR")]
        private static void ImportOrphan()
        {
            Import(OriginalGame.Orphan);
        }

        [MenuItem("Tools/Silent Hill/Import Orphan 2 JAR")]
        private static void ImportOrphan2()
        {
            Import(OriginalGame.Orphan2);
        }

        [MenuItem("Tools/Silent Hill/Import Orphan 3 JAR")]
        private static void ImportOrphan3()
        {
            Import(OriginalGame.Orphan3);
        }

        private static void Import(OriginalGame game)
        {
            string jarPath = EditorUtility.OpenFilePanel("Choose the original game JAR", "", "jar");
            if (string.IsNullOrEmpty(jarPath))
            {
                return;
            }

            string gameDataRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "GameData"));
            try
            {
                OriginalGameUnpackResult result = OriginalGameUnpacker.Unpack(jarPath, gameDataRoot, game);
                if (game == OriginalGame.Orphan3)
                {
                    EditorUtility.DisplayDialog("Game import complete",
                        $"Read {result.JarFileCount} JAR files and expanded {result.ChunkResourceCount} MBF slots. " +
                        $"Installed {result.FilesInstalled} files into {Path.Combine(gameDataRoot, "sh3")}.",
                        "OK");
                    return;
                }

                EditorUtility.DisplayDialog("Game import complete",
                    $"Read {result.JarFileCount} JAR files and {result.ChunkResourceCount} resources " +
                    $"from {result.ChunkCount} chunks. Installed {result.FilesInstalled} files into {gameDataRoot}.",
                    "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Game import failed", exception.Message, "OK");
            }
        }
    }
}
