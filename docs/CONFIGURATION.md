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

## 03 - H scene flow

| Setting | Default | Description |
| --- | ---: | --- |
| `OverrideInitialHLocation` | `false` | Uses `InitialHLocationCategory` and `InitialHLocationNumber` together to choose the preferred starting H point. A concrete H-position request takes priority if incompatible. |
| `InitialHLocationCategory` | `Standing` | Preferred semantic H-point category, such as Laying, Standing, or Wall. |
| `InitialHLocationNumber` | `00` | Preferred two-digit HPointMove point number, selectable from `00` through `29`. It is the zero-based ordinal among physical H points in `InitialHLocationCategory`, using the game's native point-list order. |
| `ShowPreHSettingsPanel` | `true` | Shows the compact AutoKiss Flow settings panel on the Free H character/map selection screen and makes it available during non-VR H scenes from a hover-only top-right icon. |
| `OverrideInitialHPosition` | `false` | Selects a concrete initial Aibu/Houshi/Sonyu position. AutoKiss Flow first searches the active H-point data for the nearest compatible point; KKS retains native `MovePointByChangeAnim` as an additional fallback path. |
| `InitialHPosition` | `Game Default` | Dynamic selector over installed Aibu, Houshi, and Sonyu positions. Concrete values are stored as stable `mode:id` keys. |
| `InitialHPositionFallback` | `GameDefault` | Used only if no compatible H point on the current map can provide the selected position. |
| `OverrideInitialFemaleClothes` | `false` | Overrides the primary female character's initial clothing state without modifying the character card/coordinate. |
| `InitialFemaleClothesPreset` | `Dressed` | `Game Default`, `Dressed` (State 0), `Half 1` (State 1), `Half 2` (State 2), `Undressed` (State 3), or `Custom`. |
| `CustomInitialFemaleTopState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleBottomState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleBraState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleShortsState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleGlovesState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemalePantyhoseState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleSocksState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleIndoorShoesState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleOutdoorShoesState` | `GameDefault` | Used only when the preset is `Custom`. |
| `AutoTransitionAibuToSonyu` | `false` | If the final initial mode is Aibu, requests one Sonyu transition after the configured delay. |
| `AibuToSonyuDelaySeconds` | `10.0` | Delay before the one-shot Aibu → Sonyu transition. The timer pauses while settings UI owns input. |
| `SonyuTargetPositionId` | `Missionary / 正常位 (Auto)` | Preferred Sonyu position (`SonyuTargetPosition` in Configuration Manager). KKS can use native animation-driven point relocation; KK uses explicit compatible-point movement. |
| `SonyuPositionFallback` | `FirstAvailableSonyu` | Used only when no compatible H point on the current map can provide the preferred Sonyu position. |
| `ShowAibuToSonyuCountdown` | `true` | Shows user-facing countdown feedback while the Aibu → Sonyu timer is active. |
| `AibuToSonyuCountdownStyle` | `ProgressBarAndSeconds` | Displays `Seconds`, `ProgressBar`, or `ProgressBarAndSeconds`. |

H-scene flow is independent from `AutoKissEnabled` and the Aibu/Houshi/Sonyu kiss-enable switches. For a concrete initial H position, **position is the primary request and location is a preference**. AutoKiss Flow prepares the nearest compatible H point before requesting the exact animation. KKS can additionally use the game's native `MovePointByChangeAnim` relocation path. Position fallback settings apply only after the requested position cannot be resolved or used.

`InitialHLocationCategory` is a semantic HPointMove category such as Laying/Standing/Wall. `InitialHLocationNumber` is not another category ID; it is the zero-based ordinal among physical H points in the selected semantic category, using the game's native point-list order.

`InitialHPosition` discovers Aibu, Houshi, and Sonyu animations from the installed game and caches their ID/name catalog. On a fresh installation the catalog is unavailable until an H scene has been entered once; Configuration Manager and the in-game panel show that requirement while the catalog is empty. `[+]`/`[-]` markers are transient and reflect availability at the current H point.

Initial clothing uses the game's nine standard slots (Top, Bottom, Bra, Shorts, Gloves, Pantyhose, Socks, indoor shoes, outdoor shoes). Uniform presets request one raw state for all slots. `Custom` enables the `CustomInitialFemale...State` entries. The override is applied to the fully created H-scene `ChaControl`, after `dictStateType` is available. Unsupported requested states are normalized to the smallest supported state greater than or equal to the request, or to the item's highest supported state when no higher state exists. Empty slots are left untouched.

`SonyuTargetPositionId` uses the same compatible-point and exact-position policy during delayed Aibu → Sonyu transitions. `SonyuPositionFallback` is used only when the preferred target cannot be used.

The countdown overlay is enabled by default so users can see that an automatic mode change is pending. It reads the controller's actual remaining time. When Configuration Manager or the game's Config scene has input priority, the timer and overlay pause together and display `PAUSED`.

