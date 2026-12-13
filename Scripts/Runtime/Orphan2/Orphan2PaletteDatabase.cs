using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SilentHillPort.Core
{
    public sealed class Orphan2PaletteDatabase : IDisposable
    {
        private readonly Dictionary<string, int[]> offsets = new Dictionary<string, int[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, byte[]> originals = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly Dictionary<(string, int), Texture2D> textures = new Dictionary<(string, int), Texture2D>();
        private readonly byte[] palettes;
        private readonly Action<string> log;
        private static readonly HashSet<string> Environment = new HashSet<string>(StringComparer.Ordinal)
        {
            "ceiling", "floor", "light", "walls", "corridor_ceiling", "corridor_floor",
            "corridor0_frontA", "corridor0_frontB", "corridor0_side", "corridor1_frontA",
            "corridor1_frontB", "corridor1_sideA", "corridor1_sideB", "corridor2_sideA", "corridor2_sideB"
        };
        private static readonly HashSet<string> Objects = new HashSet<string>(StringComparer.Ordinal)
        {
            "deadplant", "desk", "drawer", "paper1", "paper3", "plant", "shelf1", "shelf2", "shelf3",
            "windowlight", "lockerroom_locker_01", "dark_floor", "dark_chair", "dark_chair_blood",
            "dark_wall_front", "karensoffice_body", "corridor_doorblock_close", "corridor_doorblock_side",
            "corridor_doorFrame_close", "corridor_doorFrame_front", "corridor_doorFrame_side",
            "corridor_doorWindow_close", "corridor_doorWindow_front", "corridor_doorWindow_side",
            "corridor_door_close", "corridor_door_front", "corridor_door_side", "corridor_elevator_close",
            "corridor_elevator_side", "corridor_stairsDown_close", "corridor_painting_close",
            "corridor_painting_frame", "corridor_painting_side", "corridor_stairsDown_side",
            "corridor_stairsUp_close", "corridor_stairsUp_side", "corridor_window_close", "corridor_window_front"
        };

        public Orphan2PaletteDatabase(string root, Action<string> log)
        {
            this.log = log;
            // Preserve the existing flattened palette location if present; some
            // JAR extractions retain the nested a/ resource directory.
            string folder = Path.Combine("sh2", "plts");
            if (!File.Exists(Path.Combine(root, folder, "palettes.bin")))
                folder = new Orphan2GameRuntime(root).Relative("plts");
            palettes = File.ReadAllBytes(ResourceResolver.Resolve(root, Path.Combine(folder, "palettes.bin")));
            byte[] table = File.ReadAllBytes(ResourceResolver.Resolve(root, Path.Combine(folder, "palettes.pdt")));
            int position = 2;
            int count = (table[0] << 8) | table[1];
            for (int i = 0; i < count; i++)
            {
                int length = (table[position] << 8) | table[position + 1];
                position += 2;
                string name = Encoding.UTF8.GetString(table, position, length);
                position += length;
                int[] entries = new int[table[position++]];
                for (int j = 0; j < entries.Length; j++)
                {
                    entries[j] = ReadInt(table, position);
                    position += 4;
                    ChunkSize(palettes, entries[j]);
                    if (!IsPalette(palettes, entries[j]))
                        throw new InvalidDataException("Invalid replacement PLTE: " + name);
                }
                offsets.Add(name, entries);
            }
            if (position != table.Length)
                throw new InvalidDataException("Unexpected palette directory length");
            log?.Invoke("PALETTE loaded " + offsets.Count + " graphic entries");
        }

        public void Register(string name, byte[] png)
        {
            if (offsets.ContainsKey(name))
                originals[name] = png;
        }

        public Texture2D Resolve(string name, GameState state, Texture2D fallback)
        {
            int index = Environment.Contains(name) ? ScriptValue.Int(state.Get("sys_palette")) :
                Objects.Contains(name) ? ScriptValue.Int(state.Get("sys_paletteObj")) : 0;
            if (index == 0 || !originals.TryGetValue(name, out var png))
                return fallback;
            var key = (name, index);
            if (textures.TryGetValue(key, out var cached))
                return cached != null ? cached : fallback;
            Texture2D texture = null;
            try
            {
                int[] entries = offsets[name];
                if (index < 1 || index > entries.Length)
                    throw new InvalidDataException("Palette index outside directory");
                int replacement = entries[index - 1];
                int replacementSize = ChunkSize(palettes, replacement);
                for (int p = 8; p < png.Length;)
                {
                    int size = ChunkSize(png, p);
                    if (IsPalette(png, p))
                    {
                        byte[] result = new byte[png.Length - size + replacementSize];
                        Buffer.BlockCopy(png, 0, result, 0, p);
                        Buffer.BlockCopy(palettes, replacement, result, p, replacementSize);
                        Buffer.BlockCopy(png, p + size, result, p + replacementSize, png.Length - p - size);
                        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (!texture.LoadImage(result))
                            throw new InvalidDataException("Unity rejected recolored PNG");
                        texture.filterMode = FilterMode.Point;
                        texture.wrapMode = TextureWrapMode.Clamp;
                        textures[key] = texture;
                        log?.Invoke("PALETTE applied " + name + " index=" + index);
                        return texture;
                    }
                    p += size;
                }
                throw new InvalidDataException("Original PNG has no PLTE");
            }
            catch (Exception exception)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                textures[key] = null;
                log?.Invoke("PALETTE fallback " + name + " index=" + index + ": " + exception.Message);
                return fallback;
            }
        }

        private static int ReadInt(byte[] data, int position)
        {
            return unchecked((int)(((uint)data[position] << 24) | ((uint)data[position + 1] << 16) |
                ((uint)data[position + 2] << 8) | data[position + 3]));
        }

        private static int ChunkSize(byte[] data, int position)
        {
            if (position < 0 || position > data.Length - 12)
                throw new InvalidDataException("Invalid PNG chunk offset");
            int length = ReadInt(data, position);
            if (length < 0 || length > data.Length - position - 12)
                throw new InvalidDataException("Invalid PNG chunk length");
            return length + 12;
        }

        private static bool IsPalette(byte[] data, int position)
        {
            return data[position + 4] == 80 && data[position + 5] == 76 &&
                data[position + 6] == 84 && data[position + 7] == 69;
        }

        public void Dispose()
        {
            foreach (var texture in textures.Values)
                if (texture != null) UnityEngine.Object.Destroy(texture);
            textures.Clear();
            originals.Clear();
        }
    }
}
