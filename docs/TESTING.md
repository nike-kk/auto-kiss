# Test Checklist

Run the relevant checks before publishing a release archive. Tests that depend on game internals should be exercised on both KK and KKS where practical.

## 1. Build and package validation

- Build KK and confirm `KK_AutoKissFlow.dll` is produced.
- Build KKS and confirm `KKS_AutoKissFlow.dll` is produced.
- Confirm each release archive contains only the matching DLL and public user-facing files.
- Confirm the release build/package guard reports no developer-specific absolute paths in the DLL.
- Confirm the expected config filename is created for each target.

## 2. Loading and defaults

- Launch the target game with the matching AutoKiss Flow DLL and confirm `AutoKiss Flow v0.5.0 loaded` appears in `BepInEx/LogOutput.log`.
- Confirm `Enabled = false` releases plugin-owned kiss and gaze state.
- Confirm the default mode switches are Aibu OFF, Houshi OFF, Sonyu ON.
- Confirm `ToggleAlwaysKissKey` defaults to `K`; the other normal shortcuts default to `Not Set`.
- Confirm Debug Mode and the diagnostic overlay are initially disabled and debug-only entries are hidden.

## 3. Proximity mode

### Distance and continuation

- With `AlwaysKiss = false`, enter the start envelope and confirm a kiss begins only after the configured entry hold.
- Move beyond `EndDistance` and confirm the kiss ends after the configured exit grace.
- Test with a camera mod that changes FOV and verify optical-distance behavior remains stable.
- Enable `UseWorldDistance` and verify entry/continuation use the intended metric.
- Change H positions while still satisfying the start conditions and confirm AutoKiss continues or immediately resumes without requiring a separate leave-and-re-enter cycle.
- Change position while outside the start envelope and confirm AutoKiss does not force continuation.

### Camera stability

- Confirm the selected camera belongs to the gameplay/H-scene hierarchy rather than a `Canvas`/UI hierarchy.
- Move the female mouth off-screen while the selected gameplay camera remains valid; confirm AutoKiss does not switch to an unrelated live camera merely because the mouth is no longer visible.
- Return the camera to the mouth and confirm normal re-arming works without restarting the H scene.
- If a camera mod genuinely activates a stronger gameplay `MainCamera`, confirm AutoKiss can switch to it.

### Mouth anchor and multi-partner targeting

- Confirm a normal character resolves `cf_J_MouthCavity` or `cf_J_MouthBase` when available.
- Test a character/head mod with a displaced tongue and confirm `o_tang` / `cf_J_Tang_*` are not used as proximity anchors.
- If the diagnostic source is `head-relative fallback`, confirm the fallback tracks the animated head without obvious false triggers.
- In a two-female scene, move clearly closer to each mouth in turn and confirm the proximity target follows the closer valid target.
- Keep both mouths at nearly equal apparent distance and confirm target selection does not rapidly oscillate.
- Confirm switching targets releases any current AutoKiss-owned kiss before re-arming.

## 4. AlwaysKiss and finish behavior

- Set `AlwaysKiss = true` with `AutoKissEnabled = true` and confirm enabled modes can start without camera proximity.
- Move the camera far away, behind the character, outside the viewport, and through large FOV changes; confirm the owned kiss remains active.
- Change positions/animations and confirm the kiss remains active or is reacquired as soon as the replaced H action context is safe.
- Disable a per-mode switch and confirm AlwaysKiss does not operate in that mode.
- In a multi-female scene, confirm AlwaysKiss remains associated with the H scene's primary `hand` / `lstFemale[0]` partner rather than camera-driven target switching.
- Set `AutoKissEnabled = false` while `AlwaysKiss = true` and confirm the automatic kiss stops.
- Press the default `K` shortcut during an AlwaysKiss-owned action and confirm it turns AlwaysKiss OFF and releases the current plugin-owned kiss; press it again and confirm AlwaysKiss turns ON.

Exercise all `FinishDuringAutoKiss` policies:

