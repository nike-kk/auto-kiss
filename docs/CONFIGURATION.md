# Configuration Reference

Configuration files:

```text
KK:  BepInEx/config/com.autokiss.kk.cfg
KKS: BepInEx/config/com.autokiss.kks.cfg
```

The section numbering is finalized as `01` through `11`, with H-scene flow at `03` and finish-action policy immediately after it at `04`. Earlier v0.4.0 test builds used different section names; those old section entries are not migrated.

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
| `StartHSceneInSonyu` | `false` | Starts eligible normal one-to-one H scenes in Sonyu instead of the game-selected initial mode. |
| `AutoTransitionAibuToSonyu` | `false` | If an eligible H scene actually starts in Aibu, requests one Sonyu transition after the configured delay. |
| `AibuToSonyuDelaySeconds` | `10.0` | Delay before the one-shot initial Aibu → Sonyu transition. The timer pauses while settings UI owns input. |
| `SonyuTargetPosition` | `Missionary / 正常位 (Auto)` | Selects the preferred Sonyu position. Configuration Manager discovers the installed game catalog and shows concrete entries with `[ID n]`. The auto missionary choice is resolved by name at runtime rather than assuming that KK and KKS share one ID. |
| `SonyuPositionFallback` | `FirstAvailableSonyu` | Uses the first available Sonyu position when the preferred candidate is unavailable. `DoNotTransition` cancels instead. |

H-scene flow is independent from `AutoKissEnabled` and from the Aibu/Houshi/Sonyu kiss-enable switches. It changes the game H mode/position; after the vanilla transition settles, the ordinary AutoKiss policy decides whether to kiss in the resulting mode.

`SonyuTargetPosition` is displayed through a dynamic selector. Internally, the concrete position choices use the game's Sonyu animation IDs, while two negative AutoKiss-only values represent `Missionary / 正常位 (Auto)` and `First Available`. The config-file key is `SonyuTargetPositionId`; Configuration Manager displays it as `SonyuTargetPosition`. KK reads the tab-separated `AnimationInfo_02` list, while KKS reads its `AnimationInfoData` assets through the same asset-bundle checks used by the game. H-scene `lstAnimInfo[2]` / `lstUseAnimInfo[2]` data supplements the catalog after a scene is available. The discovered ID/name catalog is cached under the BepInEx config directory so subsequent launches can display saved selections before the first H scene. While an H scene is active, the selector marks positions as currently available or unavailable at that H point; unavailable concrete positions follow `SonyuPositionFallback`. The default missionary choice is matched against the live position name (`正常位` / `Missionary`) so it does not depend on KKS using KK's numeric ID.

`StartHSceneInSonyu` uses the game's normal initial-animation selection hook where it is known to be safe. KK may use its vanilla `appointAction = 4` fast path when the resolved target is Sonyu ID 4. KKS does not assume the same numeric mapping and therefore applies the selected live Sonyu candidate immediately after H initialization through the normal position-change path. Special/multi-partner contexts with no normal one-to-one Sonyu candidate are left unchanged.

`AutoTransitionAibuToSonyu` is armed only when the H scene's initial resolved mode is Aibu. Leaving Aibu before the timer expires cancels the transition for that H scene; returning to Aibu does not restart the timer. If AutoKiss owns a dedicated Aibu kiss when the transition becomes due, that kiss is released before the game receives the Sonyu position-change request.

When both flow options are enabled, `StartHSceneInSonyu` takes precedence: an eligible scene that successfully starts in Sonyu never arms the Aibu delay timer.

## 04 - Finish actions

`FinishDuringAutoKiss` values:

| Value | Behavior |
| --- | --- |
| `AllowFinishAndStopKiss` | Stops AutoKiss and allows the finish action. Default. |
| `SuppressFinishAndKeepKiss` | Keeps AutoKiss and blocks the finish transition. |
| `AllowFinishAndKeepKiss` | Keeps AutoKiss active while allowing the finish action. |
| `RandomPerFinish` | Chooses one of the preceding three policies once per finish sequence. |

`FinishRequestConfirmSeconds` limits how long an unconfirmed finish edge remains pending. `FinishReturnStableSeconds` controls the stable return period before the finish gate is released.

## 05 - Distance

| Setting | Default | Description |
| --- | ---: | --- |
| `UseWorldDistance` | `false` | Includes world-space distance in trigger decisions. |
| `StartDistance` | `0.20` | Maximum distance that may begin a kiss. |
| `EndDistance` | `0.40` | Distance threshold used while an active kiss is evaluated. |
| `ReferenceFov` | `60` | Reference vertical FOV for optical distance. |

With `UseWorldDistance = false`, AutoKiss uses optical distance. With it enabled, AutoKiss uses the smaller valid value of world and optical distance for entry and continuation.

## 06 - Detection

This section controls entry hold time, exit grace, cooldown, viewport envelopes, camera depth, angle limits, and continuation across position changes for proximity mode. Spatial settings are ignored while `AlwaysKiss` is active; `CooldownSeconds` is still used after action cleanup/failure to avoid restart loops.

The default configuration requires a stable entry for `0.25` seconds and allows a brief invalid period before ending a kiss.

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

Controls optional neck target, eye target, blink, and eye-openness adjustments. These settings are effective only when AutoKiss owns gaze according to `GazeProvider`.

AutoKiss stores and restores only values it owns.

## 09 - Compatibility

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

## 10 - Shortcuts

`ToggleAlwaysKissKey` defaults to `K`. All other shortcuts default to `Not Set`.

| Setting | Availability |
| --- | --- |
| `ToggleAutoKissKey` | Normal configuration; default `Not Set` |
| `ToggleAlwaysKissKey` | Normal configuration; default `K` |
| `ToggleAibuKissModeKey` | Normal configuration; default `Not Set` |
| `ToggleOverlayKey` | Debug Mode only; default `Not Set` |
| `CycleTargetKey` | Debug Mode only; default `Not Set` |
| `ManualKissKey` | Debug Mode only; default `Not Set` |

## 11 - Debug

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
