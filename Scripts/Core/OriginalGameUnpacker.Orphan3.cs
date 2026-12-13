using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SilentHillPort.Core
{
    public static partial class OriginalGameUnpacker
    {
        private const string Orphan3BuildHash =
            "F2FD4B811DD63363A1566CA2B34CD176BDF5C533A2A9C0D8C92C858B497250A0";

        private static readonly string[] Orphan3Languages =
        {
            "english", "french", "german", "italian", "portuguese", "spanish"
        };

        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly byte[] MidiSignature = { 77, 84, 104, 100 };

        private static void VerifyOrphan3Build(FileStream jar)
        {
            using var sha = SHA256.Create();
            string hash = BitConverter.ToString(sha.ComputeHash(jar)).Replace("-", "");
            if (!string.Equals(hash, Orphan3BuildHash, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Unsupported Orphan 3 JAR. Select the verified Silent Hill Mobile 3 v1.8.0 build.");
            }

            jar.Position = 0;
        }

        private static int ExpandOrphan3(string stage, Dictionary<string, string> files)
        {
            int slots = ExpandOrphan3Volume("b.mbf", 1, stage, files);
            slots += ExpandOrphan3Volume("p.mbf", 2, stage, files);

            foreach (string language in Orphan3Languages)
            {
                string name = "TRAD_" + language;
                string json = DecodeOrphan3Bank(files["sh3/raw/" + name + ".loc"]);
                string destination = AddFile(stage, "sh3/loc/" + name + ".json", files);
                File.WriteAllText(destination, json, ResourceEncoding);
            }

            return slots;
        }

        private static int ExpandOrphan3Volume(string name, int volume, string stage,
            Dictionary<string, string> files)
        {
            byte[] data = File.ReadAllBytes(files["sh3/raw/" + name]);
            long boundary = ReadOrphan3Integer(data, 4, 4);
            long slotCount = ReadOrphan3Integer(data, 8, 4);
            long payloadStart = boundary + 12;
            if (ReadOrphan3Integer(data, 0, 4) != data.Length - 4 ||
                slotCount > 0x1000000 || boundary != 4 + 8 * slotCount ||
                payloadStart > data.Length ||
                ReadOrphan3Integer(data, (int)payloadStart - 4, 4) != data.Length - payloadStart)
            {
                throw new InvalidDataException("Invalid MBF header in " + name);
            }

            long cursor = payloadStart;
            for (int slot = 0; slot < slotCount; slot++)
            {
                int entry = 12 + 8 * slot;
                long length = ReadOrphan3Integer(data, entry, 4);
                long offset = ReadOrphan3Integer(data, entry + 4, 4);
                if (payloadStart + offset != cursor || length > data.Length - cursor)
                {
                    throw new InvalidDataException($"Invalid MBF span in {name} at slot {slot}.");
                }

                string extension = GetOrphan3Extension(data.AsSpan((int)cursor, (int)length));
                int id = (volume << 24) | slot;
                string destination = AddFile(stage, $"sh3/volumes/{volume:x2}/{id:x8}.{extension}", files);
                using (FileStream output = File.Open(destination, FileMode.CreateNew))
                {
                    output.Write(data, (int)cursor, (int)length);
                }

                cursor += length;
            }

            if (cursor != data.Length)
            {
                throw new InvalidDataException("Extra MBF payload data in " + name);
            }

            return (int)slotCount;
        }

        private static string GetOrphan3Extension(ReadOnlySpan<byte> payload)
        {
            if (payload.IsEmpty)
            {
                return "empty";
            }

            if (payload.StartsWith(PngSignature))
            {
                return "png";
            }

            return payload.StartsWith(MidiSignature) ? "mid" : "bin";
        }

        private static string DecodeOrphan3Bank(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            long indexSize = ReadOrphan3Integer(data, 0, 4);
            long count = ReadOrphan3Integer(data, 4, 4);
            if (count != 620 || indexSize != 1866 || 8 + indexSize > data.Length)
            {
                throw new InvalidDataException("Invalid Orphan 3 language index: " + Path.GetFileName(path));
            }

            int start = 8 + (int)indexSize;
            int position = start;
            var json = new StringBuilder("[\n");
            for (int index = 0; index < count; index++)
            {
                if (index > 0)
                {
                    if (ReadOrphan3Integer(data, 9 + 3 * index, 3) != position - start)
                    {
                        throw new InvalidDataException("Language bank string offset mismatch: " + Path.GetFileName(path));
                    }

                    json.Append(",\n");
                }

                int length = (int)ReadOrphan3Integer(data, position, 2);
                position += 2;
                if (length > data.Length - position)
                {
                    throw new InvalidDataException("Truncated Orphan 3 language string: " + Path.GetFileName(path));
                }

                AppendOrphan3JsonString(json, ResourceEncoding.GetString(data, position, length));
                position += length;
            }

            if (position != data.Length)
            {
                throw new InvalidDataException("Extra Orphan 3 language data: " + Path.GetFileName(path));
            }

            return json.Append("\n]\n").ToString();
        }

        private static void AppendOrphan3JsonString(StringBuilder json, string value)
        {
            json.Append('"');
            foreach (char character in value)
            {
                if (character == '"' || character == '\\')
                {
                    json.Append('\\').Append(character);
                }
                else if (character < ' ')
                {
                    json.Append("\\u").Append(((int)character).ToString("x4"));
                }
                else
                {
                    json.Append(character);
                }
            }

            json.Append('"');
        }

        private static uint ReadOrphan3Integer(byte[] data, int offset, int width)
        {
            if (offset < 0 || offset > data.Length - width)
            {
                throw new InvalidDataException("Truncated Orphan 3 resource header.");
            }

            uint value = 0;
            for (int index = 0; index < width; index++)
            {
                value = (value << 8) | data[offset + index];
            }

            return value;
        }
    }
}