- `AllowFinishAndStopKiss`: finish proceeds, AutoKiss stops, and can reacquire after the finish sequence becomes safe.
- `SuppressFinishAndKeepKiss`: finish is blocked while AutoKiss remains owned.
- `AllowFinishAndKeepKiss`: finish proceeds without unnecessarily releasing AutoKiss ownership.
- `RandomPerFinish`: one policy is selected per finish sequence rather than fluctuating during the same sequence.

Verify representative OLoop, sameW/sameS, inside/outside, and return-to-normal-animation paths.

## 5. H-scene flow automation

### Initial location and position

- With `OverrideInitialHLocation`, `OverrideInitialHPosition`, and `AutoTransitionAibuToSonyu` OFF, confirm the game's original starting location/mode/position is unchanged.
- Enable only `OverrideInitialHLocation`; verify separate location-type and `00`-`29` number selectors.
- In a category with multiple H points, confirm `00` selects the first native point in that semantic category, `01` the second, and so on.
- Select an out-of-range number and confirm the plugin leaves the current/game-default location unchanged rather than inventing a point.
- Select a category unavailable on the current map and confirm the plugin falls back cleanly after transient startup retries.
- Confirm special/multi-partner contexts are not rewritten by the normal one-to-one initial-location path.

- On a fresh install with no cached H-position catalog, confirm Configuration Manager and the in-game panel explain that one H scene must be entered before positions can be discovered and cached.
- After entering H once, restart the game and confirm cached position names remain available.
- During H, confirm `[+]` / `[-]` markers reflect current-H-point availability.
- Select available Aibu, Houshi, and Sonyu positions in turn and confirm each exact requested animation becomes the initial position.
- Select a position unavailable at the current H point but available elsewhere and confirm AutoKiss Flow moves to a compatible H point before requesting the exact animation. On KKS, also verify the native `MovePointByChangeAnim` fallback can be used when explicit preparation cannot complete.
- Enable incompatible location and position preferences together and confirm **position wins** while location is treated as a preference.
- When no compatible point exists, verify `InitialHPositionFallback` is applied only after the requested position cannot be used.

### Initial clothing

- With `OverrideInitialFemaleClothes = false`, confirm incoming game clothing state is preserved.
- Verify `Dressed`, `Half 1`, `Half 2`, and `Undressed` request states 0/1/2/3 across the nine standard slots.
- With `Custom`, change individual `CustomInitialFemale...State` entries and confirm `GameDefault` slots remain untouched.
- Test clothing that lacks an intermediate state and confirm the requested state is normalized to the next supported state or the highest supported state when necessary.
- Confirm the normal one-to-one clothing override is skipped in special/multi-partner contexts.

### Aibu → Sonyu transition

- Enable `AutoTransitionAibuToSonyu`, finish initial flow in Aibu, and confirm the countdown uses `AibuToSonyuDelaySeconds` and transitions once.
- Verify all countdown styles and confirm disabling `ShowAibuToSonyuCountdown` hides only the overlay, not the transition.
- Open Configuration Manager or the game's Config scene during the countdown and confirm the timer/overlay pause together and resume after UI priority ends.
- Leave Aibu manually before the delay expires and confirm the one-shot transition is cancelled for that H scene.
- Start in Houshi or Sonyu and confirm no Aibu timer is armed.
- Select a Sonyu target unavailable at the current H point but available elsewhere and confirm compatible-point preparation occurs before the exact transition; verify fallback behavior only when the preferred target cannot be used.
- With Aibu dedicated kiss mode and AlwaysKiss active, confirm AutoKiss releases the Aibu kiss/input state before transition and can reacquire after Sonyu settles.
- Set `AutoKissEnabled = false` while leaving H-scene flow automation enabled and confirm the configured H-scene flow still operates independently.

## 6. Dedicated Aibu kiss mode

