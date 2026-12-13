using System;
using System.Collections.Generic;
using System.IO;

namespace SilentHillPort.Orphan3
{
    // One native-style draw command for each serialized animation part.
    // Scene/camera origin is supplied by the presentation layer, not baked into the art.
    public sealed class Orphan3DrawPart
    {
        public int Frame, SourceX, SourceY, SourceWidth, SourceHeight;
        public int RawTransform, Transform, X, Y, Width, Height;
    }

    public static class Orphan3Compositor
    {
        public const int ReferenceWidth = 360, ReferenceHeight = 320;
        public const int PcRoomSize = 256;

        // Native art coordinates stay unchanged. Fit the full scene into the PC room square.
        public static float FitScale(float width, float height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            return Math.Min(width / ReferenceWidth, height / ReferenceHeight);
        }
        // Source-over on the opaque black native scene surface.
        public static byte BlendChannel(byte source, byte destination, byte alpha)
        {
            return (byte)((source * alpha + destination * (255 - alpha) + 127) / 255);
        }

        // c.<clinit>()V, 0–40. This is NOT the order of MIDP's constants.
        private static readonly int[] NativeToMidp = {0, 6, 3, 5, 2, 7, 1, 7};

        public static int MapTransform(int raw)
        {
            if (raw < 0 || raw >= NativeToMidp.Length)
                throw new InvalidDataException("Invalid native transform " + raw);
            return NativeToMidp[raw];
        }

        public static List<Orphan3DrawPart> Compose(Orphan3SceneLayer layer, Orphan3Sprite sprite,
            Orphan3Animation animation, int group, bool transforms)
        {
            if (group < 0 || group >= animation.Groups.Length)
                throw new InvalidDataException("Animation group outside range: " + group);
            var commands = new List<Orphan3DrawPart>();
            int partIndex = 0;
            foreach (int[] part in animation.Groups[group].Frames)
            {
                int frame = part[0];
                if (frame < 0 || frame >= sprite.Frames.Length)
                    throw new InvalidDataException($"Group {group}, part {partIndex}: frame {frame} outside descriptor {layer.Descriptor:x8} ({sprite.Frames.Length} frames), animation {layer.Animation:x8}.");
                int[] logical = sprite.Frames[frame];
                int[] crop = sprite.Rectangles[logical[0]];
                int transform = transforms ? MapTransform(logical[1]) : 0;
                commands.Add(new Orphan3DrawPart
                {
                    Frame = frame, SourceX = crop[0], SourceY = crop[1],
                    SourceWidth = crop[2], SourceHeight = crop[3],
                    RawTransform = logical[1], Transform = transform,
                    // l.a(ILc;III)V subtracts the stored signed shorts.
                    X = layer.X - part[1], Y = layer.Y - part[2],
                    Width = transform >= 4 ? crop[3] : crop[2],
                    Height = transform >= 4 ? crop[2] : crop[3]
                });
                partIndex++;
            }
            return commands;
        }

        public static void ValidateCrop(Orphan3DrawPart part, int width, int height)
        {
            if (part.SourceX < 0 || part.SourceY < 0 || part.SourceWidth < 0 || part.SourceHeight < 0 ||
                part.SourceX > width - part.SourceWidth || part.SourceY > height - part.SourceHeight)
                throw new InvalidDataException($"Frame {part.Frame}: crop {part.SourceX},{part.SourceY},{part.SourceWidth},{part.SourceHeight} outside atlas {width}x{height}.");
        }

        // MIDP drawRegion, coordinates in top-left pixel space.
        public static void TransformPixel(int transform, int width, int height, int x, int y, out int dx, out int dy)
        {
            dx = x;
            dy = y;
            switch (transform)
            {
                case 0: break;
                case 1: dy = height - 1 - y; break;
                case 2: dx = width - 1 - x; break;
                case 3: dx = width - 1 - x; dy = height - 1 - y; break;
                case 4: dx = y; dy = x; break;
                case 5: dx = height - 1 - y; dy = x; break;
                case 6: dx = y; dy = width - 1 - x; break;
                case 7: dx = height - 1 - y; dy = width - 1 - x; break;
                default: throw new InvalidDataException("Invalid MIDP transform " + transform);
            }
        }

        public static int[] PngSize(byte[] data)
        {
            var input = new Orphan3Binary(data);
            if (input.U32() != 0x89504e47 || input.U32() != 0x0d0a1a0a ||
                input.U32() != 13 || input.U32() != 0x49484452)
                throw new InvalidDataException("Missing PNG IHDR.");
            int width = input.Length32(), height = input.Length32();
            if (width <= 0 || height <= 0) throw new InvalidDataException("Invalid PNG dimensions.");
            return new[] {width, height};
        }
    }
}
