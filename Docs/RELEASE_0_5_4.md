# Experimental 0.5.4 — puzzle input and checkpoint polish

Changes are based on the 0.5.3 ControllerPrompts source overlay. Install over the existing project, preserving scene, ScriptBootstrap Inspector values, existing .meta files, dependencies, imported resources, saves, mods and preferences. No save schema migration or original game-resource changes are required.

## Controller cursor alignment hotfix

- Orphan 3 explicitly maps the virtual cursor between screen pixels, the scaled panel and the clipped room group. Rendering, hover and directional snap targets now use the same transform. The title's separate scale, nested audio controls, scroll offsets and the fallback cross are included.
- Restored the missing SilentHillPort.Core import in Orphan3RoomPreview.Presentation.cs. Existing cursor calibration offsets, mouse input, gameplay and save data are unchanged.
- The first two titles retain the previous mouse/controller conversion. Version remains 0.5.4.

Hotfix verification in Unity: hover the map pickup with the controller, compare the F8 pointer-position marker against the cursor tip, open and confirm the interaction selector, check free aiming and puzzle snapping, and repeat after resizing the Game view. Switch back to the mouse and check the same targets. Check title and pause controls and Advanced Audio. These runtime checks have not been executed here.

## Changes

- Puzzle directional navigation: left stick/D-pad select a nearby valid control in the requested direction; right stick remains free. Direction does not activate a control. Both sticks still aim in combat. When carrying a paper piece, either stick moves it continuously; snapping resumes after dropping it. Existing keyboard shortcuts, including the scalpel direction controls, remain keyboard-only.
- Orphan 3 interaction selector: explicit action focus survives the release of the stick/D-pad; A/Cross confirms, B/Circle cancels, and the right stick returns to free targeting. Both native and borrowed selector layouts use their actual action positions. Down has no action on a three-option selector.
- Title Continue: a read-only preview displays the saved character and room/area ID before the existing restore path runs. Cancel leaves save files and the active runtime unchanged. The first two titles share the same primary/backup validation path for preview and restore. Orphan 3 validates its existing binary checkpoint and corridor anchor. Friendly room names are not guaranteed by currently imported data; the stored ID is shown rather than guessed.
- Nameplate puzzle: eligible direct-action controls take precedence over overlapping interaction regions; known direct controls cannot be mistaken for the synthesized exit. Focus is no longer discarded each frame merely because no interaction menu has opened in this room. This is a targeted input-routing correction, not a confirmed diagnosis of the original first-entry report. If it persists, reproduce from a fresh first entry and provide the relevant NAMEPLATE INPUT and ROOM PASS lines in room_trace.txt.
- Orphan 2 native frame: assemble existing tiles into one cached texture at logical pixel boundaries before display scaling. Only small, near-white or transparent regions connected to the outward corner are made transparent; ambiguous/customized corners are preserved. The white interior, borrowed notebook frame, original files and graphics overrides remain intact.
- Default English gamepad tutorial templates now explain puzzle snapping. Existing user override INIs are intentionally not overwritten; update the old tutorial line manually if a local copy overrides the new default.

The Room 1 code lock is intentionally unchanged.

## Unity acceptance checklist (not executed here)

- Compile Unity 6000.4.11f1 with Both active input handling and Input System installed, then compile with legacy-only handling.
- Start a title with no checkpoint, a valid checkpoint, a broken primary with a valid backup (first two titles), and an invalid checkpoint. Verify Continue eligibility/error reporting. Cancel using B/Circle, mouse, and Escape; compare save bytes before and after cancel. Confirm and check character/location. Combat retry should still restore directly without showing the title confirmation.
- In each title, use left stick and D-pad to focus puzzle buttons; confirm with A/Cross. Check diagonal intent, repeated neutral/deflection, free right-stick movement, disabled or covered controls, resized window, simultaneous A/direction, transitions, and no movement/turn/keyboard puzzle shortcuts from controller focus.
- Test paper pickup, movement with either stick, rotate/drop, and resuming snap, including covered pieces. Check occupied/empty socket eligibility, phone lockout, keypad, clock, vessels, elevator and puzzle exits.
- Enter the Orphan 2 nameplate puzzle for the first time, click all available direct controls with mouse/controller, exit/reenter, and compare. Check both original and borrowed interfaces. If necessary capture the diagnostic above.
- In Orphan 3 open the selector from an object near each viewport edge. Test all three directions, down, A/Cross, B/Circle, held direction at entry, free right-stick movement, and switching to mouse/keyboard; repeat with borrowed interface and fallback.
- Verify the native Orphan 2 dialogue/HUD border at multiple aspect ratios and fractional scales, including disabled and highlighted panels, all palette options and custom replacement tiles. Check white interior and transparent exterior corners; check Orphan 1/native and borrowed notebook frames for regressions.
- Retest inventory examination/target persistence, HUD/sidebar layout, controller prompt styles and audio hooks from 0.5.3.

Source-only package: actual Unity compilation, gamepad hardware testing, save loading with imported data, screenshot comparison and gameplay verification require the local Unity project. No test game files are included.
