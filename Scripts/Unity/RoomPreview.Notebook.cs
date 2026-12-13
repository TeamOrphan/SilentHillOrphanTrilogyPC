using System;
using System.IO;
using UnityEngine;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private Texture2D[] notebookTiles;
        private NotebookFrame borrowedNotebook;

        private void LoadBorrowedNotebook()
        {
            if (!TrilogyPreferences.Notebook) return;
            Texture2D atlas = null;
            try
            {
                const string descriptor = "sh3/volumes/01/010001b7.bin";
                const string png = "sh3/volumes/02/020000b4.png";
                if (!File.Exists(Path.Combine(resourceRoot, descriptor)) ||
                    !File.Exists(Path.Combine(resourceRoot, png))) return;
                var sprite = Orphan3Sprite.Decode(ReadBorrowedSelectorResource(descriptor));
                if (sprite.PngId != 0x020000b4 || sprite.Frames.Length < 9)
                    throw new InvalidDataException("Invalid SH3 notebook descriptor.");
                atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!atlas.LoadImage(ReadBorrowedSelectorResource(png), false))
                    throw new InvalidDataException("Cannot decode SH3 notebook atlas.");
                notebookTiles = new Texture2D[9];
                for (int i = 0; i < 9; i++)
                    notebookTiles[i] = BorrowedFrame(atlas, sprite, i, !gameRuntime.IsSequel, true);
                borrowedNotebook = new NotebookFrame(i => notebookTiles[i], !gameRuntime.IsSequel);
                if (!borrowedNotebook.Available) throw new InvalidDataException("Invalid notebook tile dimensions.");
                trace?.WriteLine("Optional SH3 dialogue frame loaded; sepia=" + !gameRuntime.IsSequel);
            }
            catch (Exception ex)
            {
                ReleaseBorrowedNotebook();
                trace?.WriteLine("Optional SH3 dialogue frame unavailable: " + ex.Message);
            }
            finally { if (atlas != null) Destroy(atlas); }
        }

        private void ReleaseBorrowedNotebook()
        {
            borrowedNotebook?.Dispose();
            if (notebookTiles != null)
                foreach (var tile in notebookTiles)
                    if (tile != null) Destroy(tile);
            notebookTiles = null;
            borrowedNotebook = null;
        }
    }
}
