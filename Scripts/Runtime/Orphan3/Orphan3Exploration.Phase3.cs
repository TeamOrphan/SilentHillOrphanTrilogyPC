using System;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    public sealed partial class Orphan3Exploration
    {
        // Resolve destination anchors from the actual map and primary door table.
        // Do not mutate the anchor when already facing the intended door.
        private void SetEventLocation(int destination)
        {
            int[][] primary = T.Matrix("k.a.[[S");
            for (int floor = 1; floor <= 3; floor++)
            {
                string key = floor == 1 ? "b" : floor == 2 ? "c" : "d";
                int[][] grid = T.Matrix("k." + key + ".[[B");
                if (!TryLocate(grid, destination, out _, out _)) continue;
                if (floor == S.Layout && Neighbor(grid, S.Area, S.Facing) == destination) return;
                for (int row = 0; row < grid.Length; row++)
                    for (int col = 0; col < grid[row].Length; col++)
                    {
                        int area = grid[row][col];
                        if (area < 26 || area - 26 >= primary.Length) continue;
                        for (int face = 0; face < 4; face++)
                        {
                            if (primary[area - 26][face] < 0 || Neighbor(grid, area, face) != destination) continue;
                            S.Layout = floor; S.Area = area; S.Facing = face;
                            return;
                        }
                    }
            }
        }

        public static string PuzzleAudioName(int mode)
        {
            switch (mode)
            {
                case 1: return "phone";
                case 2: return "paper";
                case 3: return "clock";
                case 4: return "strongbox";
                case 5: return "sand";
                case 6: return "pearl";
                case 7: return "elevator";
                default: return "unknown";
            }
        }

        public void CancelPuzzle()
        {
            S.PendingMode = 0;
            Puzzle.Reset(0);
        }

        public void RejectPuzzleAttempt()
        {
            int mode = S.PendingMode;
            if (mode != 4 && mode != 6) return;
            // Pearl placement is staged in Puzzle.Sockets until success, so
            // cancellation/failure leaves all original inventory items intact.
            Sound("puzzle." + (mode == 4 ? "strongbox" : "pearl") + ".fail", "puzzle.fail");
            CancelPuzzle();
            if (mode == 4)
            {
                S.SetHealth(S.Health - 25);
                Sound("puzzle.strongbox.damage", "combat.player.hurt");
                Log("STRONGBOX FAILED: health=" + S.Health);
            }
            else
            {
                Dispatch(15, 6);
                Log("PEARL SUBMISSION FAILED: staged inventory restored");
            }
        }

        public bool CompletePuzzle()
        {
            int mode = S.PendingMode;
            if (mode < 2 || mode > 6 || Puzzle.Mode != mode || !Puzzle.IsSolved) return false;
            if (mode == 2 && (!InOpeningPictureRoom || !S.HasPictureFragments || S.PictureSolved)) return false;
            if (mode == 6 && (S.Scenario != 3 || S.World != 2 || !Orphan3PuzzleState.PearlOrder.All(S.HasItem))) return false;
            int before = executedRules;
            if (!Dispatch(8, mode) || executedRules == before) return false;
            if (mode == 6)
            {
                foreach (int pearl in Orphan3PuzzleState.PearlOrder) S.RemoveItem(pearl);
                S.PearlSolved = true;
            }
            S.PendingMode = 0;
            Puzzle.Reset(0);
            Sound("puzzle." + PuzzleAudioName(mode) + ".success", "puzzle.success");
            Log("PUZZLE SOLVED: " + mode);
            return true;
        }

        // Native floor menu arrivals (k.k()V, offsets 179–341).
        // These are distinct from the four direct stair connectors.
        internal static int ElevatorArea(int floor)
        {
            switch (floor)
            {
                case 1: return 36;
                case 2: return 49;
                case 3: return 55;
                default: return -1;
            }
        }

        public bool SelectFloor(int floor)
        {
            int area = ElevatorArea(floor);
            if (S.PendingMode != 7 || S.EventActive || area < 0) return false;
            int originFloor = S.Layout;
            Sound("elevator.floor.select." + floor, "elevator.floor.select");
            CancelPuzzle();
            if (floor == originFloor)
            {
                Log("ELEVATOR SAME FLOOR " + floor);
                return true;
            }
            Sound("elevator.travel");
            ChangeFloor(floor, area, 0, $"ELEVATOR {originFloor}->{floor}");
            return true;
        }

        private void BeginNextChapter()
        {
            int chapter = S.Scenario + 1;
            Sound("story.chapter.exit." + S.Scenario, "story.chapter.exit");
            if (chapter == 2)
            {
                Array.Copy(S.Inventory, S.VincentInventory, 40);
                Array.Copy(S.Counters, S.VincentTotals, 3);
                Array.Copy(S.Loaded, S.VincentLoaded, 3);
                for (int i = 0; i < S.Inventory.Length; i++) S.Inventory[i] = -1;
                Array.Clear(S.Counters, 0, 3);
                Array.Clear(S.Loaded, 0, 3);
                foreach (int item in new[] { 121, 118, 111, 72 }) S.AddItem(item);
                S.Counters[1] = S.Loaded[1] = 5;
                S.EquippedItem = 111;
                S.World = 2;
                S.Area = 40; S.Facing = 3; S.Event = 10;
                S.HealthCapped = false;
            }
            else if (chapter == 3)
            {
                Array.Copy(S.VincentInventory, S.Inventory, 40);
                Array.Copy(S.VincentTotals, S.Counters, 3);
                Array.Copy(S.VincentLoaded, S.Loaded, 3);
                S.RemoveItem(110);
                S.RemoveItem(113);
                S.EquippedItem = S.HasItem(120) ? 120 : S.HasItem(111) ? 111 : 118;
                int pool = S.EquippedItem == 120 ? 2 : S.EquippedItem == 111 ? 1 : 0;
                if (pool > 0) S.Loaded[pool] = Math.Min(S.Counters[pool], pool == 1 ? 15 : 5);
                S.Area = 37; S.Facing = 2; S.Event = 7;
                S.HealthCapped = !S.RuleFlags[46];
            }
            else throw new InvalidOperationException("Unexpected chapter handoff.");
            S.Scenario = chapter;
            S.Layout = 1;
            S.EventActive = true;
            S.SetHealth(100);
            S.BattlePending = -1;
            Array.Clear(S.CompletedEvents, 0, S.CompletedEvents.Length);
            S.DoorStates = T.Matrix("a.b.[[B");
            CancelPuzzle();
            // Acquisition and scenery state are retained, as distinct native arrays.
            Sound("story.chapter.enter." + chapter, "story.chapter.enter");
            Log("CHAPTER HANDOFF " + chapter);
        }

        public bool SaveCheckpoint(bool automatic = false)
        {
            if (S.PendingMode != 0 || S.BattlePending >= 0) return false;
            try
            {
                game.Checkpoints.Save(S, sequences.ToArray());
                Sound(automatic ? "save.checkpoint" : "save.manual");
                Log(automatic ? "CHAPTER CHECKPOINT" : "CHECKPOINT SAVED");
                if (!automatic) LocalizedMessage(473);
                return true;
            }
            catch (Exception ex)
            {
                Sound("save.fail");
                Log("SAVE ERROR: " + ex.Message);
                if (!automatic) LocalizedMessage(474);
                return false;
            }
        }

        public bool RestoreCheckpoint()
        {
            try
            {
                var snapshot = game.Checkpoints.Load();
                snapshot.Apply(S, T);
                CancelExplorationReload(false);
                Combat.Reset();
                Messages.Clear();
                sequences.Clear();
                foreach (int id in snapshot.Narratives) sequences.Enqueue(id);
                Puzzle.Reset(0);
                executedRules = 0;
                Refresh("CHECKPOINT RESTORED");
                Sound("save.load");
                return true;
            }
            catch (Exception ex)
            {
                Sound("load.fail");
                Log("CONTINUE ERROR: " + ex.Message);
                return false;
            }
        }

        public Orphan3CombatGraphics CombatGraphics { get; }
        public Orphan3CombatController Combat { get; }

        private void CombatLog(string text)
        {
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(game.LogDirectory, "combat.txt"), text + "\n"); }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private int PendingCombatCategory()
        {
            int id = S.BattlePending;
            if (id < 0 || id >= S.CompletedEvents.Length || id != S.Event || !S.EventActive || S.CompletedEvents[id]) return 0;
            int[] meta = T.Matrix("b.a.[[B")[id];
            return meta[0] > 0 && (meta[1] == 0 || meta[1] == S.Scenario) && (meta[2] == 0 || meta[2] == S.World) ? meta[0] : 0;
        }

        public bool BeginEncounterIfNeeded()
        {
            if (Combat.Active) return true;
            int category = PendingCombatCategory();
            if (category == 0 || S.PendingMode != 0 || S.Health <= 0) return false;
            if (!Combat.Begin(S.BattlePending, category)) return false;
            // Combat uses the outward corridor view; boss uses its event backdrop.
            if (category != 4) game.Room.PrepareCombatCorridor(S);
            Dispatch(16, 0);
            // Dispatch may rebuild the original room; restore the combat-only view.
            if (category != 4) game.Room.PrepareCombatCorridor(S);
            return true;
        }

        public bool CompleteEncounterForTesting()
        {
            return BeginEncounterIfNeeded() && Combat.RequestTestVictory();
        }

        // One guarded completion path for both real combat and diagnostics.
        private bool CommitCombatVictory(int id, bool test)
        {
            int category = PendingCombatCategory();
            if (category == 0 || id != S.BattlePending || Combat.EnemyHealth != 0 || S.Health <= 0) return false;
            S.CompletedEvents[id] = true;
            S.BattlePending = -1;
            if (category == 4)
            {
                Dispatch(13, 4);
            }
            else
            {
                S.EventActive = false;
                S.Facing = (S.Facing + 2) % 4;
                // Native selector -1 matches the authored wildcard selector 0.
                // Our existing dispatcher uses that normalized value, preserving
                // the tested count-1 and count-5 progression branches.
                Dispatch(13, 0);
            }
            Refresh((test ? "TEST VICTORY" : "COMBAT VICTORY") + " event=" + id + " completed=" + S.DefeatedCount);
            CombatLog("VICTORY COMMIT event=" + id + " count=" + S.DefeatedCount + " test=" + test);
            return true;
        }
    }
}
