# Optional Plugin Compatibility

AutoKiss Flow uses runtime reflection for optional integrations. SensibleH and CyuNoVR are not compile-time dependencies.

## SensibleH

SensibleH has a much broader scope than AutoKiss. Depending on its settings, it can provide automated H-scene progression, kiss behavior, eye and neck control, and French-kiss presentation.

AutoKiss treats SensibleH as operational only when its current mode permits operation in the active environment. For example:

- `Disable`: not operational;
- `VrOnly` in a non-VR scene: not operational;
- `Enable`: operational when its runtime components are available.

### Kiss engine

`KissEngineProvider = Auto` keeps AutoKiss self-contained:

1. try the built-in AutoKiss game bridge;
2. if that start path fails and SensibleH is operational, allow SensibleH as a fallback.

Choosing `SensibleH` explicitly reverses the preference but still falls back to AutoKiss when SensibleH is unavailable.

### Gaze ownership

`GazeProvider = Auto` yields neck and eye ownership to SensibleH when its EyeNeck control is active. This avoids both plugins writing the same state in the same frame.

## CyuNoVR

AutoKiss does not use CyuNoVR as a kiss engine and does not control tongue or French-kiss presentation.

CyuNoVR is detected only to improve diagnostics:

- installed and enabled;
- installed but disabled;
- installed with unresolved enabled state.

When possible, AutoKiss reads `Settings / Enabled`. A disabled CyuNoVR installation is treated as non-operational.

## External French-kiss conflicts

If CyuNoVR and SensibleH both appear to have tongue/French-kiss behavior enabled, AutoKiss may report a warning. It does not change either plugin's configuration.

## Safety principles

- Do not unload another plugin at runtime.
- Do not change another plugin's configuration automatically.
- Do not restore state AutoKiss did not own.
- Prefer a safe AutoKiss fallback when an optional provider cannot be resolved.
- Keep proximity and finish policy deterministic inside AutoKiss.
