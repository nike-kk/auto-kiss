# Test Checklist

Run the relevant checklist before publishing a release archive.

## Build validation

- Build KK and confirm `KK_AutoKiss.dll` is produced.
- Build KKS and confirm `KKS_AutoKiss.dll` is produced.
- Confirm that each release archive contains only its matching DLL and public user-facing files.
- Confirm that repository files do not contain developer-specific absolute paths.

## Basic loading

- Launch the target game with only the matching AutoKiss DLL.
- Confirm `AutoKiss v0.3.0 loaded` in `BepInEx/LogOutput.log`.
- Confirm the expected configuration filename.
- Confirm that `Enabled = false` releases plugin-owned kiss and gaze state.

## Mode behavior

- Aibu disabled by default.
- Houshi disabled by default.
- Sonyu enabled by default.
- Verify each mode after toggling its setting.

## Distance behavior

- Start near `StartDistance` using optical distance.
- End outside `EndDistance` after the configured grace.
- Test with a camera mod that changes FOV.
- Enable `UseWorldDistance` and verify the trigger metric.
- Verify behavior with the mouth slightly outside the viewport during an active kiss.

## Camera selection stability

- Enter an H scene and confirm the selected camera belongs to the gameplay/H-scene hierarchy rather than `Canvas/Camera` or another UI hierarchy.
- Start AutoKiss, move the gameplay camera far enough that the female mouth leaves the viewport, and wait longer than the camera rescan interval.
- Confirm the selected camera remains the same gameplay camera while it is still active.
- Return the camera to the mouth and confirm proximity can re-arm and start again without restarting the H scene.
- Confirm the candidate list in diagnostics shows full transform paths.
- If a camera mod genuinely activates a different gameplay `MainCamera`, confirm AutoKiss can switch to it.

## Mouth anchor resolution

- Confirm a normal character resolves `cf_J_MouthCavity` or `cf_J_MouthBase` when available.
- Test a character or head mod whose `o_tang` transform is visibly displaced from the lips.
- Confirm the diagnostics overlay does not report `o_tang` or `cf_J_Tang_*` as the mouth source.
- Confirm proximity still starts when the visible mouth satisfies the normal viewport, angle, and distance conditions.
- Confirm moving a tongue transform near the camera cannot by itself satisfy proximity conditions.
- If the overlay reports `head-relative fallback`, verify the fallback tracks the animated head and does not produce obvious off-screen triggers.

## Multi-partner scenes

- Enter a H scene with two female characters.
- Move the camera close to the first woman's mouth and confirm she becomes the selected proximity target.
- Move away from the first woman and clearly closer to the second woman's mouth.
- Confirm the selected target switches to the second woman without requiring the debug cycle shortcut.
- Keep both mouths at nearly the same apparent distance and confirm the selection does not rapidly oscillate.
- Repeat with `UseWorldDistance` both disabled and enabled.
- Confirm that a target switch releases any AutoKiss-owned active kiss before re-arming against the new mouth.

## AlwaysKiss

- Set `AlwaysKiss = true` while leaving `AutoKissEnabled = true`.
- In each enabled mode (Aibu, Houshi, Sonyu), confirm a kiss starts without moving the camera toward the female mouth.
- Move the camera far away, behind the character, outside the viewport, and through large FOV changes; confirm the kiss remains active.
- Change positions/animations and confirm the kiss remains active or is immediately reacquired after the game replaces the H action context, without requiring the proximity start envelope.
- Disable one of the per-mode settings and confirm AlwaysKiss does not start or maintain a kiss in that mode.
- In a multi-female scene, confirm the game-side kiss remains associated with the H scene's primary `hand` / `lstFemale[0]` female and does not switch merely because the camera moves closer to another woman.
- Set `AutoKissEnabled = false` while `AlwaysKiss = true` and confirm the automatic kiss stops; `AlwaysKiss` is not an independent master switch.
- Set `AlwaysKiss = false` again and confirm normal proximity entry/exit behavior returns.
- Exercise all four `FinishDuringAutoKiss` policies. For `AllowFinishAndStopKiss`, confirm AutoKiss reacquires the kiss after the finish sequence becomes safe again.
- Press the default `K` shortcut during an AlwaysKiss-owned action and confirm `AlwaysKiss` turns OFF and the current plugin-owned kiss is released immediately. Press it again and confirm `AlwaysKiss` turns ON.
- Assign `ToggleAibuKissModeKey`, toggle it during Aibu, and confirm disabling the dedicated Aibu mode releases an active dedicated Aibu kiss before the setting changes to the generic path.

## Finish policies

