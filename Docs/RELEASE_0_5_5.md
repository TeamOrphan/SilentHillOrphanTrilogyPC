# Experimental 0.5.5 — controller and puzzle polish

Source overlay based on 0.5.4 ControllerCursorFix. Preserve the configured Unity scene, script metadata, Inspector values, packages, imported game data, saves, mods and overrides. No original game assets or original text are added.

## Changes

- Use native interaction highlights in Orphan 3 rather than adding a second yellow focus rectangle (fallback outline only when the native highlight is missing). Remove the idle hover-name label; retain the object name above the open interaction selector.
- Procedural combat radio static defaults to off. Existing explicitly saved choices, the setting and replacement-audio hooks remain available.
- Paper puzzle: A/Cross pickup/drop, RB/R1 rotate a held piece, B/Circle back, directional focus when no piece is held and either stick to move a held piece. Controller prompts replace the mouse instructions and footer actions in gamepad mode. Remove redundant Confirm for both input devices; existing solved-placement validation is unchanged.
- Elevator: up/down selects the highlighted floor, A/Cross confirms and B/Circle backs out. Hide the generic virtual cursor in this context; preserve mouse and keyboard selection.
- Numerical puzzle: fit imported clue text within the upper note; place the display and dial within the available area; center the numeric entry and place PC digit buttons in their own column. Add Delete (X/Square, Backspace/Delete or the mouse button) and controller confirmation (Y/Triangle).
- Pearl puzzle: fit imported localized clue text within the note area. The port looks for a unique matching English-bank entry and resolves its numeric identifier in the selected language with existing overrides. No clue text is embedded. The ScriptBootstrap Inspector exposes an optional `orphan3PearlClueLocalizationIndex` (-1 = auto), for use if lookup fails. A diagnostic logs the matching identifier or a warning. Automatic detection requires real imported data to verify.
- Orphan 3 exploration reload: a 0.75-second delay, progress indicator for the relevant equipped weapon and a single ammo transfer when the timer expires. Additional requests during reload are ignored; changes to weapon, world, scenario, combat or puzzle context cancel the pending transfer. The existing combat reload path, handgun limit (15) and shotgun limit (5) are not changed.
- Enemy alignment: trial shared +25 logical-pixel vertical offset for regular enemy categories (1–3), extending the previous elevator adjustment to other encounters. The pose transform also moves hit regions and pose-relative effects. The prior elevator ground line and the boss ground line are unchanged. Verify alive/attack/defeat frames and visual placement in Unity; this is not yet a verified native-game alignment.
- Launcher version 0.5.5.

## Unity acceptance checks (not run here)

1. Compile with Input System and Both active input handling, then legacy-only; import only your own game data.
2. Orphan 3: compare pointer position, hit regions and interaction highlights with both inputs and different aspect ratios. Object names should only appear above the open selector.
3. Paper puzzle: cycle focus, pick up, move with each stick, rotate, drop, exit, and solve by placement; check mouse R/right-click and no Confirm button. Check switching devices mid-puzzle.
4. Elevator: highlight and select all floors via D-pad/stick, cancel, then verify mouse selection. No small controller cross should appear.
5. Numeric note/readout: inspect fit in all installed languages, digit entry, delete (including partially entered, full, and empty values), PC controls and controller snap. Verify clue is readable and display/dial aren't clipped. Confirm correct/incorrect attempts behave as before.
6. Pearl note: check automatic lookup log and clue display in each language, verify socket placement/confirmation. If lookup is unavailable, use the imported localization index via the Inspector.
7. Reload: test via ammo HUD/R/RB and inventory, empty/full/partly loaded, zero/low reserve, repeated input, weapon switching, combat entry, checkpoint restore and pause. Ensure ammo changes once after 0.75 seconds, ammunition limits unchanged, and combat reload still works as before.
8. Recheck enemy alignment in Area 31 and other ordinary encounters, the elevator, and boss. Inspect weak-point alignment, attack/recoil and defeat frames. Repeat at different aspect ratios.
9. Verify radio static defaults off on a fresh preferences profile and explicitly saved on/off states are respected when applying presets.
10. Smoke-test Orphan 1 and 2, including controller navigation and their existing reload/puzzle behavior.

Unity compilation, physical controller testing, imported localization verification and visual/gameplay tests remain pending.
