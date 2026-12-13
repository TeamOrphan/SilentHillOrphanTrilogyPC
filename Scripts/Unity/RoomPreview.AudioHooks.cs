using UnityEngine;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private bool legacyAudioObserved, audioWasPause, audioWasOptions, audioWasMap, audioWasInventory;
        private bool audioWasSelector, audioWasTitle, audioWasDead, audioWasCombat, audioWasLanguage, audioWasDissolve;
        private string audioWasWorld;
        private string audioWasMapRoom, audioWasPuzzle, audioPresentationKind;
        private int audioWasPage, audioWasItem;
        private float audioScrollY, audioScrollAt;
        private long audioScrollRequest = -1;

        // Semantic selection keys replace the generic selection sound, not layer
        // an additional generic sound on top. State hooks below are independent.
        private string SemanticButtonHook(string text)
        {
            if (startMenu && !optionsOpen && text == T("New Game")) return "ui.menu.new";
            if (startMenu && !optionsOpen && text == T("Quit")) return "ui.menu.back";
            var request = runtime.Scheduler.Host.PendingUI;
            if (request != null)
            {
                if (text == T("Continue")) return "dialogue.advance";
                if (text == T("Skip Cutscene") || text == T("Skip Tutorial")) return "dialogue.skip";
                if (request.Opcode == 25) return "dialogue.choice.select";
            }
            return null;
        }

        private void ObserveLegacyAudio()
        {
            bool map = IsMapView;
            bool selector = target != null && !inventoryOpen;
            string puzzle = IsSequelPuzzle || PuzzleExitScript() != null ? runtime.RoomId : null;
            if (!startMenu && legacyAudioObserved)
            {
                string world = WorldKey();
                if (audioWasWorld != null && audioWasWorld != world)
                    audioPlayer.UIHook("world.enter." + world, "world.transition");
                bool dissolve = preparingRoom || dissolveRemaining > 0;
                if (dissolve != audioWasDissolve)
                    audioPlayer.UIHook(dissolve ? "transition.begin" : "transition.end");
                if (pauseOpen != audioWasPause) audioPlayer.UIHook(pauseOpen ? "ui.pause.open" : "ui.pause.close");
                if (map != audioWasMap) audioPlayer.UIHook(map ? "ui.map.open" : "ui.map.close");
                if (map && audioWasMap && runtime.RoomId != audioWasMapRoom) audioPlayer.UIHook("ui.map.floor." + runtime.RoomId);
                if (inventoryOpen && audioWasInventory)
                {
                    if (inventoryPage != audioWasPage) audioPlayer.UIHook("ui.inventory.page");
                    else if (selectedItem != audioWasItem) audioPlayer.UIHook("ui.inventory.select");
                }
                if (selector != audioWasSelector) audioPlayer.UIHook(selector ? "ui.interaction.open" : "ui.interaction.close");
                if (puzzle != audioWasPuzzle)
                {
                    if (audioWasPuzzle != null) audioPlayer.UIHook("puzzle." + audioWasPuzzle + ".close", "puzzle.close");
                    if (puzzle != null) audioPlayer.UIHook("puzzle." + puzzle + ".open", "puzzle.open");
                }
                if (runtime.Combat.PlayerDead && !audioWasDead) audioPlayer.UIHook("combat.player.death");
                if (runtime.Combat.Active != audioWasCombat) audioPlayer.UIHook(runtime.Combat.Active ? "combat.enter" : "combat.exit");
            }
            if (legacyAudioObserved && languageOpen != audioWasLanguage)
                audioPlayer.UIHook(languageOpen ? "ui.language.open" : "ui.language.close");
            if (legacyAudioObserved && optionsOpen != audioWasOptions) audioPlayer.UIHook(optionsOpen ? "ui.options.open" : "ui.options.close");
            if (startMenu && (!legacyAudioObserved || !audioWasTitle)) audioPlayer.UIHook("ui.menu.open");
            var request = runtime.Scheduler.Host.PendingUI;
            if (request == null || startMenu)
            {
                if (audioPresentationKind != null) audioPlayer.UIHook(audioPresentationKind + ".close");
                audioPresentationKind = null;
                audioScrollRequest = -1;
            }
            else
            {
                if (audioScrollRequest == request.Id && Mathf.Abs(dialogueScroll.y - audioScrollY) > .1f && Time.unscaledTime >= audioScrollAt)
                {
                    audioPlayer.UIHook(IsDocumentPage(request) ? "doc.scroll" : "dialogue.scroll");
                    audioScrollAt = Time.unscaledTime + .15f;
                }
                audioScrollRequest = request.Id;
                audioScrollY = dialogueScroll.y;
            }
            legacyAudioObserved = true;
            audioWasPause = pauseOpen; audioWasOptions = optionsOpen; audioWasMap = map;
            audioWasInventory = inventoryOpen; audioWasSelector = selector; audioWasTitle = startMenu;
            audioWasDead = runtime.Combat.PlayerDead; audioWasCombat = runtime.Combat.Active;
            audioWasMapRoom = runtime.RoomId; audioWasPuzzle = puzzle;
            audioWasPage = inventoryPage; audioWasItem = selectedItem;
            audioWasWorld = startMenu ? null : WorldKey();
            audioWasDissolve = preparingRoom || dissolveRemaining > 0;
            audioWasLanguage = languageOpen;
        }
    }
}