## 04 - Finish actions

| Setting | Default | Description |
| --- | ---: | --- |
| `FinishDuringAutoKiss` | `AllowFinishAndStopKiss` | Selects how a finish action interacts with an AutoKiss-owned kiss. |
| `FinishRequestConfirmSeconds` | `1.00` | Maximum time an unconfirmed finish edge remains pending. |
| `FinishReturnStableSeconds` | `0.20` | Stable post-finish period required before the finish gate is released. |

`FinishDuringAutoKiss` values:

| Value | Behavior |
| --- | --- |
| `AllowFinishAndStopKiss` | Stops AutoKiss and allows the finish action. |
| `SuppressFinishAndKeepKiss` | Keeps AutoKiss and blocks the finish transition. |
| `AllowFinishAndKeepKiss` | Keeps AutoKiss active while allowing the finish action. |
| `RandomPerFinish` | Chooses one of the preceding three policies once per finish sequence. |

## 05 - Distance

| Setting | Default | Description |
| --- | ---: | --- |
| `UseWorldDistance` | `false` | Includes world-space distance in trigger decisions. |
| `StartDistance` | `0.20` | Maximum distance that may begin a kiss. |
| `EndDistance` | `0.40` | Distance threshold used while an active kiss is evaluated. |
| `ReferenceFov` | `60` | Reference vertical FOV for optical distance. |

With `UseWorldDistance = false`, AutoKiss uses optical distance. With it enabled, AutoKiss uses the smaller valid value of world and optical distance for entry and continuation.

## 06 - Detection

| Setting | Default | Description |
| --- | ---: | --- |
| `MinimumCameraDepth` | `0.08` | Minimum depth in front of the gameplay camera required for the mouth target. |
| `EnterHoldSeconds` | `0.25` | Time all proximity entry conditions must remain true before a kiss begins. |
| `ExitGraceSeconds` | `0.15` | Grace period before a failed continuation condition ends a kiss. |
| `CooldownSeconds` | `0.35` | Cleanup delay after a stop/failure before normal entry detection resumes. |
| `ContinueAcrossPositionChanges` | `true` | Keeps or immediately restores AutoKiss after a position change when the mouth still satisfies the start envelope. |
| `ViewportMarginX` | `0.15` | Horizontal fraction excluded from each edge of the entry viewport. |
| `ViewportMarginY` | `0.08` | Vertical fraction excluded from each edge of the entry viewport. |
| `ActiveViewportOverscanX` | `0.20` | Horizontal off-screen allowance while a plugin-owned kiss is active. |
| `ActiveViewportOverscanY` | `0.25` | Vertical off-screen allowance while a plugin-owned kiss is active. |
| `EnterLookAngle` | `25` | Maximum camera-to-mouth angle at entry, in degrees. |
| `EnterFaceAngle` | `55` | Maximum front-of-face angle at entry, in degrees. |
| `ExitLookAngle` | `45` | Camera-to-mouth angle limit while kissing, in degrees. |
| `ExitFaceAngle` | `85` | Front-of-face angle limit while kissing, in degrees. |

These are proximity-mode settings. Spatial entry/exit checks are bypassed while `AlwaysKiss` is active; `CooldownSeconds` still prevents immediate restart loops after cleanup or failure.

## 07 - Aibu

| Setting | Default | Description |
| --- | ---: | --- |
| `RestoreAibuContext` | `true` | Captures and restores the previous Aibu item after a plugin-owned kiss. |
| `RestartAibuItem` | `true` | Restarts the captured Aibu item when the game method is available. |
| `BlockExistingMouthAction` | `true` | Prevents AutoKiss from starting over an already-selected mouth action. |
| `RestoreDelaySeconds` | `0.12` | Delay before restoring the captured Aibu item. |

With `UseAibuKissMode = true` (the default), AutoKiss enters the game's native `HandCtrl.OnCollision()` mouth path so the game initializes `action`, `ctrl=drag`, `isKiss`, and the dedicated Aibu kiss camera exactly as it does for a real mouth click. AutoKiss then reports left button 0 as held only inside that primary HandCtrl's drag action while it owns the kiss. With `UseAibuKissMode = false`, AutoKiss does not enter that dedicated mouth path and instead uses the generic `AddKiss` / `DragStart` trigger used by the other H modes. Other Aibu input and other `HandCtrl` instances remain unmodified.

This setting is independent of `AlwaysKiss`: `AlwaysKiss` controls spatial entry/exit ownership, while `UseAibuKissMode` chooses the Aibu-specific game-side kiss implementation. The recovery path remains conservative and restores only the captured item when the same H-scene context remains valid.

## 08 - Gaze and eyes

