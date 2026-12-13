using System;
using System.Collections.Generic;
using System.IO;
using SilentHillPort.Core;

namespace SilentHillPort.Orphan3
{
    public sealed class Orphan3Sprite
    {
        public int PngId;
        public int[][] Rectangles;
        public int[][] Frames;
        public static Orphan3Sprite Decode(byte[] data)
        {
            var reader = new Orphan3Binary(data);
            var sprite = new Orphan3Sprite { PngId = reader.PackedId() };
            sprite.Rectangles = new int[reader.U8()][];
            for (int i = 0; i < sprite.Rectangles.Length; i++)
                sprite.Rectangles[i] = new[] {reader.U16(), reader.U16(), reader.U16(), reader.U16()};
            sprite.Frames = new int[reader.U8()][];
            for (int i = 0; i < sprite.Frames.Length; i++)
            {
                int rectangle = reader.U8(), transform = reader.U8();
                if (rectangle >= sprite.Rectangles.Length || transform > 7)
                    throw new InvalidDataException("Invalid sprite frame reference.");
                sprite.Frames[i] = new[] {rectangle, transform};
            }
            reader.End();
            return sprite;
        }
    }

    public sealed class Orphan3Animation
    {
        public int Flags, TotalSubframes;
        public int DurationIndexSize => Groups.Length;
        public Group[] Groups;
        public sealed class Group
        {
            public int Duration;
            public int[][] Frames;
        }
        public static Orphan3Animation Decode(byte[] data)
        {
            var reader = new Orphan3Binary(data);
            var animation = new Orphan3Animation { Flags = reader.U8() };
            int count = reader.U8();
            animation.TotalSubframes = reader.U8();
            int decodedSubframes = 0;
            animation.Groups = new Group[count];
            for (int i = 0; i < count; i++)
            {
                var group = new Group { Duration = reader.I16(), Frames = new int[reader.U8()][] };
                decodedSubframes += group.Frames.Length;
                for (int j = 0; j < group.Frames.Length; j++)
                    group.Frames[j] = new[] {reader.U8(), reader.I16(), reader.I16()};
                animation.Groups[i] = group;
            }
            reader.End();
            if (decodedSubframes != animation.TotalSubframes)
                throw new InvalidDataException("Animation subframe count mismatch.");
            return animation;
        }
    }

    public sealed class Orphan3VisualDatabase
    {
        private readonly Orphan3ResourceDatabase resources;
        private readonly Dictionary<int, Orphan3Sprite> sprites = new Dictionary<int, Orphan3Sprite>();
        private readonly Dictionary<int, Orphan3Animation> animations = new Dictionary<int, Orphan3Animation>();
        public Orphan3VisualDatabase(Orphan3ResourceDatabase resources) { this.resources = resources; }
        public Orphan3Sprite Sprite(int id)
        {
            if (!sprites.TryGetValue(id, out var sprite)) sprites.Add(id, sprite = Orphan3Sprite.Decode(resources.Read(id, "bin", ResourceResolver.GraphicsOverridesEnabled)));
            return sprite;
        }
        public Orphan3Animation Animation(int id)
        {
            if (!animations.TryGetValue(id, out var animation)) animations.Add(id, animation = Orphan3Animation.Decode(resources.Read(id, "bin", ResourceResolver.GraphicsOverridesEnabled)));
            return animation;
        }
    }
}