- Enable Aibu and leave `UseAibuKissMode = true`; start a kiss without physically holding the left mouse button and confirm the game's dedicated Aibu kiss camera/mouth action remains active.
- Confirm the action does not repeatedly cycle between kiss start and immediate cleanup.
- Set `UseAibuKissMode = false` and confirm Aibu uses the generic trigger path instead of the dedicated held-mouth path.
- With `AlwaysKiss = false`, leave the proximity continuation envelope and confirm the dedicated hold gate is released and the game exits normally.
- With `AlwaysKiss = true`, confirm the dedicated Aibu kiss remains active regardless of camera position.
- Toggle `UseAibuKissMode` during an active dedicated Aibu kiss (including through `ToggleAibuKissModeKey`) and confirm the current dedicated kiss is released before switching paths.
- Exercise finish actions and position changes and confirm the continuation gate is released whenever AutoKiss yields or stops.
- Start with and without an existing Aibu item; after AutoKiss ends, confirm restoration is conservative and does not overwrite a finish action.

## 7. Optional-plugin compatibility

### SensibleH

Test SensibleH absent, installed but disabled, `VrOnly` in non-VR, and enabled. Exercise all `KissEngineProvider` and `GazeProvider` values. When EyeNeck control is operational, confirm AutoKiss does not simultaneously own the same gaze state.

### CyuNoVR

Test CyuNoVR absent, installed/disabled, and installed/enabled. Confirm AutoKiss Flow reports compatibility state but does not control tongue or French-kiss presentation.

## 8. Settings UI

### Configuration Manager / game Config priority

- Open Configuration Manager while AutoKiss is armed and confirm no new automatic kiss starts while the window owns input.
- If a plugin-owned kiss is active when Configuration Manager opens, confirm it is released.
- Transition from Configuration Manager to the game's `Config` scene and confirm AutoKiss does not reacquire during the UI transition or while Config is open.
- Return to H and confirm acquisition resumes after the short transition grace.

### In-game AutoKiss Flow panel

- In Free H, confirm the panel appears expanded when `ShowPreHSettingsPanel = true` and can collapse/expand through `AK-` / `AK+`.
- Confirm section headers remain visually distinguishable from the panel background.
- On a fresh install with no H-position catalog, confirm the catalog guidance appears only until positions have been discovered/cached.
- Change the exposed gameplay/H-flow settings and confirm Configuration Manager reflects the same `ConfigEntry` values.
- For each normal shortcut, capture plain and Ctrl/Alt/Shift-modified keys. Confirm Esc cancels and Backspace/Delete clears the binding to `Not Set` without firing it.
- Confirm **Reset** restores each shortcut's configured default: `ToggleAlwaysKissKey` → `K`; `ToggleAutoKissKey` and `ToggleAibuKissModeKey` → `Not Set`.
- In a non-VR H scene, confirm the collapsed top-right icon is transparent until hovered, remains visible while expanded, and returns to transparent after collapsing.
- Hover the collapsed H-scene hotspot without clicking and confirm an active AutoKiss is not released.
- Open and operate the H-scene panel during an active AutoKiss and confirm merely opening/hovering/clicking ordinary controls does not suspend AutoKiss; collapsing the panel must not be required for AutoKiss to continue.
- Click controls over underlying Free H/H-scene UI and confirm the same click does not normally pass through to the game. Record a reproduction if legacy KKS input still permits click-through.
- Start H with panel-selected initial location/position/clothing settings and confirm the same values drive H-scene flow.

## 9. Performance and diagnostics

- Leave AutoKiss enabled in a populated H scene for several minutes and confirm there is no regular sub-second or approximately one-second hitch while idle.
- Repeat while moving the camera and changing positions; cached scene/target/action/camera references should recover only when underlying Unity objects change.
- Set `AutoKissEnabled = false` and confirm normal proximity/camera/compatibility/action polling no longer causes periodic work, while explicitly enabled H-scene flow remains functional.
- Re-enable AutoKiss and confirm normal context discovery and proximity behavior return.
- Exercise SensibleH-absent and CyuNoVR-installed configurations to cover optional-type/config caching.
- With Debug Mode enabled, verify diagnostic logging/overlay information needed for the scenario under test.
