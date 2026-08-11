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
| `AutoKissEnabled` | `true` | Enables automatic kissing while the plugin remains loaded. |
| `AlwaysKiss` | `false` | When `AutoKissEnabled` is also enabled, keeps automatic kiss ownership active in enabled H modes and bypasses camera/proximity entry and exit conditions. Aibu dedicated kiss mode is controlled separately by `UseAibuKissMode`. |
| `UseAibuKissMode` | `true` | Uses the game's dedicated Aibu kiss mode, including its kiss camera and held native mouth action. When disabled, Aibu uses the generic AutoKiss trigger path. |
| `DebugMode` | `false` | Exposes debug-only settings and tools. |

With `AlwaysKiss = false`, the normal proximity state machine is used. With `AlwaysKiss = true`, camera position, viewport, angle, distance, `EnterHoldSeconds`, `ExitGraceSeconds`, and proximity-based position-change checks no longer control AutoKiss ownership. Mode filters, finish-action policy, provider safety checks, and conflicting H actions still apply. In Aibu, `UseAibuKissMode` separately decides whether AutoKiss enters and maintains the game's dedicated Aibu kiss mode or uses the generic trigger path.

In multi-partner scenes, `AlwaysKiss` stays on the H scene's primary `hand` / `lstFemale[0]` partner rather than switching the logical target based on camera proximity.

## 02 - Modes

| Setting | Default |
| --- | ---: |
| `EnableInAibu` | `false` |
| `EnableInHoushi` | `false` |
| `EnableInSonyu` | `true` |

Aibu is disabled by default because `UseAibuKissMode = true` together with `AlwaysKiss = true` can keep the dedicated Aibu kiss camera/input state active continuously. If normal H-scene controls become unavailable, press `F1` to open Configuration Manager or use `ToggleAlwaysKissKey` (`K` by default) to turn `AlwaysKiss` off.

## 03 - Distance

| Setting | Default | Description |
| --- | ---: | --- |
| `UseWorldDistance` | `false` | Includes world-space distance in trigger decisions. |
| `StartDistance` | `0.20` | Maximum distance that may begin a kiss. |
| `EndDistance` | `0.40` | Distance threshold used while an active kiss is evaluated. |
| `ReferenceFov` | `60` | Reference vertical FOV for optical distance. |

With `UseWorldDistance = false`, AutoKiss uses optical distance. With it enabled, AutoKiss uses the smaller valid value of world and optical distance for entry and continuation.

## 04 - Detection

This section controls entry hold time, exit grace, cooldown, viewport envelopes, camera depth, angle limits, and continuation across position changes for proximity mode. Spatial settings are ignored while `AlwaysKiss` is active; `CooldownSeconds` is still used after action cleanup/failure to avoid restart loops.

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

## 06 - Aibu

| Setting | Default | Description |
| --- | ---: | --- |
| `RestoreAibuContext` | `true` | Captures and restores the previous Aibu item after a plugin-owned kiss. |
| `RestartAibuItem` | `true` | Restarts the captured Aibu item when the game method is available. |
| `BlockExistingMouthAction` | `true` | Prevents AutoKiss from starting over an already-selected mouth action. |
| `RestoreDelaySeconds` | `0.12` | Delay before restoring the captured Aibu item. |

With `UseAibuKissMode = true` (the default), AutoKiss enters the game's native `HandCtrl.OnCollision()` mouth path so the game initializes `action`, `ctrl=drag`, `isKiss`, and the dedicated Aibu kiss camera exactly as it does for a real mouth click. AutoKiss then reports left button 0 as held only inside that primary HandCtrl's drag action while it owns the kiss. With `UseAibuKissMode = false`, AutoKiss does not enter that dedicated mouth path and instead uses the generic `AddKiss` / `DragStart` trigger used by the other H modes. Other Aibu input and other `HandCtrl` instances remain unmodified.

This setting is independent of `AlwaysKiss`: `AlwaysKiss` controls spatial entry/exit ownership, while `UseAibuKissMode` chooses the Aibu-specific game-side kiss implementation. The recovery path remains conservative and restores only the captured item when the same H-scene context remains valid.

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

The automatic-kiss policy (proximity or AlwaysKiss), finish policy, mode filters, and position-change logic always remain owned by AutoKiss.

### GazeProvider

| Value | Behavior |
| --- | --- |
| `Auto` | **Default.** Yields gaze to operational SensibleH EyeNeck control; otherwise uses AutoKiss. |
| `AutoKiss` | AutoKiss owns gaze. |
| `SensibleH` | SensibleH is preferred; AutoKiss is the fallback. |

## 09 - Shortcuts

`ToggleAlwaysKissKey` defaults to `K`. All other shortcuts default to `Not Set`.

| Setting | Availability |
| --- | --- |
| `ToggleAutoKissKey` | Normal configuration; default `Not Set` |
| `ToggleAlwaysKissKey` | Normal configuration; default `K` |
| `ToggleAibuKissModeKey` | Normal configuration; default `Not Set` |
| `ToggleOverlayKey` | Debug Mode only; default `Not Set` |
| `CycleTargetKey` | Debug Mode only; default `Not Set` |
| `ManualKissKey` | Debug Mode only; default `Not Set` |

## 10 - Debug

The section is hidden unless `DebugMode = true`.

It includes:

- the diagnostic overlay, disabled by default;
- periodic BepInEx diagnostic logging;
- internal scan intervals;
- the virtual player-mouth offset;
- debug-only shortcuts.

AutoKiss does not write snapshot files.

### Editing settings during an H scene

BepInEx Configuration Manager and the game's own `Config` scene have input priority over AutoKiss. Entering either settings UI releases a currently AutoKiss-owned kiss, suppresses new automatic starts/resumes, and keeps suppression active for a short `0.25 s` transition grace after the UI closes. This prevents the dedicated Aibu kiss camera and `GameCursor` state from competing with either settings interface during UI transitions.
