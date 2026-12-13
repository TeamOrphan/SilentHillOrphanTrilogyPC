using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SilentHillPort.Orphan3
{
    // Only the verified fresh-game fields are initialized in Phase 1.
    // Full native flag/room defaults and chapter mutations belong to Phase 2+.
    public sealed class Orphan3GameState
    {
        public int Scenario = 1, World = 1, Layout = 1;
        public int Area = 30, Facing = 1, Event = 0, Health = 100;
        public bool EventActive = true;
        public bool PhoneSolved;
        public bool PearlSolved;
        public bool HealthCapped;
        public bool ReturnToTitle;
        public int BattlePending = -1;
        public int DefeatedCount => CompletedEvents.Count(done => done);
        public int[] VincentInventory { get; } = Enumerable.Repeat(-1, 40).ToArray();
        public int[] VincentTotals { get; } = new int[3];
        public int[] VincentLoaded { get; } = new int[3];
        public int HealthLimit => HealthCapped ? 70 : 100;
        public void SetHealth(int value) => Health = Math.Max(0, Math.Min(HealthLimit, value));
        public int PendingMode;
        public int NativeCue;
        // Native reserve counters (1 = handgun, 2 = shotgun). Bag entries are tokens.
        public int[] Counters { get; } = new int[3];
        public int[] Loaded { get; } = new int[3];
        public int EquippedItem = 118;
        public bool PictureSolved => RuleFlags[52];
        public bool HasPictureFragments => HasItem(108) && HasItem(109);
        public int ItemQuantity(int id) => id == 72 ? Counters[1] : id == 73 ? Counters[2] : Inventory.Count(item => item == id);
        // The live object-state tracks are distinct from bag ownership.
        public bool[] ObjectAChanged { get; } = new bool[145];
        public bool[] ObjectBChanged { get; } = new bool[145];
        public int[] ObjectA { get; } = new int[145];
        public int[] ObjectB { get; } = new int[145];
        public bool[] Acquired { get; } = new bool[145];
        public bool[] RuleFlags { get; } = new bool[78];
        public bool[] CompletedEvents { get; } = new bool[26];
        public int[][] DoorStates { get; internal set; }

        public void Reset(Orphan3ClassTables tables)
        {
            Scenario = World = Layout = 1;
            Area = 30; Facing = 1; Event = 0; Health = 100;
            EventActive = true; PhoneSolved = PearlSolved = HealthCapped = ReturnToTitle = false;
            PendingMode = NativeCue = 0;
            BattlePending = -1;
            for (int i = 0; i < VincentInventory.Length; i++) VincentInventory[i] = -1;
            System.Array.Clear(VincentTotals, 0, VincentTotals.Length);
            System.Array.Clear(VincentLoaded, 0, VincentLoaded.Length);
            System.Array.Clear(Acquired, 0, Acquired.Length);
            System.Array.Clear(Counters, 0, Counters.Length);
            System.Array.Clear(Loaded, 0, Loaded.Length);
            EquippedItem = 118;
            System.Array.Clear(ObjectAChanged, 0, ObjectAChanged.Length);
            System.Array.Clear(ObjectBChanged, 0, ObjectBChanged.Length);
            System.Array.Clear(RuleFlags, 0, RuleFlags.Length);
            System.Array.Clear(CompletedEvents, 0, CompletedEvents.Length);
            int[][] defaults = tables.Matrix("a.a.[[B");
            for (int i = 0; i < 145; i++)
            {
                ObjectA[i] = defaults[i][0];
                ObjectB[i] = defaults[i][1];
            }
            // The exact default-state setter is still being traced. Retain the
            // original table rows; missing or malformed rows are not open doors.
            DoorStates = tables.Array("a.b.[[B").Select(row => row is object[] values ? values.Cast<int>().ToArray() : new int[0]).ToArray();
            for (int i = 0; i < Inventory.Length; i++) Inventory[i] = -1;
            Inventory[0] = 118;
        }

        public bool HasItem(int item) => item >= 0 && System.Array.IndexOf(Inventory, item) >= 0;
        public bool BathChainTaken => Acquired[107];
        public bool IceUsed => RuleFlags[7];

        public void SetObjectA(int id, int value)
        {
            ObjectAChanged[id] |= ObjectA[id] != value;
            ObjectA[id] = value;
        }

        public void SetObjectB(int id, int value)
        {
            ObjectBChanged[id] |= ObjectB[id] != value;
            ObjectB[id] = value;
        }
        public static bool StackableItem(int item) => item == 6 || item == 114;

        public bool AddItem(int item)
        {
            if (item < 0 || item >= Acquired.Length) return false;
            // Only the known healing consumables stack. Ammo uses unique bag
            // tokens and independent reserve counters. Other bag IDs are unique.
            if (!StackableItem(item) && HasItem(item)) return true;
            int slot = System.Array.IndexOf(Inventory, -1);
            if (slot < 0) return false;
            Inventory[slot] = item;
            return true;
        }
        public void RemoveItem(int item)
        {
            int slot = System.Array.IndexOf(Inventory, item);
            if (slot >= 0) Inventory[slot] = -1;
        }
        public int[] Inventory { get; } = new int[40];
        public Orphan3GameState()
        {
            for (int i = 0; i < Inventory.Length; i++) Inventory[i] = -1;
            Inventory[0] = 118;
        }
    }

    public sealed class Orphan3SceneLayer
    {
        public string Label;
        public int Descriptor, Animation, X, Y, ObjectId = -1;
        public int[] HitBounds;
        public int Kind; // 0: primary, 1: event object, 2: secondary
        public int VisualId = -1; // Perspective graphic; ObjectId is the current-view hit selector.
        public int PreferredGroup; // Gameplay-selected group; diagnostic group selection remains independent.

        public int RenderGroup(int count) => PreferredGroup >= 0 && PreferredGroup < count ? PreferredGroup : 0;
    }

    public sealed class Orphan3RoomRuntime
    {
        public List<Orphan3SceneLayer> Corridor { get; } = new List<Orphan3SceneLayer>();
        public List<Orphan3SceneLayer> EventRoom { get; } = new List<Orphan3SceneLayer>();
        public int AreaCount { get; }
        public int EventCount { get; }
        public int ActiveOpeningPlacements { get; }
        private readonly Orphan3ClassTables tables;
        private readonly int[][][] corridorBanks = new int[2][][];
        public string CorridorError { get; private set; } = "";
        // Geometric correction inferred from the 0.2.2 audit. Retain the previous
        // mapping for A/B comparison until the exact native paint calls are retraced.
        public bool UseCorrectedDeepAnchors { get; set; } = true;
        internal static int DeepAnchorRow(int row, bool corrected)
        {
            return corrected && row >= 0 && row < 4 ? row ^ 2 : row;
        }
        public List<string> CorridorBankAudit { get; } = new List<string>();
        public Orphan3RoomRuntime(Orphan3ClassTables tables, Orphan3GameState state)
        {
            this.tables = tables;
            var areas = new HashSet<int>();
            foreach (string name in new[] {"k.b.[[B", "k.c.[[B", "k.d.[[B"})
                foreach (int[] row in tables.Matrix(name))
                    foreach (int area in row) if (area >= 0) areas.Add(area);
            AreaCount = areas.Count;
            if (AreaCount != 57 || tables.Matrix("k.b.[[B")[1][0] != state.Area)
                throw new InvalidDataException("Unexpected layout topology.");

            EventCount = tables.Cube("b.a.[[[S").Length;
            if (EventCount != 26) throw new InvalidDataException("Unexpected event count.");
            for (int world = 1; world <= 2; world++)
            {
                try
                {
                    var resolved = tables.CorridorBank(world);
                    if (world == 2 && corridorBanks[0] != null && corridorBanks[0].All(pair => pair != null) &&
                        resolved.SelectMany(pair => pair).SequenceEqual(corridorBanks[0].SelectMany(pair => pair)))
                        throw new InvalidDataException("C=2 resolved to the unchanged normal-world bank.");
                    corridorBanks[world - 1] = resolved;
                    for (int row = 0; row < 14; row++)
                    {
                        int[] pair = corridorBanks[world - 1][row];
                        CorridorBankAudit.Add($"C={world} row={row} {pair[0]:x8}/{pair[1]:x8}");
                    }
                }
                catch (Exception ex)
                {
                    CorridorBankAudit.Add($"C={world} BANK ERROR: {ex.Message}");
                    // Keep the confirmed opening pieces, but do not fabricate a
                    // wall in a walkable view when a resource cannot be resolved.
                    if (world == 1)
                    {
                        var partial = new int[14][];
                        partial[10] = new[] { 0x0100022d, 0x0100008d };
                        partial[11] = new[] { 0x0100022d, 0x0100013f };
                        partial[12] = new[] { 0x01000176, 0x0100007b };
                        partial[13] = new[] { 0x01000176, 0x01000128 };
                        corridorBanks[0] = partial;
                    }
                }
            }
            Rebuild(state);
            ActiveOpeningPlacements = EventRoom.Count(x => x.Kind == 1 && x.ObjectId >= 0);
            // Active placement count reflects authored visibility bytes; record it in the startup audit.
        }

        public void Rebuild(Orphan3GameState state)
        {
            BuildCorridor(state);
            EventRoom.Clear();
            EventRoom.AddRange(EventBackdrop(tables, state.World, state.Event));
            int[][] pairs = tables.Matrix("a.b.[[I");
            foreach (int[] row in tables.Cube("b.a.[[[S")[state.Event])
            {
                if (row.Length != 9) throw new InvalidDataException("Invalid event placement.");
                if ((row[7] != 0 && row[7] != state.Scenario) || (row[8] != 0 && row[8] != state.World)) continue;
                int id = row[0];
                if (state.Acquired[id] || state.ObjectB[id] != 0) continue;
                AddObject(EventRoom, "Event object ", id, pairs[id], row.Skip(1).Take(6).ToArray(), 1);
                // First native object-state byte is a candidate animation group.
                // Restrict this provisional mapping to the two reported recipes;
                // a complete native live-object animation binding is still pending.
                if ((state.Event == 1 && id == 18 || state.Event == 10 && (id == 31 || id == 37)) && state.ObjectAChanged[id])
                    EventRoom[EventRoom.Count - 1].PreferredGroup = state.ObjectA[id];
            }
            // Event 20 has no authored ammunition sprite. The bench (95)
            // retains its native interaction and finite ammunition grant (rule 15).
        }

        public void PrepareCombatCorridor(Orphan3GameState state)
        {
            BuildCorridor(state, (state.Facing + 2) % 4);
        }

        private void BuildCorridor(Orphan3GameState state, int facingOverride = -1)
        {
            int facing = facingOverride >= 0 ? facingOverride : state.Facing;
            Corridor.Clear();
            CorridorError = "";
            if (state.Area < 26 || state.Area > 56) return;
            int[][] origins = tables.Matrix("k.b.[[S");
            var bank = corridorBanks[state.World - 1];
            var missing = new List<int>();
            foreach (int row in Orphan3CorridorPlans.BackdropRows(state.Area, facing))
            {
                if (bank == null || bank[row] == null)
                {
                    missing.Add(row);
                    continue;
                }
                int anchorRow = DeepAnchorRow(row, UseCorrectedDeepAnchors);
                Corridor.Add(Layer("Backdrop " + row, bank[row][0], bank[row][1], origins[anchorRow][0], origins[anchorRow][1]));
            }
            if (missing.Count > 0)
                CorridorError = "Unresolved corridor backdrop rows: " + string.Join(",", missing) + ". See corridor_audit.txt.";

            int primary = tables.Matrix("k.a.[[S")[state.Area - 26][facing];
            int secondary = tables.Matrix("k.c.[[S")[state.Area - 26][facing];
            var primaryPairs = tables.Array("a.c.[[I");
            var primaryPlacements = tables.Array("k.d.[[S");
            var secondaryPairs = tables.Array("a.a.[[I");
            var secondaryPlacements = tables.Array("k.b.[[[S");
            foreach (var placement in Orphan3CorridorPlans.Placements(state.Area, facing))
            {
                int id = placement.VisualId;
                int[] pair, position;
                int hit;
                if (placement.Kind == 0)
                {
                    if (id < 0 || id >= primaryPairs.Length || placement.Index >= primaryPlacements.Length) continue;
                    pair = ReadRow(primaryPairs[id]);
                    position = ReadRow(primaryPlacements[placement.Index]);
                    hit = primary;
                }
                else
                {
                    int index = id - 145;
                    if (index < 0 || index >= secondaryPairs.Length || index / 7 >= secondaryPlacements.Length) continue;
                    // Map and its perspective variants share the same ownership gate.
                    if (index / 7 == 3 && state.HasItem(121)) continue;
                    if (!(secondaryPlacements[index / 7] is object[] variants) || placement.Index >= variants.Length) continue;
                    pair = ReadRow(secondaryPairs[index]);
                    position = ReadRow(variants[placement.Index]);
                    hit = secondary;
                }
                if (pair.Length < 2 || pair[0] < 0 || pair[1] < 0 || position.Length < 6) continue;
                AddObject(Corridor, placement.Kind == 0 ? "Primary visual " : "Secondary visual ", id, pair, position, placement.Kind);
                Corridor[Corridor.Count - 1].ObjectId = hit;
            }
        }

        private static void AddObject(List<Orphan3SceneLayer> target, string label, int id, int[] pair, int[] placement, int kind)
        {
            if (placement.Length < 6) return;
            var layer = Layer(label + id, pair.Length > 0 ? pair[0] : -1, pair.Length > 1 ? pair[1] : -1, placement[0], placement[1]);
            layer.ObjectId = id;
            layer.VisualId = id;
            layer.Kind = kind;
            layer.HitBounds = placement.Skip(2).Take(4).ToArray();
            target.Add(layer);
        }

        public static Orphan3SceneLayer Hit(IList<Orphan3SceneLayer> layers, int x, int y)
        {
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                var layer = layers[i];
                var b = layer.HitBounds;
                if (layer.ObjectId >= 0 && b != null && b.Length == 4 && b[0] >= 0 &&
                    x >= b[0] && x <= b[1] && y >= b[2] && y <= b[3]) return layer;
            }
            return null;
        }

        public static List<Orphan3SceneLayer> EventBackdrop(Orphan3ClassTables tables, int world, int eventId)
        {
            if (world != 1 && world != 2) throw new ArgumentOutOfRangeException(nameof(world));
            string bank = world == 1 ? "b.a." : "b.b.";
            var pairs = tables.Array(bank + "[[I");
            var anchors = tables.Array(bank + "[[S");
            if (eventId < 0 || eventId >= pairs.Length || eventId >= anchors.Length)
                throw new InvalidDataException("Event backdrop index outside table.");
            return DecodeBackdrop(eventId, world, ReadRow(pairs[eventId]), ReadRow(anchors[eventId]));
        }

        private static int[] ReadRow(object row)
        {
            return row == null ? new int[0] : ((object[])row).Cast<int>().ToArray();
        }

        internal static List<Orphan3SceneLayer> DecodeBackdrop(int eventId, int world, int[] pairs, int[] anchors)
        {
            if (pairs.Length % 2 != 0 || anchors.Length != pairs.Length)
                throw new InvalidDataException($"Event {eventId}, C={world}: mismatched backdrop pair/anchor counts ({pairs.Length}/{anchors.Length}).");
            var layers = new List<Orphan3SceneLayer>();
            for (int i = 0; i < pairs.Length; i += 2)
            {
                if (pairs[i] < 0 || pairs[i + 1] < 0)
                    throw new InvalidDataException($"Event {eventId}, C={world}, pair {i / 2}: negative backdrop ID.");
                layers.Add(Layer("Event base " + i / 2, pairs[i], pairs[i + 1], anchors[i], anchors[i + 1]));
            }
            return layers;
        }

        private static Orphan3SceneLayer Layer(string name, int sprite, int animation, int x, int y)
        {
            return new Orphan3SceneLayer { Label = name, Descriptor = sprite, Animation = animation, X = x, Y = y };
        }
    }

    public sealed class Orphan3GameRuntime
    {
        public Orphan3ResourceDatabase Resources { get; }
        public Orphan3LocalizationDatabase Localization { get; }
        public Orphan3ClassTables Tables { get; }
        public Orphan3RuleDatabase Rules { get; }
        public Orphan3VisualDatabase Visuals { get; }
        public Orphan3Exploration Exploration { get; }
        private Orphan3AssetCatalog assets;
        public Orphan3AssetCatalog Assets => assets ?? (assets = new Orphan3AssetCatalog(this));
        public Orphan3GameState State { get; }
        public Orphan3RoomRuntime Room { get; }
        public int[][] OpeningNarrative { get; }
        public string LogDirectory { get; }
        public string DataRoot { get; }
        public Orphan3CheckpointStore Checkpoints { get; }
        public Orphan3GameRuntime(string root, string language)
        {
            DataRoot = root;
            LogDirectory = Path.Combine(root, "log", "sh3", "foundation");
            Directory.CreateDirectory(LogDirectory);
            Resources = new Orphan3ResourceDatabase(root);
            Localization = new Orphan3LocalizationDatabase(root, language);
            Tables = Orphan3ClassTables.Load(root);
            Rules = new Orphan3RuleDatabase(Tables);
            State = new Orphan3GameState();
            State.Reset(Tables);
            Room = new Orphan3RoomRuntime(Tables, State);
            Visuals = new Orphan3VisualDatabase(Resources);
            Exploration = new Orphan3Exploration(this);
            Checkpoints = new Orphan3CheckpointStore(root);
            // Read sequence 4 from the local extracted initializer and verify the
            // independently traced speaker/text identities before presenting it.
            var sequence = (object[])Tables.Array("GameMidlet.a.[[[I")[4];
            OpeningNarrative = sequence.Select(row => ((object[])row).Cast<int>().ToArray()).ToArray();
            int[] expected = {483,198,482,199,483,200};
            if (OpeningNarrative.Length != 3 || OpeningNarrative.Any(row => row.Length != 2) ||
                !OpeningNarrative.SelectMany(row => row).SequenceEqual(expected))
                throw new InvalidDataException("Unexpected opening sequence 4.");
            File.WriteAllText(Path.Combine(LogDirectory, "indexed_tables.json"), Tables.ToJson());
            File.WriteAllText(Path.Combine(LogDirectory, "locale-" + Localization.Language + ".csv"), Localization.Csv(), new UTF8Encoding(true));
            var audit = new StringBuilder();
            audit.AppendLine($"Resources: {Resources.Count}; tables: {Tables.Count}; rules: {Rules.Rules.Length}; operations: {Rules.OperationCount}");
            audit.AppendLine($"Areas: {Room.AreaCount}; events: {Room.EventCount}; opening eligible placements: {Room.ActiveOpeningPlacements}");
            audit.AppendLine("Fresh state: B=C=D=1, area 30, facing 1, event 0, health 100, item 118.");
            audit.AppendLine("Secondary descriptions C=1: " + string.Join(",",Tables.SecondaryDescriptions(1)));
            audit.AppendLine("Secondary descriptions C=2: " + string.Join(",",Tables.SecondaryDescriptions(2)));
            foreach (string tail in Rules.TrailingWords) audit.AppendLine(tail);
            foreach (var layer in Room.Corridor.Concat(Room.EventRoom))
                audit.AppendLine($"{layer.Label}: sprite={layer.Descriptor:x8} animation={layer.Animation:x8} origin={layer.X},{layer.Y} bounds={string.Join(",", layer.HitBounds ?? new int[0])}");
            File.WriteAllText(Path.Combine(LogDirectory, "foundation.txt"), audit.ToString());
            WriteRenderAudit();
            WriteCorridorAudit();
            WriteRuleAudit();
            try { WriteObjectNameAudit(); }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(LogDirectory, "object_name_audit.txt"), "Audit failed: " + ex); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            try { WritePictureAudit(); }
            catch (Exception ex)
            {
                // Supplemental investigation must never prevent the game from starting.
                try { File.WriteAllText(Path.Combine(LogDirectory, "picture_audit.txt"), "Audit failed: " + ex); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private void WriteCorridorAudit()
        {
            var audit = new StringBuilder("Orphan 3 0.2.3 corridor view plans / resource banks / group-zero draw commands\n");
            var originalAnchors = Tables.Matrix("k.b.[[S");
            for (int row = 0; row < originalAnchors.Length; row++)
            {
                int used = Orphan3RoomRuntime.DeepAnchorRow(row, Room.UseCorrectedDeepAnchors);
                audit.AppendLine($"Backdrop {row}: table anchor {string.Join(",", originalAnchors[row])}; used row {used}: {string.Join(",", originalAnchors[used])}");
            }
            foreach (string line in Room.CorridorBankAudit) audit.AppendLine(line);
            var sizes = new Dictionary<int, int[]>();
            int validated = 0, failures = 0, forward = 0;
            var fixture = new Orphan3GameState();
            fixture.Reset(Tables);
            for (int world = 1; world <= 2; world++)
            {
                fixture.World = world;
                for (int area = 26; area <= 56; area++)
                {
                    fixture.Area = area;
                    fixture.Layout = area < 45 ? 1 : area < 51 ? 2 : 3;
                    for (int facing = 0; facing < 4; facing++)
                    {
                        fixture.Facing = facing;
                        string context = $"C={world} D={fixture.Layout} area={area}/{facing}";
                        try
                        {
                            Room.Rebuild(fixture);
                            bool canForward = Orphan3Exploration.CanStep(Tables, fixture);
                            if (world == 1 && canForward) forward++;
                            audit.AppendLine(context + " forward=" + canForward + " plan=" + Orphan3CorridorPlans.Plan(area, facing));
                            if (!string.IsNullOrEmpty(Room.CorridorError)) { failures++; audit.AppendLine("ERROR " + Room.CorridorError); }
                            foreach (var layer in Room.Corridor)
                                AuditLayer(layer, context, audit, sizes, ref validated, ref failures, true);
                        }
                        catch (Exception ex) { failures++; audit.AppendLine("ERROR " + context + ": " + ex.Message); }
                    }
                }
            }
            Room.Rebuild(State);
            audit.AppendLine($"Directed forward moves: {forward} (expected 54); validated layers: {validated}; failed: {failures}");
            File.WriteAllText(Path.Combine(LogDirectory, "corridor_audit.txt"), audit.ToString());
        }

        private void WriteRuleAudit()
        {
            var audit = new StringBuilder("Orphan 3 0.3.21 — counted native rule operations and reward sources\n");
            string[] sections = { "triggers", "gates", "effects" };
            for (int i = 0; i < Rules.Rules.Length; i++)
            {
                audit.AppendLine("Rule " + i + (Orphan3Exploration.IsRewardRule(Rules.Rules[i]) ? " [one-time reward source]" : ""));
                for (int j = 0; j < 3; j++)
                    audit.AppendLine("  " + sections[j] + ": " + string.Join(" | ", Rules.Rules[i][j].Select(x => "[" + string.Join(",", x) + "]")));
            }
            var auditedObjects = new HashSet<int>(new[] { 18, 19, 31, 37, 47, 85, 95, 98, 143, 144 });
            int rewardRules = 0;
            foreach (var rule in Rules.Rules)
            {
                if (Orphan3Exploration.IsRewardRule(rule)) rewardRules++;
                foreach (var trigger in rule[0])
                    if (trigger[0] == 4 && trigger[1] >= 0 && trigger[1] < State.Acquired.Length) auditedObjects.Add(trigger[1]);
                foreach (var effect in rule[2])
                    if ((effect[0] == 2 || effect[0] == 3 || effect[0] == 7 || effect[0] == 8) && effect[1] >= 0 && effect[1] < State.Acquired.Length) auditedObjects.Add(effect[1]);
            }
            audit.AppendLine($"Total rules: {Rules.Rules.Length}; reward-bearing rules: {rewardRules}; related objects/items: {auditedObjects.Count}");
            foreach (int id in auditedObjects.OrderBy(x => x))
            {
                audit.AppendLine($"Object {id}: default state {State.ObjectA[id]},{State.ObjectB[id]}");
                foreach (string key in new[] { "a.a.[[S", "a.b.[[S", "a.c.[[S", "a.d.[[S" })
                {
                    object[] rows = Tables.Array(key);
                    if (id >= rows.Length || !(rows[id] is object[] values)) continue;
                    audit.AppendLine("  " + key + ": " + string.Join(" | ", values.Cast<int>().Select(v => v + ": " + Localization.Resolve(v).Replace("\n", " / "))));
                }
                try
                {
                    int[] pair = Tables.Matrix("a.b.[[I")[id];
                    if (pair.Length < 2 || pair[0] < 0 || pair[1] < 0) continue;
                    var sprite = Visuals.Sprite(pair[0]);
                    var animation = Visuals.Animation(pair[1]);
                    audit.AppendLine($"  sprite {pair[0]:x8} animation {pair[1]:x8} png {sprite.PngId:x8} groups {animation.Groups.Length}");
                    for (int group = 0; group < animation.Groups.Length; group++)
                        audit.AppendLine($"    group {group}: " + string.Join(" | ", animation.Groups[group].Frames.Select(f => string.Join(",", f))));
                }
                catch (Exception ex) { audit.AppendLine("  Visual audit: " + ex.Message); }
            }
            File.WriteAllText(Path.Combine(LogDirectory, "rule_audit.txt"), audit.ToString());
        }

        private void WriteObjectNameAudit()
        {
            int[] names = Tables.Vector("a.a.[S");
            int[][][] events = Tables.Cube("b.a.[[[S");
            var audit = new StringBuilder("Orphan 3 native object name audit (0.3.23)\n");
            audit.AppendLine("Scene objects and item names; corridor-specific labels use HotspotName separately.");
            for (int id = 0; id < names.Length; id++)
            {
                int resolved = Orphan3Descriptions.NameId(names, id);
                string status = resolved < 0 ? "UNRESOLVED" : resolved != names[id] ? "LOCALIZED ALIAS" : "NATIVE";
                string label = resolved < 0 ? "" : Localization.Resolve(resolved).Replace("\n", " / ");
                audit.AppendLine($"Object {id}: native LOC {names[id]}, resolved LOC {resolved}, {status}, {label}");
                if (resolved == names[id] && resolved >= 0) continue;
                for (int eventId = 0; eventId < events.Length; eventId++)
                {
                    foreach (int[] row in events[eventId])
                    {
                        if (row.Length != 9 || row[0] != id) continue;
                        bool hit = row[3] >= 0 && row[4] >= row[3] && row[6] >= row[5];
                        bool point = hit && (row[3] == row[4] || row[5] == row[6]);
                        string kind = !hit ? "decorative" : point ? "degenerate hit bounds" : "interactable";
                        audit.AppendLine($"  Event {eventId}: {kind}, bounds {row[3]},{row[4]},{row[5]},{row[6]}, chapter {row[7]}, world {row[8]}");
                    }
                }
            }
            File.WriteAllText(Path.Combine(LogDirectory, "object_name_audit.txt"), audit.ToString());
        }

        private void WritePictureAudit()
        {
            var audit = new StringBuilder("SH3 picture and narrative investigation (local original data)\n");
            foreach (int index in new[] { 4, 5, 6, 7, 8 })
            {
                audit.AppendLine("Sequence " + index);
                foreach (object row in (object[])Tables.Array("GameMidlet.a.[[[I")[index])
                    audit.AppendLine("  " + string.Join(" | ", ((object[])row).Cast<int>().Select(i => i + ": " + Localization.Resolve(i).Replace("\n", " / "))));
            }
            audit.AppendLine(Tables.PictureMethodAudit());
            File.WriteAllText(Path.Combine(LogDirectory, "picture_audit.txt"), audit.ToString());
        }

        private void WriteRenderAudit()
        {
            var audit = new StringBuilder("Orphan 3 0.1.1 — 360x320 reference, scene origin 0,0\n");
            var sizes = new Dictionary<int, int[]>();
            int validated = 0, failures = 0;
            for (int world = 1; world <= 2; world++)
            {
                int bankCount = 0;
                for (int eventId = 0; eventId < Room.EventCount; eventId++)
                {
                    try
                    {
                        var layers = Orphan3RoomRuntime.EventBackdrop(Tables, world, eventId);
                        bankCount += layers.Count;
                        foreach (var layer in layers)
                            AuditLayer(layer, $"C={world} event={eventId}", audit, sizes, ref validated, ref failures, false);
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        audit.AppendLine($"ERROR C={world} event={eventId}: {ex.Message}");
                    }
                }
                audit.AppendLine($"C={world} backdrop pairs: {bankCount} (research expected {(world == 1 ? 68 : 116)})");
            }
            foreach (var layer in Room.EventRoom)
                AuditLayer(layer, "opening bedroom", audit, sizes, ref validated, ref failures, true);
            foreach (var layer in Room.Corridor)
                AuditLayer(layer, "opening fixed view", audit, sizes, ref validated, ref failures, true);
            audit.AppendLine($"Validated layer checks: {validated}; failed: {failures}");
            File.WriteAllText(Path.Combine(LogDirectory, "render_audit.txt"), audit.ToString());
        }

        private void AuditLayer(Orphan3SceneLayer layer, string context, StringBuilder audit,
            Dictionary<int, int[]> sizes, ref int validated, ref int failures, bool details)
        {
            string label = $"{context} {layer.Label} {layer.Descriptor:x8}/{layer.Animation:x8}";
            if (layer.Descriptor < 0 || layer.Animation < 0)
            {
                if (details) audit.AppendLine(label + " has no drawable pair.");
                return;
            }
            try
            {
                var sprite = Visuals.Sprite(layer.Descriptor);
                var animation = Visuals.Animation(layer.Animation);
                if (!sizes.TryGetValue(sprite.PngId, out var size))
                {
                    size = Orphan3Compositor.PngSize(Resources.Read(sprite.PngId, "png"));
                    sizes.Add(sprite.PngId, size);
                }
                for (int group = 0; group < animation.Groups.Length; group++)
                {
                    var commands = Orphan3Compositor.Compose(layer, sprite, animation, group, true);
                    foreach (var part in commands)
                    {
                        Orphan3Compositor.ValidateCrop(part, size[0], size[1]);
                        if (details && group == 0)
                            audit.AppendLine($"{label} group={group} frame={part.Frame} png={sprite.PngId:x8} crop={part.SourceX},{part.SourceY},{part.SourceWidth},{part.SourceHeight} raw={part.RawTransform} midp={part.Transform} destination={part.X},{part.Y},{part.Width},{part.Height}");
                    }
                }
                validated++;
            }
            catch (Exception ex)
            {
                failures++;
                audit.AppendLine("ERROR " + label + ": " + ex.Message);
            }
        }
    }
}