| Setting | Default | Description |
| --- | ---: | --- |
| `Enabled` | `true` | Enables AutoKiss neck, gaze, blink, and eye-openness adjustments in this section. |
| `EnableNeckLook` | `true` | Aims the female neck controller toward a target near the active camera. |
| `NeckTargetYOffset` | `0.15` | Vertical camera-relative neck-target offset, in metres. |
| `NeckTargetForwardOffset` | `-0.35` | Camera-forward neck-target offset, in metres. |
| `EnableEyeLook` | `true` | Aims the female eye controller near the active camera. |
| `EyeTargetHorizontalRange` | `0.035` | Horizontal eye-target movement range, in metres. |
| `EyeTargetVerticalRange` | `0.020` | Vertical eye-target movement range, in metres. |
| `EyeTargetForwardOffset` | `0.0` | Camera-forward eye-target offset, in metres. |
| `ControlEyeOpenness` | `true` | Disables blinking and caps eye/eyebrow openness while AutoKiss owns gaze. |
| `EyeOpenness` | `0.35` | Maximum eye/eyebrow openness while kissing, from 0 to 1. |
| `EngageSeconds` | `0.30` | Blend-in time for gaze/eye controls after a kiss begins. |

These settings apply only when AutoKiss owns the gaze domain according to `GazeProvider`. AutoKiss stores and restores only values it owns.

## 09 - Compatibility

### `KissEngineProvider`

| Value | Behavior |
| --- | --- |
| `Auto` | **Default.** Tries the built-in AutoKiss engine first and permits SensibleH only as a fallback. |
| `AutoKiss` | Uses the built-in game bridge. |
| `SensibleH` | Uses SensibleH when operational; otherwise falls back to AutoKiss. |

The automatic-kiss policy (proximity or AlwaysKiss), finish policy, mode filters, and position-change logic always remain owned by AutoKiss.

### `GazeProvider`

| Value | Behavior |
| --- | --- |
| `Auto` | **Default.** Yields gaze to operational SensibleH EyeNeck control; otherwise uses AutoKiss. |
| `AutoKiss` | AutoKiss owns gaze. |
| `SensibleH` | SensibleH is preferred; AutoKiss is the fallback. |

## 10 - Shortcuts

`ToggleAlwaysKissKey` defaults to `K`. All other shortcuts default to `Not Set`.

| Setting | Availability |
| --- | --- |
| `ToggleAutoKissKey` | Normal configuration; default `Not Set` |
| `ToggleAlwaysKissKey` | Normal configuration; default `K` |
| `ToggleAibuKissModeKey` | Normal configuration; default `Not Set` |

The in-game AutoKiss Flow panel exposes these same three normal shortcuts. Click the shortcut value, then press the desired key while optionally holding Ctrl/Alt/Shift. Esc cancels; Backspace/Delete clears the binding to `Not Set`. **Reset** restores the setting default (`K` for `ToggleAlwaysKissKey`, `Not Set` for the other two).

## 11 - Debug

The section is hidden unless `DebugMode = true`.

| Setting | Default | Description |
| --- | ---: | --- |
| `ToggleOverlayKey` | `Not Set` | Toggles the diagnostic overlay. |
| `CycleTargetKey` | `Not Set` | Cycles the selected female target for diagnostics. |
| `ManualKissKey` | `Not Set` | Starts/stops the kiss engine manually for testing. |
| `Overlay` | `true` | Shows the diagnostic overlay while Debug Mode is enabled. |
| `LogSamples` | `true` | Writes periodic diagnostic summaries to the BepInEx log. |
| `LogIntervalSeconds` | `1.0` | Diagnostic log interval. |
| `SceneScanIntervalSeconds` | `0.75` | Interval for validating the cached H-scene context. |
| `CameraRescanIntervalSeconds` | `0.35` | Interval for checking whether the gameplay camera needs re-resolution. |
| `ActionBridgeRescanSeconds` | `0.50` | Interval for validating the cached `HandCtrl`/`HFlag` action context. |
| `CompatibilityScanSeconds` | `0.75` | Interval for reading optional-plugin runtime state. |
| `PlayerMouthOffsetX` | `0.00` | Virtual player-mouth horizontal camera-relative offset, in metres. |
| `PlayerMouthOffsetY` | `-0.10` | Virtual player-mouth vertical camera-relative offset, in metres. |
| `PlayerMouthOffsetZ` | `0.02` | Virtual player-mouth forward camera-relative offset, in metres. |

### Editing settings during an H scene

BepInEx Configuration Manager and the game's own `Config` scene have input priority over AutoKiss. Entering either settings UI releases a currently AutoKiss-owned kiss, suppresses new automatic starts/resumes, and keeps suppression active for a short `0.25 s` transition grace after the UI closes.

The in-game AutoKiss Flow panel is intentionally different: opening or using it during H does **not** release an active AutoKiss or suppress automatic acquisition. The panel consumes its own pointer input to reduce click-through into the game, while H-scene flow automation may pause when its settings are being edited.
