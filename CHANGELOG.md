Silent Hill: Orphan Trilogy PC Port — Experimental 0.5.5
This update introduces experimental controller support across the entire trilogy, alongside improvements to puzzle controls, interface presentation, localization, checkpoint management and general usability.
New features
Controller support
- Added experimental Xbox and PlayStation controller support across all three games.
- Added three input modes: Automatic, Mouse & Keyboard, and Gamepad.
- Added configurable analog stick sensitivity and deadzone.
- Added virtual cursor control using the right analog stick.
- Added movement and navigation using the left analog stick and D-pad.
- Enabled aiming with either analog stick during combat.
- Added directional snapping to interactable puzzle controls.
- Added directional quick-selection of interaction options.
- Added dedicated controller inputs for inventory, maps, weapon equipping, reloading and first aid.
- Added controller navigation throughout the launcher, menus and options screens.
Interface and accessibility
- Added Xbox and PlayStation button prompts throughout supported interfaces and tutorials.
- Added Colored and Monochrome button prompt styles.
- Replaced clickable dialogue and inventory buttons with contextual button prompts when using a controller.
- Added inline controller icons within tutorial and dialogue text.
- Added checkpoint confirmation showing the current character and saved room or area before continuing.
- Added a version indicator to the game launcher.
- Improved sidebar HUD scaling at narrower aspect ratios.
Modding and localization
- Moved hardcoded PC-specific tutorial text into editable localization override files.
- Added separate keyboard and controller tutorial variants.
- Added controller button graphics overrides through Overrides/shared/controller/.
- Added support for custom controller icon families through mods and loose overrides.
- Expanded dynamic localization placeholders for keyboard bindings and controller prompts.
- Preserved existing user localization overrides during updates.
- Added controller support, localization and audio hook documentation.
Game-specific improvements
Silent Hill: Orphan
- Added a configurable zoomed-in background view after opening the safe.
- Added Inspector controls for adjusting the solved-safe background crop.
- Improved interaction selection when using alternative interface styles.
Silent Hill: Orphan 2
- Improved direct interaction handling in the nameplate puzzle.
- Addressed white seams between dialogue and HUD frame segments.
- Added runtime transparency handling for the exterior corners of native interface frames without modifying original graphics.
Silent Hill: Orphan 3
- Corrected controller cursor coordinate alignment within scaled room views.
- Improved controller navigation through the interaction interface.
- Removed redundant rectangular highlights around investigation icons when native highlights are available.
- Moved interactable object names from the room hover display to the opened interaction interface.
- Added direct elevator floor selection using the left stick and D-pad.
- Added controller rotation controls to the paper fragment puzzle.
- Removed the redundant Confirm button from the paper fragment puzzle.
- Improved numerical puzzle layout, clue placement and digit alignment.
- Added a Delete action to numerical puzzle input.
- Added localized clue rendering to the pearl door puzzle.
- Added a 0.75-second reload delay outside combat, including a reload progress indicator.
- Adjusted regular enemy positioning to reduce floating appearances, with corresponding adjustments to weak-point positions and combat effects.
General fixes and improvements
- Examining an inventory item during a contextual item interaction now preserves the selected world object, allowing the player to return directly to attempting item use.
- Improved controller handling during tutorials, dialogue and cutscenes.
- Improved checkpoint validation and preview handling.
- Improved controller navigation through scrollable options menus.
- Disabled procedural combat radio static by default.
- Preserved existing saves, mods, configuration files and Inspector settings when updating.
Known issues
- Controller support remains experimental and requires further hardware and standalone-build testing.
- The system cursor may flicker or disappear in the standalone launcher.
- Some Orphan 3 enemy positions and puzzle layouts require additional visual verification.
- Automatic identification of the pearl door clue requires verification with imported game data.
- Some platform-specific controller layouts may require manual icon-family selection.
Updating from 0.3.2.5
Existing original game installations, checkpoints, mods and preferences should remain compatible. When building from source, install Unity's Input System package and set Active Input Handling to Both to enable controller support.
