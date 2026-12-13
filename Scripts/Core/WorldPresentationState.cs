using System;
using System.Collections.Generic;

namespace SilentHillPort.Core
{
    // Orphan 1 has separate room resources for the two worlds, not a global
    // world boolean. These IDs were audited against the original room files,
    // scenario entry scripts and the six red-mark portal scripts.
    public sealed class WorldPresentationState
    {
        public const string Normal = "normal";
        public const string Otherworld = "otherworld";

        private static readonly HashSet<string> NormalRooms = new HashSet<string>(
            ("0 1 2 3 4 5 6 7 8 9 a b c d e f g h i j k l m n o " +
             "1b 1c 1e 1g 1i 1k 1m 1o 1p 1r 1t 1u 1v 1x 1z 21 23 25 27 29 2b 2c " +
             "setup control intro ben_end moon_intro karen_intro ben_backToLight " +
             "moon_backTolight_intro karen_fall_sleep blackboardPuzzle safePuzzle clockPuzzle clockPuzzle2 clockPuzzle3").Split(' '),
            StringComparer.Ordinal);

        private static readonly HashSet<string> OtherworldRooms = new HashSet<string>(
            ("p q r s t u v w x y z 10 11 12 13 14 15 16 17 18 19 1a " +
             "1d 1f 1h 1j 1l 1n 1q 1s 1w 1y 20 22 24 26 28 2a 2d " +
             "ben_evil_intro moon_evil_intro karen_evil_intro moon_end karen_end game_end gatePuzzle children_drawing").Split(' '),
            StringComparer.Ordinal);

        private static readonly HashSet<string> ContextRooms = new HashSet<string>(
            new[] { "floor1", "floor2", "floor_base", "2e" }, StringComparer.Ordinal);

        public string Current { get; private set; } = Normal;
        private bool initialized;

        public static string ClassifyOrphan1(string room)
        {
            if (room == null) return null;
            if (NormalRooms.Contains(room)) return Normal;
            if (OtherworldRooms.Contains(room)) return Otherworld;
            return null;
        }

        public static bool IsContextRoom(string room)
        {
            return room != null && ContextRooms.Contains(room);
        }

        private static string Override(string room, IReadOnlyDictionary<string, string> overrides)
        {
            if (room != null && overrides != null && overrides.TryGetValue(room, out string value) &&
                (value == Normal || value == Otherworld))
                return value;
            return null;
        }

        public void Reset()
        {
            Current = Normal;
            initialized = false;
        }

        public string ResolveOrphan1(string room, IReadOnlyList<string> history,
            IReadOnlyDictionary<string, string> overrides = null)
        {
            string known = Override(room, overrides) ?? ClassifyOrphan1(room);
            if (known != null)
            {
                Current = known;
                initialized = true;
                return Current;
            }

            // A map, interchapter blank screen, or custom unclassified room
            // inherits the active world. On a fresh restore recover it from
            // the most recent classified room in saved navigation history.
            if (!initialized && history != null)
            {
                for (int i = history.Count - 1; i >= 0; i--)
                {
                    known = Override(history[i], overrides) ?? ClassifyOrphan1(history[i]);
                    if (known == null) continue;
                    Current = known;
                    break;
                }
            }
            initialized = true;
            return Current;
        }

        public string ResolveOrphan2(string room, string nativeWorld,
            IReadOnlyDictionary<string, string> overrides = null)
        {
            string mapped = Override(room, overrides);
            if (mapped != null) Current = mapped;
            else if (room == "setup") Current = Normal;
            else if (nativeWorld == "light") Current = Normal;
            else if (nativeWorld == "dark") Current = Otherworld;
            else if (!string.IsNullOrEmpty(nativeWorld) && nativeWorld != "0")
                Current = Otherworld; // Preserve the sequel's existing non-light semantics.
            initialized = true;
            return Current;
        }

        public static string FromOrphan3(int nativeWorld)
        {
            return nativeWorld == 1 ? Normal : Otherworld;
        }
    }
}
