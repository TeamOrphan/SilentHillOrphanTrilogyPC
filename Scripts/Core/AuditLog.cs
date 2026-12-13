using System;
using System.IO;
using System.Text;
using System.Globalization;
namespace SilentHillPort.Core
{
    // Shared by future resource decoders. Each subsystem owns its directory.
    public sealed class AuditLog
    {
        public string DirectoryPath { get; }
        public AuditLog(string gameDataRoot, string subsystem, GameRuntimeBase profile = null)
        {
            if (string.IsNullOrEmpty(subsystem) || subsystem == "." || subsystem == ".." || subsystem.IndexOfAny(new[]{'/', '\\'}) >= 0) throw new ArgumentException("Invalid subsystem");
            DirectoryPath = Path.Combine(gameDataRoot, (profile ?? new Orphan1GameRuntime()).LogFolder, subsystem);
            Directory.CreateDirectory(DirectoryPath);
        }
        public void Write(string name, string content) => File.WriteAllText(Path.Combine(DirectoryPath, name), content, new UTF8Encoding(false));
        public static string JsonString(string value)
        {
            if (value == null) return "null";
            var b = new StringBuilder("\"");
            foreach (char c in value) {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32 || char.IsSurrogate(c)) b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}
