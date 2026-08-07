# Test Checklist

Run the relevant checklist before publishing a release archive.

## Build validation

- Build KK and confirm `KK_AutoKiss.dll` is produced.
- Build KKS and confirm `KKS_AutoKiss.dll` is produced.
- Confirm that each release archive contains only its matching DLL and public user-facing files.
- Confirm that repository files do not contain developer-specific absolute paths.

## Basic loading

- Launch the target game with only the matching AutoKiss DLL.
- Confirm `AutoKiss v0.1.0 loaded` in `BepInEx/LogOutput.log`.
- Confirm the expected configuration filename.
- Confirm that `Enabled = false` releases plugin-owned kiss and gaze state.

## Mode behavior

- Aibu enabled by default.
- Houshi disabled by default.
- Sonyu enabled by default.
- Verify each mode after toggling its setting.

## Distance behavior

- Start near `StartDistance` using optical distance.
- End outside `EndDistance` after the configured grace.
- Test with a camera mod that changes FOV.
- Enable `UseWorldDistance` and verify the trigger metric.
- Verify behavior with the mouth slightly outside the viewport during an active kiss.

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

## Debug behavior

- Confirm all shortcuts are initially unassigned.
- Confirm the diagnostics overlay is initially disabled.
- Confirm debug-only entries are hidden when Debug Mode is disabled.
- Confirm no snapshot file is created.
