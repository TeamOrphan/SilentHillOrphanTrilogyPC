using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    // Phase 2 native-rule vertical slice. Unimplemented gameplay effects are
    // rejected before the rule makes any changes; no legacy VM is involved.
    public sealed partial class Orphan3Exploration
    {
        private readonly Orphan3GameRuntime game;
        private Orphan3GameState S => game.State;
        private Orphan3ClassTables T => game.Tables;
        public readonly Orphan3MessageQueue Messages = new Orphan3MessageQueue();
        public Action<string[]> AudioHook;
        public Action<int> NativeAudioCue;
        private void Sound(params string[] keys) => AudioHook?.Invoke(keys);
        private void LocalizedMessage(int id) => Messages.Enqueue(game.Localization.Resolve(id), id);
        private void DescriptionMessage(int item, bool scene)
        {
            int id = DescriptionId(item, scene);
            LocalizedMessage(id > 1 && id < 620 ? id : 507);
        }
        private readonly Random audioRandom = new Random();
        private string AudioLocation => S.EventActive ? "event" + S.Event : "area" + S.Area;
        public string Status { get; private set; } = "";
        private readonly Queue<int> sequences = new Queue<int>();
        public int Sequence => sequences.Count == 0 ? -1 : sequences.Peek();
        public Orphan3PuzzleState Puzzle { get; } = new Orphan3PuzzleState();
        public int[] PhoneCode => T.Vector("k.X.[I");
        private bool InOpeningPictureRoom => S.Scenario == 1 && S.World == 1 && S.EventActive && S.Event == 20;
        private bool IsCollectedPaperSource(int id) => S.EventActive &&
            (S.Event == 13 && id == 47 && S.Acquired[108] || S.Event == 18 && id == 85 && S.Acquired[109]);
        private bool TryOpenPicture()
        {
            return InOpeningPictureRoom && !S.PictureSolved && S.HasPictureFragments && Dispatch(4, 98);
        }

        public string BagName(int item)
        {
            return item == 72 || item == 73 ? Name(item) + " (" + S.ItemQuantity(item) + ")" : Name(item);
        }
        public Orphan3Exploration(Orphan3GameRuntime game)
        {
            this.game = game;
            CombatGraphics = new Orphan3CombatGraphics(game, CombatLog);
            Combat = new Orphan3CombatController(S, CombatGraphics.Duration, CommitCombatVictory, CombatLog);
        }

        public void Reset()
        {
            CancelExplorationReload(false);
            Combat.Reset();
            S.Reset(T);
            executedRules = 0;
            Messages.Clear();
            sequences.Clear();
            Puzzle.Reset(0);
            Refresh("NEW GAME");
        }

        private void Log(string text)
        {
            Status = text;
            try
            {
                File.AppendAllText(Path.Combine(game.LogDirectory, "exploration.txt"),
                    $"B={S.Scenario} C={S.World} area={S.Area} facing={S.Facing} event={S.Event} active={S.EventActive}: {text}\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void Refresh(string text)
        {
            game.Room.Rebuild(S);
            Log(text + (!S.EventActive && !string.IsNullOrEmpty(game.Room.CorridorError) ? " / " + game.Room.CorridorError : ""));
        }

        public string Name(int id)
        {
            int text = Orphan3Descriptions.NameId(T.Vector("a.a.[S"), id);
            return text >= 0 ? game.Localization.Resolve(text) : "Object " + id;
        }

        public static bool TryLocate(int[][] grid, int area, out int row, out int column)
        {
            for (int r = 0; r < grid.Length; r++)
            {
                int c = Array.IndexOf(grid[r], area);
                if (c >= 0)
                {
                    row = r;
                    column = c;
                    return true;
                }
            }
            row = column = -1;
            return false;
        }

        public static int[] FacingVector(int facing)
        {
            switch (facing)
            {
                case 0: return new[] { -1, 0 };
                case 1: return new[] { 0, -1 };
                case 2: return new[] { 1, 0 };
                case 3: return new[] { 0, 1 };
                default: throw new ArgumentOutOfRangeException(nameof(facing));
            }
        }

        public static int Neighbor(int[][] grid, int area, int facing)
        {
            if (facing < 0 || facing > 3 || !TryLocate(grid, area, out int row, out int column)) return -1;
            int[] direction = FacingVector(facing);
            column += direction[0];
            row += direction[1];
            return row >= 0 && row < grid.Length && column >= 0 && column < grid[row].Length ? grid[row][column] : -1;
        }

        private int Ahead() => Neighbor(T.Matrix(S.Layout == 1 ? "k.b.[[B" : S.Layout == 2 ? "k.c.[[B" : "k.d.[[B"), S.Area, S.Facing);

        public bool CanForward => !S.EventActive && S.PendingMode == 0 && CanStep(T, S);

        internal static bool CanStep(Orphan3ClassTables tables, Orphan3GameState state)
        {
            int[][] grid = tables.Matrix(state.Layout == 1 ? "k.b.[[B" : state.Layout == 2 ? "k.c.[[B" : "k.d.[[B");
            int next = Neighbor(grid, state.Area, state.Facing);
            int primary = tables.Matrix("k.a.[[S")[state.Area - 26][state.Facing];
            return next >= 26 && ((state.Facing != 0 && state.Facing != 2) || primary == -1);
        }

        public void Navigate(int direction)
        {
            if (S.PendingMode != 0 || S.BattlePending >= 0) return;
            if (S.EventActive)
            {
                if (direction != 2) { Sound("nav.blocked"); Log("Use Back to leave this room."); return; }
                int[] meta = T.Matrix("b.a.[[B")[S.Event];
                if (meta[0] != 0 && (meta[1] == 0 || meta[1] == S.Scenario) && (meta[2] == 0 || meta[2] == S.World) && !S.CompletedEvents[S.Event])
                {
                    S.BattlePending = S.Event;
                    Dispatch(10, S.Event);
                    Log("COMBAT PENDING: event " + S.Event + "; waiting for entry dialogue.");
                    return;
                }
                S.EventActive = false;
                Sound("door.close.event." + S.Event, "door.close");
                S.Facing = (S.Facing + 2) % 4;
                Refresh("EXIT EVENT");
                Sound("nav.exit.room." + S.Event, "nav.exit.room", "navigation.move");
                if (S.Event == 13 || S.Event != 10 && audioRandom.Next(2) == 0) NativeAudioCue?.Invoke(9);
                Dispatch(10, S.Event);
                return;
            }
            if (direction == 0)
            {
                int next = Ahead();
                if (CanForward)
                {
                    S.Area = next;
                    Refresh("FORWARD");
                    Sound("nav.step." + S.Area + "." + S.Facing, "nav.step.forward", "nav.auto", "navigation.move");
                }
                else { Sound("nav.blocked"); Log("Forward blocked; use a door or turn."); }
            }
            else if (direction >= 1 && direction <= 3)
            {
                S.Facing = (S.Facing + (direction == 1 ? 1 : direction == 2 ? 2 : 3)) % 4;
                Refresh("TURN");
                Sound(direction == 1 ? "nav.turn.right" : direction == 2 ? "nav.turn.around" : "nav.turn.left", "nav.turn");
            }
        }

        private int[] DescriptionRow(string table, int id)
        {
            var rows = T.Array(table);
            return id >= 0 && id < rows.Length && rows[id] is object[] row
                ? row.Cast<int>().ToArray() : Array.Empty<int>();
        }

        public int DescriptionId(int id, bool scene)
        {
            int[] row = DescriptionRow(S.World == 1 ? "a.b.[[S" : "a.d.[[S", id);
            if (!scene) return Orphan3Descriptions.SelectRow(row, S.Scenario);
            int[] alternate = DescriptionRow(S.World == 1 ? "a.a.[[S" : "a.c.[[S", id);
            return Orphan3Descriptions.SelectScene(row, alternate, S.Scenario, S.RuleFlags);
        }

        public string Description(int id, bool scene)
        {
            int text = DescriptionId(id, scene);
            return text > 1 && text < 620 ? game.Localization.Resolve(text) : game.Localization.Resolve(507);
        }

        public int HandResponseId(int id)
        {
            return Orphan3Descriptions.HandId(T.Vector("a.b.[S"), id);
        }

        private void HandFallback(int id, string detail = "")
        {
            int text = HandResponseId(id);
            LocalizedMessage(text);
            Log($"HAND {id} LOC {text}" + (detail.Length == 0 ? "" : ": " + detail));
        }

        private int SecondaryDescriptionId(int id)
        {
            if (id < 145) return -1;
            int group = (id - 145) / 7;
            var descriptions = T.SecondaryDescriptions(S.World);
            return group < descriptions.Length ? descriptions[group] : -1;
        }

        public string HotspotName(Orphan3SceneLayer layer)
        {
            if (layer.Kind == 0) return "Door";
            if (layer.Kind == 2 && layer.ObjectId >= 145)
            {
                switch ((layer.ObjectId - 145) / 7)
                {
                    case 0: return "Phone";
                    case 1: return game.Localization.Resolve(528);
                    case 2: return "Sand puzzle";
                    case 3: return Name(121);
                    case 4: return game.Localization.Resolve(551);
                    case 5: return "Door";
                }
            }
            return Name(layer.ObjectId);
        }

        public void ExamineItem(int item)
        {
            if (!S.HasItem(item)) return;
            if (!Dispatch(7, item)) DescriptionMessage(item, false);
            Log($"EXAMINE ITEM {item} LOC {DescriptionId(item, false)}");
        }

        public void Look(Orphan3SceneLayer layer)
        {
            if (layer == null || S.PendingMode != 0) return;
            int id = layer.ObjectId;
            Sound("interaction." + AudioLocation + "." + id + ".E", "interaction.eye");
            if (layer.Kind == 0)
                LocalizedMessage(447);
            else if (layer.Kind == 2)
            {
                int text = SecondaryDescriptionId(id);
                if (text > 1) LocalizedMessage(text);
                else LocalizedMessage(447);
            }
            else if (id >= 0 && id < 145)
            {
                // Category 8 is shared with puzzle completion. An ordinary Look
                // must never complete a puzzle when a scene object has ID 1–6.
                if (id > 6 && Dispatch(8, id)) return;
                if (id == 37 && S.Event == 10 && S.Scenario == 1 && S.World == 1 && S.IceUsed)
                    Messages.Enqueue(Orphan3RecipeFeedback.PanCooled(game.Localization.Language));
                else DescriptionMessage(id, true);
                Log($"LOOK {id} LOC {DescriptionId(id, true)}");
                return;
            }
            Log("LOOK " + id);
        }

        private int executedRules;

        private const float ExplorationReloadDuration = .75f;
        private int explorationReloadPool, explorationReloadScenario, explorationReloadWorld, explorationReloadEquipped;
        private float explorationReloadRemaining;
        public bool ExplorationReloading => explorationReloadPool != 0;
        public int ExplorationReloadPool => explorationReloadPool;
        public float ExplorationReloadProgress => ExplorationReloading
            ? 1f - Math.Max(0f,explorationReloadRemaining) / ExplorationReloadDuration : 0f;

        public void CancelExplorationReload(bool notify = true)
        {
            if (!ExplorationReloading) return;
            explorationReloadPool = 0;
            explorationReloadRemaining = 0;
            if (notify) Sound("combat.reload.cancel");
        }

        public void TickExplorationReload(float deltaSeconds)
        {
            if (!ExplorationReloading) return;
            int pool = explorationReloadPool;
            if (S.BattlePending >= 0 || Combat.Active || S.PendingMode != 0 || S.Health <= 0 ||
                S.Scenario != explorationReloadScenario || S.World != explorationReloadWorld ||
                S.EquippedItem != explorationReloadEquipped || Orphan3CombatController.ReloadAmount(S,pool) <= 0)
            {
                CancelExplorationReload();
                return;
            }
            explorationReloadRemaining -= Math.Max(0f,deltaSeconds);
            if (explorationReloadRemaining > 0f) return;
            CancelExplorationReload(false);
            if (Orphan3CombatController.TransferReload(S,pool) <= 0) return;
            Sound("combat.reload.complete", "combat.reload.end");
            Log("RELOAD " + (pool == 1 ? 72 : 73) + " loaded=" + S.Loaded[pool] + " total=" + S.Counters[pool]);
        }

        public bool CanReloadEquipped
        {
            get
            {
                if (S.PendingMode != 0 || S.Health <= 0) return false;
                if (S.BattlePending >= 0) return Combat.CanRequestReload;
                return !Combat.Active && !ExplorationReloading && Orphan3CombatController.ReloadAmount(S,
                    Orphan3CombatController.WeaponPool(S.EquippedItem)) > 0;
            }
        }

        public bool ReloadEquipped()
        {
            if (!CanReloadEquipped) return false;
            if (S.BattlePending >= 0) return Combat.RequestReload();
            return ReloadOutsideCombat(Orphan3CombatController.WeaponPool(S.EquippedItem));
        }

        private bool ReloadOutsideCombat(int pool)
        {
            if (ExplorationReloading || S.BattlePending >= 0 || Combat.Active || S.PendingMode != 0 || S.Health <= 0) return false;
            if (Orphan3CombatController.ReloadAmount(S, pool) <= 0)
            {
                Sound("combat.reload.empty");
                return false;
            }
            explorationReloadPool = pool;
            explorationReloadRemaining = ExplorationReloadDuration;
            explorationReloadScenario = S.Scenario;
            explorationReloadWorld = S.World;
            explorationReloadEquipped = S.EquippedItem;
            Sound("combat.reload.start");
            return true;
        }

        public enum BagAction { Target, Handled, Map }
        public BagAction UseStandalone(int item)
        {
            if (!S.HasItem(item)) return BagAction.Handled;
            int before = executedRules;
            if ((item == 115 || item == 117) && Dispatch(4, item))
            {
                if (executedRules != before && S.HasItem(item)) S.RemoveItem(item);
                return BagAction.Handled;
            }
            switch (item)
            {
                case 118: case 111: case 120:
                    S.EquippedItem = item;
                    Sound("combat.weapon.change." + item, "combat.equip");
                    Log("EQUIP " + item);
                    return BagAction.Handled;
                case 6: case 114:
                    int previousHealth = S.Health;
                    S.SetHealth(item == 6 ? 100 : S.Health + 50);
                    S.RemoveItem(item);
                    Sound("item.heal." + item, "ui.firstaid");
                    if (S.Health > previousHealth) Sound("combat.player.heal");
                    Log("HEAL " + item);
                    return BagAction.Handled;
                case 72: case 73:
                    int pool = item == 72 ? 1 : 2;
                    int weapon = item == 72 ? 111 : 120;
                    if (!S.HasItem(weapon)) { LocalizedMessage(415); return BagAction.Handled; }
                    ReloadOutsideCombat(pool);
                    return BagAction.Handled;
                case 121: return BagAction.Map;
                default: return BagAction.Target; // PC item targeting convenience.
            }
        }

        public static bool IsStairHotspot(Orphan3SceneLayer layer) => StairDestination(layer) > 0;

        public static int StairDestination(Orphan3SceneLayer layer)
        {
            if (layer == null || layer.Kind != 0) return -1;
            switch (layer.ObjectId)
            {
                case 98: return 2;
                case 154: return 1;
                case 161: return 3;
                case 203: return 2;
                default: return -1;
            }
        }

        public void Interact(Orphan3SceneLayer layer, int item = -1)
        {
            if (layer == null || S.PendingMode != 0 || S.BattlePending >= 0 || (item >= 0 && !S.HasItem(item))) return;
            int id = layer.ObjectId;
            if (item < 0) Sound("interaction." + AudioLocation + "." + id + ".H", "interaction.hand");
            if (item >= 0)
            {
                Sound("item.use." + item + "." + id, "item.use." + item, "item.use");
                // PC convenience: the original puzzle is a Hand rule on 98, not an item recipe.
                // Allow either fragment on the overlapping paper/sign area to enter it.
                if (InOpeningPictureRoom && layer.Kind == 1 && (id == 98 || id == 144) && (item == 108 || item == 109))
                {
                    if (!TryOpenPicture()) { LocalizedMessage(78); Sound("item.failed." + item, "item.use.fail", "item.failed"); }
                    else Sound("item.success." + item, "item.use.success", "item.success");
                    return;
                }
                int before = executedRules;
                bool handled = Dispatch(6, id, item);
                if (!handled) LocalizedMessage(415);
                Sound(executedRules != before ? "item.success." + item : "item.failed." + item,
                    executedRules != before ? "item.use.success" : "item.use.fail");
                if (handled && executedRules != before && Orphan3Descriptions.ConsumesTargetedItem(item, S.HasItem(113)))
                {
                    S.RemoveItem(item);
                    Sound("item.consume." + item, "item.consume");
                    Refresh("TARGET USE consumed " + item);
                }
                return;
            }
            if (layer.Kind == 0)
            {
                // Native special floor selectors precede the ordinary door branch.
                switch (id)
                {
                    case 98: ChangeFloor(2, 45, 2); return;
                    case 154: ChangeFloor(1, 27, 0); return;
                    case 161: ChangeFloor(3, 53, 0); return;
                    case 203: ChangeFloor(2, 47, 0); return;
                    case 210: case 217: case 224:
                        S.PendingMode = 7;
                        Puzzle.Reset(7);
                        Sound("elevator.menu.open");
                        Log("FLOOR SELECTOR " + id);
                        return;
                }
                Sound("door.try." + id, "door.try");
                int destination = Ahead();
                if (destination < 0 || destination >= 26)
                { Log("Unresolved door selector " + id); return; }
                int value = DoorState(destination);
                if (id == 196 && S.Scenario == 3 && !S.PearlSolved)
                {
                    if (S.World == 2 && Dispatch(14, id)) return;
                    LocalizedMessage(69);
                    return;
                }
                if (value == 3)
                { LocalizedMessage(489); Sound("door.locked." + id, "door.locked"); Log("DOOR NEEDS KEY " + id); return; }
                if (value != 1)
                {
                    if (!Dispatch(14, id))
                    {
                        LocalizedMessage(69);
                        Sound("door.blocked." + id, "door.blocked");
                    }
                    Log("DOOR STATE " + id + " state=" + value); return;
                }
                S.Event = destination; S.EventActive = true;
                Refresh("ENTER EVENT " + destination);
                Sound("door.open." + id, "door.open", "nav.enter.room." + destination, "navigation.move");
                Dispatch(11, destination);
                return;
            }
            if (layer.Kind == 1 && S.EventActive)
            {
                if (IsCollectedPaperSource(id))
                {
                    HandFallback(id, "paper already collected");
                    return;
                }
                if (S.Event == 20 && id == 95 && S.Scenario == 1 && S.World == 1 && S.RuleFlags[15])
                {
                    HandFallback(id, "ammunition already collected");
                    return;
                }
                if (S.Event == 1 && id == 18 && S.Scenario == 1 && S.World == 1 && S.BathChainTaken)
                {
                    HandFallback(id, "chain already removed");
                    return;
                }
                if (S.Event == 10 && id == 31 && S.Scenario == 1 && S.World == 1 && S.Acquired[105])
                {
                    HandFallback(id, "ice already collected");
                    return;
                }
                if (S.Event == 10 && id == 37 && S.Scenario == 1 && S.World == 1 && S.IceUsed)
                {
                    HandFallback(id, "cooled pan, key collected");
                    return;
                }
            }
            if (Dispatch(4, id)) return;
            // PC convenience: a note is readable with Hand as well as Eye.
            // No native pickup, inventory mutation or door unlock is implied.
            if (layer.Kind == 2 && id >= 173 && id <= 179)
            {
                Look(layer);
                return;
            }
            if (layer.Kind == 1 && id >= 0 && id < 145)
            {
                int[] meta = T.Matrix("a.a.[[B")[id];
                // Native direct-acquisition branch; preserve one-shot flag.
                if (meta[2] == 0 && !S.Acquired[id] && S.AddItem(id))
                {
                    S.Acquired[id] = true;
                    Sound("item.pickup." + id, "item.pickup");
                    Messages.Enqueue(Name(id) + " received.");
                    Refresh("DIRECT PICKUP " + id);
                    return;
                }
                HandFallback(id);
            }
            else Log("No supported interaction for " + id);
        }

        private void ChangeFloor(int layout, int area, int facing, string transition = "DIRECT STAIRS")
        {
            int previousFloor = S.Layout;
            S.Layout = layout;
            S.Area = area;
            S.Facing = facing;
            S.EventActive = false;
            Refresh(transition);
            Sound(transition.StartsWith("ELEVATOR", StringComparison.Ordinal) ? "elevator.arrive." + layout : layout > previousFloor ? "nav.stairs.up" : "nav.stairs.down", "navigation.move");
        }

        internal static int UnlockEvent(int selector)
        {
            int quotient = selector / 7;
            if (quotient >= 14 && quotient <= 20) selector -= 7;
            else if (quotient > 20) selector -= 21;
            return selector / 7;
        }

        private int DoorState(int eventId)
        {
            if (S.DoorStates == null || eventId < 0 || eventId >= S.DoorStates.Length || S.Scenario - 1 >= S.DoorStates[eventId].Length) return -1;
            return S.DoorStates[eventId][S.Scenario - 1];
        }

        private static bool Index(int[] values, int i) => i >= 0 && i < values.Length;
        private static bool Index(bool[] values, int i) => i >= 0 && i < values.Length;
        private bool Gate(int[] g)
        {
            int i = g.Length > 1 ? g[1] : -1;
            switch (g[0])
            {
                case 0: return Index(S.ObjectA, i) && S.ObjectA[i] == g[2];
                case 1: return Index(S.ObjectB, i) && S.ObjectB[i] == g[2];
                case 2: return S.Scenario == i;
                case 3: return S.HasItem(i);
                case 4: return S.Event == i;
                case 5: return S.World == i;
                case 6: return Index(S.RuleFlags, i) && S.RuleFlags[i];
                case 7: return S.PictureSolved;
                case 8: return !S.HasItem(i);
                // Provisional native completion counter: the explicit test-victory path sets only eligible event bits.
                case 9: return S.DefeatedCount == i;
                case 10: return Index(S.RuleFlags, i) && !S.RuleFlags[i];
                case 11: return Index(S.CompletedEvents, i) && !S.CompletedEvents[i];
                case 12: return false;
                default: Log("Unimplemented predicate " + g[0]); return false;
            }
        }

        private bool Supported(int[] e)
        {
            int i = e.Length > 1 ? e[1] : -1;
            switch (e[0])
            {
                case 0: return i >= 0 && i < 620;
                case 1: case 6: case 9: case 11: case 18: case 20: case 21: return true;
                case 2: return Index(S.ObjectA, i);
                case 3: return Index(S.ObjectB, i);
                case 4: return i >= 1 && i <= 6;
                case 5: return i >= 0 && i < 26;
                case 7: case 8: return i >= 0 && i < 145;
                case 13: return i >= 0 && i < T.Array("GameMidlet.a.[[[I").Length;
                case 10: return S.Scenario == 1 || S.Scenario == 2;
                case 14: return Index(S.Counters, i);
                case 16: return i == 0 || i == 1;
                case 17: return i >= 0 && i <= 100;
                case 19: return true;
                case 15: return i >= 0 && DoorState(UnlockEvent(i)) >= 0;
                default: return false;
            }
        }

        // PC policy: finite supplies are one award per authored pickup rule.
        // Use the saved rule bit, not the current quantity or shared item ID:
        // consuming supplies must not replenish a source, and another source
        // of the same item must remain available. Seal and puzzle rules are
        // outside this classification.
        internal static bool IsFiniteSupplyPickup(int[][][] rule)
        {
            return rule[0].Any(t => t[0] == 4) &&
                rule[2].Any(e => e[0] == 7 &&
                    (e[1] == 6 || e[1] == 114 || e[1] == 72 || e[1] == 73) ||
                    e[0] == 14 && (e[1] == 1 || e[1] == 2) && e[2] > 0);
        }

        internal static bool IsRewardEffect(int[] effect)
        {
            return effect[0] == 7 || effect[0] == 14 && (effect[1] == 1 || effect[1] == 2) && effect[2] > 0;
        }

        internal static bool IsRewardRule(int[][][] rule)
        {
            return rule[2].Any(IsRewardEffect);
        }

        public bool Dispatch(int trigger, int selector, int item = -1)
        {
            // The first chapter must finish the paper-picture puzzle before the
            // seal can switch worlds. Never substitute a guessed native predicate.
            if (trigger == 4 && selector == 144 && S.EventActive && S.Event == 20 &&
                S.Scenario == 1 && S.World == 1 && !S.RuleFlags[52])
            {
                LocalizedMessage(HandResponseId(144));
                Log("SEAL: picture incomplete; world unchanged");
                return true;
            }
            bool unresolvedSeal = false;
            bool exhaustedHandReward = false;
            for (int n = 0; n < game.Rules.Rules.Length; n++)
            {
                var rule = game.Rules.Rules[n];
                if (!rule[0].Any(t => t[0] == trigger && t[1] == selector && (t.Length != 3 || t[2] == item))) continue;
                bool repeat = S.RuleFlags[n];
                // All authored reward sources use their saved rule bit. Distinct
                // sources of supplies remain independent, even with the same item ID.
                // Do not rerun a recipe or pickup after consuming its reward.
                if (repeat && IsRewardRule(rule) && (trigger == 4 || trigger == 6 || trigger == 7 || trigger == 8))
                {
                    // Match immutable room/chapter/world context, not the item or rule
                    // gates changed by the successful pickup itself.
                    if (trigger == 4 && rule[1].Where(g => g[0] == 2 || g[0] == 4 || g[0] == 5).All(Gate))
                        exhaustedHandReward = true;
                    Log("REWARD ALREADY COLLECTED rule=" + n + " hotspot=" + selector);
                    continue;
                }
                if (repeat && (trigger == 6 || (n != 4 && n != 65 && n != 66 && n != 77 &&
                    (rule[2].Length == 0 || (rule[2][0][0] != 7 && rule[2][0][0] != 4))))) continue;
                // Never re-grant the same recipe reward in this opening chapter.
                if (S.Scenario == 1 && (n == 8 && S.BathChainTaken || n == 6 && S.Acquired[105] || n == 7 && S.IceUsed)) continue;
                // Opening pickups and narrative cues are one-shot; do not regenerate consumables.
                if ((n == 9 || n == 10 || n == 11 || n == 15 || n == 16 || n == 17 || n == 31 || n == 32 || n == 52) && S.RuleFlags[n]) continue;
                if (n == 31 && !S.Acquired[108]) continue;
                if (n == 32 && (!S.PictureSolved || S.World != 1)) continue;
                if (n == 49 && (!InOpeningPictureRoom || S.PictureSolved)) continue;
                if (n == 0 && S.RuleFlags[55] || n == 1 && S.RuleFlags[53] || n == 2 && S.RuleFlags[5] || n == 51 && S.RuleFlags[56] || n == 50 && S.RuleFlags[61]) continue;
                if (n == 52 && (!InOpeningPictureRoom || !S.HasPictureFragments)) continue;
                Func<int[], bool> unknown = g => g[0] == 7 && n != 4;
                if (rule[1].Any(unknown))
                {
                    if (rule[1].Where(g => !unknown(g)).All(Gate))
                    {
                        string predicates = string.Join(" | ", rule[1].Where(unknown).Select(g => "[" + string.Join(",", g) + "]"));
                        // A red seal is progression gated. Unknown predicates must
                        // not be treated as true, or the first visit skips the picture.
                        // Try later seal rules before showing an ordinary refusal.
                        if (trigger == 4 && selector == 144)
                        {
                            unresolvedSeal = true;
                            Log("SEAL predicate unresolved: rule " + n + " " + predicates);
                            continue;
                        }
                        Log("Deferred native predicate in rule " + n + " " + predicates);
                        return true;
                    }
                    continue;
                }
                if (!rule[1].All(Gate)) continue;
                if (!rule[2].All(Supported))
                { Log("Deferred native effects in rule " + n); return true; }
                // Preflight counted effects. Consumption belongs to the successful Use caller,
                // not to the native effect stream.
                var items = S.Inventory.Where(x => x >= 0).ToList();
                var counterPreview = (int[])S.Counters.Clone();
                foreach (var e in rule[2])
                {
                    if (repeat && IsRewardEffect(e)) continue;
                    if (e[0] == 7 && (Orphan3GameState.StackableItem(e[1]) || !items.Contains(e[1]))) items.Add(e[1]);
                    if (e[0] == 8) items.Remove(e[1]);
                    if (e[0] == 14)
                    {
                        long next = (long)counterPreview[e[1]] + e[2];
                        if (next < 0 || next > int.MaxValue) { Log("Invalid counter mutation"); return true; }
                        counterPreview[e[1]] = (int)next;
                    }
                    if (items.Count > S.Inventory.Length) { Log("Inventory full"); return true; }
                }
                bool worldChanged = false, chapterChanged = false;
                int entered = -1;
                foreach (var e in rule[2])
                {
                    if (repeat && IsRewardEffect(e)) continue;
                    int i = e.Length > 1 ? e[1] : -1;
                    switch (e[0])
                    {
                        case 0: LocalizedMessage(i); break;
                        case 1:
                            S.NativeCue = i;
                            // Native cue IDs used by counted effect 1 are narrative IDs in this corpus.
                            QueueNarrative(i);
                            Log("NARRATIVE CUE " + i);
                            break;
                        case 20: S.NativeCue = i; break;
                        case 2:
                            if (S.ObjectA[i] != e[2])
                                Sound("object.change." + AudioLocation + "." + i + ".A." + e[2], "object.change");
                            S.SetObjectA(i, e[2]);
                            Log($"OBJECT A {i}={e[2]}");
                            break;
                        case 3:
                            if (S.ObjectB[i] != e[2])
                                Sound("object.change." + AudioLocation + "." + i + ".B." + e[2], "object.change");
                            S.SetObjectB(i, e[2]);
                            Log($"OBJECT B {i}={e[2]}");
                            break;
                        case 4:
                            S.PendingMode = i;
                            Puzzle.Reset(i);
                            break;
                        case 5:
                            SetEventLocation(i);
                            S.Event = i;
                            S.EventActive = true;
                            entered = i;
                            break;
                        case 7:
                            bool alreadyOwned = S.HasItem(i);
                            bool added = S.AddItem(i) && (!alreadyOwned || Orphan3GameState.StackableItem(i));
                            if (added && i != 72 && i != 73) Sound("item.pickup." + i, "item.pickup");
                            S.Acquired[i] = true;
                            // Counter-backed ammunition has a quantity notification below.
                            bool quantityNotice = (i == 72 || i == 73) && rule[2].Any(effect => effect[0] == 14 && effect[1] == (i == 72 ? 1 : 2));
                            if (!quantityNotice && added) Messages.Enqueue(Name(i) + " received.");
                            Log(added ? "ITEM GRANTED " + i : "ITEM ALREADY OWNED " + i);
                            break;
                        case 8: if (S.HasItem(i)) Sound("item.consume." + i, "item.consume"); S.RemoveItem(i); Log("ITEM REMOVED " + i); break;
                        case 10:
                            BeginNextChapter();
                            chapterChanged = true;
                            break;
                        case 11:
                            S.World = 3 - S.World;
                            worldChanged = true;
                            break;
                        case 13: QueueNarrative(i); break;
                        case 14:
                            S.Counters[i] += e[2];
                            if (e[2] > 0) Sound("item.ammo.pickup." + i, "item.ammo.pickup", "item.pickup");
                            Messages.Enqueue((i == 1 ? Name(72) : i == 2 ? Name(73) : "Quantity") + " +" + e[2]);
                            Log($"COUNTER {i} delta={e[2]} total={S.Counters[i]}");
                            break;
                        case 15: S.DoorStates[UnlockEvent(i)][S.Scenario - 1] = 1; break;
                        case 16: S.HealthCapped = i != 0; S.SetHealth(S.Health); break;
                        case 17: S.SetHealth(i); break;
                        case 19: S.ReturnToTitle = true; break;
                        case 18: Log("Presentation cue deferred " + i); break;
                        case 21: NativeAudioCue?.Invoke(i); break;
                    }
                }
                S.RuleFlags[n] = true;
                executedRules++;
                Refresh("RULE " + n + " trigger=" + trigger + "," + selector + " item=" + item + " inventory=" + string.Join(",", S.Inventory.Where(x => x >= 0)));
                if (chapterChanged)
                {
                    Dispatch(0, S.Scenario);
                    SaveCheckpoint(true);
                }
                else
                {
                    if (worldChanged) Sound(S.World == 1 ? "world.enter.normal" : "world.enter.otherworld", "world.transition");
                    if (worldChanged && trigger != 12) Dispatch(12, S.World);
                    if (entered >= 0 && trigger != 11) Dispatch(11, entered);
                    if (entered == 25 && S.Scenario == 3 && !S.CompletedEvents[25]) S.BattlePending = 25;
                }
                return true;
            }
            if (exhaustedHandReward && selector >= 0 && selector < S.Acquired.Length)
            {
                HandFallback(selector, "reward already collected");
                return true;
            }
            if (unresolvedSeal)
            {
                LocalizedMessage(HandResponseId(144));
                Log("SEAL: gated or unverified; world unchanged");
                return true;
            }
            return false;
        }

        private void QueueNarrative(int id)
        {
            if (id >= 0 && id < T.Array("GameMidlet.a.[[[I").Length) sequences.Enqueue(id);
            else Log("Unresolved narrative cue " + id);
        }

        public int TakeSequence() => sequences.Count == 0 ? -1 : sequences.Dequeue();

        // Diagnostic escape hatch remains isolated from the normal puzzle validator.
        public bool CompletePictureForTesting()
        {
            if (S.PendingMode != 2 || !InOpeningPictureRoom || !S.HasPictureFragments || S.PictureSolved) return false;
            if (!Dispatch(8, 2) || !S.PictureSolved) return false;
            S.PendingMode = 0;
            Puzzle.Reset(0);
            Log("PICTURE TEST COMPLETION: native rule 52 executed; narrative 7 must finish before world transition");
            return true;
        }

        public bool SolvePhone(int[] digits)
        {
            if (S.PendingMode != 1 || !digits.SequenceEqual(PhoneCode)) return false;
            S.PhoneSolved = true;
            S.PendingMode = 0;
            if (!Dispatch(8, 1)) Log("PHONE SOLVED: completion rule did not match; inspect flags");
            else { Sound("puzzle.phone.success", "puzzle.success"); Log("PHONE SOLVED: " + Status); }
            return true;
        }
    }
}
