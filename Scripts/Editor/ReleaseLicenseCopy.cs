#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SilentHillPort.Editor
{
    // Keep legal notices with desktop builds without copying original game data.
    public sealed class ReleaseLicenseCopy : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (BuildPipeline.GetBuildTargetGroup(report.summary.platform) != BuildTargetGroup.Standalone)
            {
                return;
            }

            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string destination = Path.GetDirectoryName(Path.GetFullPath(report.summary.outputPath));
            try
            {
                foreach (string file in new[] { "LICENSE", "THIRD_PARTY_NOTICES.md", "RELEASE_PACKAGING.md" })
                {
                    CopyFile(Path.Combine(project, file), Path.Combine(destination, file));
                }
                string licenseSource = Path.Combine(project, "Licenses");
                foreach (string file in new[] { "MeltySynth-MIT.txt", "TimGM6mb-GPL-2.0.txt", "TimGM6mb-COPYRIGHT.txt" })
                {
                    if (!File.Exists(Path.Combine(licenseSource, file)))
                    {
                        throw new FileNotFoundException("Required release notice is missing", file);
                    }
                }
                CopyDirectory(licenseSource, Path.Combine(destination, "Licenses"));
            }
            catch (Exception ex)
            {
                throw new BuildFailedException("Unable to copy release notices. Install the 0.3.25 root license files: " + ex.Message);
            }
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
            {
                CopyFile(file, Path.Combine(destination, Path.GetFileName(file)));
            }
            foreach (string child in Directory.GetDirectories(source))
            {
                CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
            }
        }

        private static void CopyFile(string source, string destination)
        {
            if (!File.Exists(source))
            {
                throw new FileNotFoundException("Required release notice is missing", source);
            }
            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(source, destination, true);
        }
    }
}
#endif