Test all four policies:

- allow finish and stop kiss;
- suppress finish and keep kiss;
- allow finish and keep kiss;
- random per finish.

Verify OLoop, sameW/sameS, inside/outside, and return to a normal animation.

## Position changes

- Begin AutoKiss.
- Change position while still inside the start envelope.
- Confirm that AutoKiss continues or immediately resumes.
- Change position outside the start envelope and confirm that AutoKiss does not force continuation.

## Dedicated Aibu kiss mode

Test this on both KK and KKS.

- Enable Aibu explicitly. With the default `UseAibuKissMode = true`, start an Aibu kiss without holding the physical left mouse button and confirm the dedicated Aibu kiss remains active.
- Confirm the start uses the normal game Aibu kiss camera and does not cycle repeatedly between kiss start and immediate cleanup.
- Set `UseAibuKissMode = false`, start another Aibu kiss, and confirm AutoKiss uses the generic trigger path rather than entering the dedicated Aibu kiss camera/held-mouth mode.
- While the dedicated Aibu kiss mode is active, confirm the game uses its normal Aibu kiss camera and does not immediately restore the pre-kiss camera merely because the mouse button is up.
- Move out of the proximity exit envelope with `AlwaysKiss = false` and confirm AutoKiss releases the continuation gate and the game exits the kiss normally.
- With `AlwaysKiss = true`, confirm the Aibu kiss remains active regardless of camera position when `UseAibuKissMode = true`.
- With `AlwaysKiss = true` and `UseAibuKissMode = false`, confirm the dedicated Aibu input/camera path is not used; the two settings remain independent.
- Exercise finish actions and position changes and confirm the continuation gate is released whenever AutoKiss yields or stops.
- In a multi-female scene, confirm only the primary AutoKiss-owned `HandCtrl` is affected.
- Disable `UseAibuKissMode` during an active dedicated Aibu kiss and confirm AutoKiss releases the current kiss so normal H-scene input can recover.

## Aibu recovery

- Start with no active Aibu item.
- Start with an active Aibu item.
- End AutoKiss normally and verify conservative restoration.
- Trigger a finish action and confirm that recovery does not overwrite the finish input.

## Compatibility

### SensibleH

- Not installed.
- Installed but disabled.
- `VrOnly` in a non-VR scene.
- Enabled with kiss support.
- Enabled with EyeNeck control.
- Test all `KissEngineProvider` and `GazeProvider` values.

### CyuNoVR

- Not installed.
- Installed and disabled.
- Installed and enabled.
- Confirm that AutoKiss does not control tongue or French-kiss presentation.

## Settings UI input safety

- Open BepInEx Configuration Manager while AutoKiss is armed in an H scene.
- Toggle `AlwaysKiss` from OFF to ON while the Configuration Manager window remains open. Confirm no new automatic kiss starts, the cursor remains usable in the settings UI, and settings/keyboard interaction is not disrupted by AutoKiss.
- If an AutoKiss-owned kiss is already active when Configuration Manager opens, confirm the kiss is released so the settings UI receives normal input.
- Close Configuration Manager and immediately transition to the game's own settings (`Config`) scene. Confirm AutoKiss does not reacquire a kiss during the transition or while the game settings are open.
- Return to the H scene and confirm acquisition resumes only after the short UI transition grace has elapsed.
- Repeat with `AlwaysKiss = false` while the camera is already inside the proximity start envelope; automatic acquisition must likewise wait until settings UI ownership is released.

## Performance regression

- In a populated H scene, leave AutoKiss enabled for several minutes without starting a kiss and confirm there is no regular sub-second or approximately one-second hitch.
- Repeat while moving the camera and changing positions; cached scene, target, action-bridge, and camera references should recover only when their underlying Unity objects actually change.
- Set `AutoKissEnabled = false` while leaving the plugin master switch enabled and confirm periodic scene/proximity/camera/compatibility/action-bridge work no longer causes visible hitching.
- Re-enable AutoKiss and confirm the cached context is rediscovered and normal proximity behavior resumes.
- Test with SensibleH absent and with CyuNoVR installed to exercise negative optional-type caching and cached compatibility configuration reads.
- Confirm ordinary play does not perform periodic full camera candidate rescans while the current gameplay camera remains valid.

## Debug behavior

- Confirm `ToggleAlwaysKissKey` defaults to `K` and all other shortcuts, including `ToggleAibuKissModeKey`, default to `Not Set`.
- Confirm the diagnostics overlay is initially disabled.
- Confirm debug-only entries are hidden when Debug Mode is disabled.
- Confirm no snapshot file is created.
