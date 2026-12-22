using System;
using System.IO;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    // PC-only, versioned save. Does not read or write either legacy game's save.
    public sealed class Orphan3CheckpointStore
    {
        private readonly string path;
        public bool Exists => File.Exists(path);
        public Orphan3CheckpointStore(string root)
        {
            path = Path.Combine(root, "saves", "sh3", "checkpoint-v1.bin");
        }

        public void Save(Orphan3GameState state, int[] narratives)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(0x33504853); // SHP3, PC checkpoint schema 1
                    writer.Write(1);
                    Snapshot.Write(writer, state, narratives);
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public Snapshot Load()
        {
            using (var stream = File.OpenRead(path))
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadInt32() != 0x33504853 || reader.ReadInt32() != 1)
                    throw new InvalidDataException("Unsupported Orphan 3 checkpoint.");
                var snapshot = new Snapshot(reader);
                if (stream.Position != stream.Length) throw new InvalidDataException("Trailing checkpoint data.");
                return snapshot;
            }
        }

        public sealed class Snapshot
        {
            private readonly Orphan3GameState saved = new Orphan3GameState();
            public int[] Narratives { get; }
            public int Scenario => saved.Scenario;
            public int Area => saved.Area;
            internal Snapshot(BinaryReader reader)
            {
                saved.Scenario = reader.ReadInt32(); saved.World = reader.ReadInt32(); saved.Layout = reader.ReadInt32();
                saved.Area = reader.ReadInt32(); saved.Facing = reader.ReadInt32(); saved.Event = reader.ReadInt32();
                saved.Health = reader.ReadInt32(); saved.EquippedItem = reader.ReadInt32(); saved.NativeCue = reader.ReadInt32();
                saved.EventActive = reader.ReadBoolean(); saved.PhoneSolved = reader.ReadBoolean();
                saved.PearlSolved = reader.ReadBoolean(); saved.HealthCapped = reader.ReadBoolean();
                foreach (var array in Integers(saved)) for (int i = 0; i < array.Length; i++) array[i] = reader.ReadInt32();
                foreach (var array in Flags(saved)) for (int i = 0; i < array.Length; i++) array[i] = reader.ReadBoolean();
                saved.DoorStates = new int[33][];
                for (int i = 0; i < 33; i++) saved.DoorStates[i] = new[] { reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32() };
                int count = reader.ReadInt32();
                if (count < 0 || count > 128) throw new InvalidDataException("Invalid narrative count.");
                Narratives = new int[count];
                for (int i = 0; i < count; i++) Narratives[i] = reader.ReadInt32();
                Validate(saved, Narratives);
            }

            internal static void Write(BinaryWriter writer, Orphan3GameState s, int[] narratives)
            {
                Validate(s, narratives);
                foreach (int value in new[] { s.Scenario, s.World, s.Layout, s.Area, s.Facing, s.Event, s.Health, s.EquippedItem, s.NativeCue }) writer.Write(value);
                foreach (bool value in new[] { s.EventActive, s.PhoneSolved, s.PearlSolved, s.HealthCapped }) writer.Write(value);
                foreach (var array in Integers(s)) foreach (int value in array) writer.Write(value);
                foreach (var array in Flags(s)) foreach (bool value in array) writer.Write(value);
                foreach (var row in s.DoorStates) foreach (int value in row) writer.Write(value);
                writer.Write(narratives.Length);
                foreach (int value in narratives) writer.Write(value);
            }

            private static int[][] Integers(Orphan3GameState s) => new[] { s.Inventory, s.VincentInventory, s.Counters, s.Loaded, s.VincentTotals, s.VincentLoaded, s.ObjectA, s.ObjectB };
            private static bool[][] Flags(Orphan3GameState s) => new[] { s.ObjectAChanged, s.ObjectBChanged, s.Acquired, s.RuleFlags, s.CompletedEvents };
            private static void Validate(Orphan3GameState s, int[] narratives)
            {
                if (s.Scenario < 1 || s.Scenario > 3 || s.World < 1 || s.World > 2 || s.Layout < 1 || s.Layout > 3 ||
                    s.Area < 26 || s.Area > 56 || s.Facing < 0 || s.Facing > 3 || s.Event < 0 || s.Event >= 26 ||
                    s.Health < 0 || s.Health > s.HealthLimit || !new[] { 118, 111, 120 }.Contains(s.EquippedItem) ||
                    s.Inventory.Concat(s.VincentInventory).Any(i => i < -1 || i >= 145) ||
                    s.DoorStates == null || s.DoorStates.Length != 33 || s.DoorStates.Any(row => row.Length != 3 || row.Any(v => v < 1 || v > 3)) ||
                    s.Counters.Concat(s.VincentTotals).Any(i => i < 0) || s.Loaded.Concat(s.VincentLoaded).Any(i => i < 0) ||
                    narratives.Length > 128 || narratives.Any(i => i < 0 || i > 26))
                    throw new InvalidDataException("Invalid Orphan 3 checkpoint state.");
            }

            public void ValidateLocation(Orphan3ClassTables tables)
            {
                string key = saved.Layout == 1 ? "b" : saved.Layout == 2 ? "c" : "d";
                if (!Orphan3Exploration.TryLocate(tables.Matrix("k." + key + ".[[B"), saved.Area, out _, out _))
                    throw new InvalidDataException("Checkpoint corridor anchor is invalid.");
                if (Narratives.Any(i => i >= tables.Array("GameMidlet.a.[[[I").Length))
                    throw new InvalidDataException("Checkpoint narrative is invalid.");
            }

            public void Apply(Orphan3GameState s, Orphan3ClassTables tables)
            {
                ValidateLocation(tables);
                s.Scenario = saved.Scenario; s.World = saved.World; s.Layout = saved.Layout;
                s.Area = saved.Area; s.Facing = saved.Facing; s.Event = saved.Event;
                s.Health = saved.Health; s.EquippedItem = saved.EquippedItem; s.NativeCue = saved.NativeCue;
                s.EventActive = saved.EventActive; s.PhoneSolved = saved.PhoneSolved;
                s.PearlSolved = saved.PearlSolved; s.HealthCapped = saved.HealthCapped;
                s.ReturnToTitle = false; s.PendingMode = 0; s.BattlePending = -1;
                var source = Integers(saved); var target = Integers(s);
                for (int i = 0; i < source.Length; i++) Array.Copy(source[i], target[i], source[i].Length);
                var sourceFlags = Flags(saved); var targetFlags = Flags(s);
                for (int i = 0; i < sourceFlags.Length; i++) Array.Copy(sourceFlags[i], targetFlags[i], sourceFlags[i].Length);
                s.DoorStates = saved.DoorStates.Select(row => (int[])row.Clone()).ToArray();
            }
        }
    }
}
