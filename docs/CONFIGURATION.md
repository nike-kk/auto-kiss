# Configuration Reference

Configuration files:

```text
KK:  BepInEx/config/com.autokiss.kk.cfg
KKS: BepInEx/config/com.autokiss.kks.cfg
```

## 01 - General

| Setting | Default | Description |
| --- | ---: | --- |
| `Enabled` | `true` | Master switch. Disabling it releases plugin-owned state. |
| `AutoKissEnabled` | `true` | Enables proximity-triggered kissing while the plugin remains loaded. |
| `DebugMode` | `false` | Exposes debug-only settings and tools. |

## 02 - Modes

| Setting | Default |
| --- | ---: |
| `EnableInAibu` | `true` |
| `EnableInHoushi` | `false` |
| `EnableInSonyu` | `true` |

## 03 - Distance

| Setting | Default | Description |
| --- | ---: | --- |
| `UseWorldDistance` | `false` | Includes world-space distance in trigger decisions. |
| `StartDistance` | `0.20` | Maximum distance that may begin a kiss. |
| `EndDistance` | `0.40` | Distance threshold used while an active kiss is evaluated. |
| `ReferenceFov` | `60` | Reference vertical FOV for optical distance. |

With `UseWorldDistance = false`, AutoKiss uses optical distance. With it enabled, AutoKiss uses the smaller valid value of world and optical distance for entry and continuation.

## 04 - Detection

This section controls entry hold time, exit grace, cooldown, viewport envelopes, camera depth, angle limits, and continuation across position changes.

The default configuration requires a stable entry for `0.25` seconds and allows a brief invalid period before ending a kiss.

## 05 - Finish actions

`FinishDuringAutoKiss` values:

| Value | Behavior |
| --- | --- |
| `AllowFinishAndStopKiss` | Stops AutoKiss and allows the finish action. Default. |
| `SuppressFinishAndKeepKiss` | Keeps AutoKiss and blocks the finish transition. |
| `AllowFinishAndKeepKiss` | Keeps AutoKiss active while allowing the finish action. |
| `RandomPerFinish` | Chooses one of the preceding three policies once per finish sequence. |

`FinishRequestConfirmSeconds` limits how long an unconfirmed finish edge remains pending. `FinishReturnStableSeconds` controls the stable return period before the finish gate is released.

## 06 - Aibu recovery

Controls capture and restoration of the active Aibu item after a plugin-owned kiss.

The recovery path is conservative: it restores only the captured item when the same H-scene context remains valid.

## 07 - Gaze and eyes

Controls optional neck target, eye target, blink, and eye-openness adjustments. These settings are effective only when AutoKiss owns gaze according to `GazeProvider`.

AutoKiss stores and restores only values it owns.

## 08 - Compatibility

### KissEngineProvider

| Value | Behavior |
| --- | --- |
| `Auto` | **Default.** Tries the built-in AutoKiss engine first and permits SensibleH only as a fallback. |
| `AutoKiss` | Uses the built-in game bridge. |
| `SensibleH` | Uses SensibleH when operational; otherwise falls back to AutoKiss. |

The proximity detector, finish policy, mode filters, and position-change logic always remain owned by AutoKiss.

### GazeProvider

| Value | Behavior |
| --- | --- |
| `Auto` | **Default.** Yields gaze to operational SensibleH EyeNeck control; otherwise uses AutoKiss. |
| `AutoKiss` | AutoKiss owns gaze. |
| `SensibleH` | SensibleH is preferred; AutoKiss is the fallback. |

## 09 - Shortcuts

All shortcuts default to `Not Set`.

| Setting | Availability |
| --- | --- |
| `ToggleAutoKissKey` | Normal configuration |
| `ToggleOverlayKey` | Debug Mode only |
| `CycleTargetKey` | Debug Mode only |
| `ManualKissKey` | Debug Mode only |

## 10 - Debug

The section is hidden unless `DebugMode = true`.

It includes:

- the diagnostic overlay, disabled by default;
- periodic BepInEx diagnostic logging;
- internal scan intervals;
- the virtual player-mouth offset;
- debug-only shortcuts.

AutoKiss does not write snapshot files.
