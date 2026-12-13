using System;

namespace SilentHillPort.Orphan3
{
    /// <summary>Native numeric localization selection; inventory and scene paths differ.</summary>
    public static class Orphan3Descriptions
    {
        public static int SelectRow(int[] row, int chapter)
        {
            if (row == null || row.Length == 0) return -1;
            int index = row.Length == 1 ? 0 : chapter - 1;
            return index >= 0 && index < row.Length ? row[index] : -1;
        }

        public static int SelectScene(int[] row, int[] alternate, int chapter, bool[] fired)
        {
            if (alternate != null && alternate.Length >= 2 && alternate[0] >= 0 &&
                alternate[1] >= 0 && alternate[1] < fired.Length && fired[alternate[1]])
                return alternate[0];
            return SelectRow(row, chapter);
        }

        // LOC 1 is the original unfinished-string sentinel, not a player-facing label.
        public static int NameId(int[] names, int id)
        {
            if (names == null || id < 0 || id >= names.Length) return -1;
            int text = names[id];
            // Event 18 Otherworld desk: the authored name is missing, but its
            // description (148) identifies it. Reuse the localized Desk label.
            if (text > 1 && text < 620) return text;
            if (text == 1)
            {
                // Otherworld sink, shared by events 2, 3, 14 and 21.
                // LOC 518 is the original localized Sink label (objects 22/35).
                if (id == 100) return 518;
                if (id == 132) return 509;
            }
            return -1;
        }

        public static int HandId(int[] responses, int id)
        {
            int text = responses != null && id >= 0 && id < responses.Length ? responses[id] : -1;
            return text > 1 && text < 620 ? text : 507;
        }

        public static int IconGroup(int[] itemIds, int item)
        {
            int index = Array.IndexOf(itemIds, item);
            return index < 0 ? 0 : index;
        }

        public static bool ConsumesTargetedItem(int item, bool hasFuel)
        {
            return item != 107 && (item != 110 || hasFuel);
        }
    }
}
