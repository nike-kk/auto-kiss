# Configuration reference

For installation and everyday use, see the [README](../README.md). This reference is optional; all entries have descriptions in Configuration Manager.

Independent config files:

- AutoKiss: `com.autokiss.kk.standalone.cfg` / `com.autokiss.kks.standalone.cfg`
- AutoHSetup: `com.autohsetup.kk.cfg` / `com.autohsetup.kks.cfg`

Both can be loaded at once, without shared config. Defaults in this reference apply to new or missing entries; saved values in an existing config take precedence. AutoHSetup starts with defaults on a fresh installation and does not import v0.5.0 settings. When the new AutoKiss config does not exist, retained settings are imported once from the matching v0.5.0 file (`com.autokiss.kk.cfg` or `com.autokiss.kks.cfg`). Existing new files take precedence in their entirety. The importer matches the original section and key, including renamed sections; the old `ShowPreHSettingsPanel` controls both new `OpenPanelOnFreeH` and `ShowPanelIcon`. `TogglePanelKey` is new and uses its default. Removed settings and AutoHSetup settings are not imported. Missing or invalid legacy values use the current defaults (out-of-range values are subject to normal BepInEx validation). An unreadable legacy file is logged and fresh defaults are used. The original file is never written or removed. Review settings after updating. General settings Enabled, OpenPanelOnFreeH, ShowPanelIcon and TogglePanelKey are present in both. DebugMode and debug settings are AutoKiss-only. AutoKissEnabled, AlwaysKiss, UseAibuKissMode and all other kiss-specific settings are AutoKiss-only. Initial setup settings are AutoHSetup-only. Neither product controls independent neck/eye/eyebrow/blink state.

## Section order

Both products display `Enabled` directly above section 01 without a section heading (the cfg entry remains in `01 - General`). Sections are registered in their display order. All four Aibu recovery settings and the two Aibu execution-mode settings below require Configuration Manager Advanced settings; the shortcut also requires Keyboard shortcuts to be shown.

| AutoKiss | AutoHSetup |
| --- | --- |
| 01 - General | 01 - General |
| 02 - Modes | 02 - H scene setup |
| 03 - Finish actions | 03 - Shortcuts |
| 04 - Distance | |
| 05 - Detection | |
| 06 - Shortcuts | |
| 07 - Aibu (Advanced) | |
| 08 - Debug (Advanced) | |

## 01 - General

| Setting | Default | Description |
| --- | ---: | --- |
| `Enabled` | `true` | Master switch. Disabling it releases plugin-owned state. |
| `AutoKissEnabled` | `true` | Enables automatic kissing while the plugin remains loaded. |
| `AlwaysKiss` | `false` | When `AutoKissEnabled` is also enabled, keeps automatic kiss ownership active in enabled H modes and bypasses camera/proximity entry and exit conditions. Aibu dedicated kiss mode is controlled separately by `UseAibuKissMode`. |
| `UseAibuKissMode` | `true` | Uses the game's dedicated Aibu kiss mode, including its kiss camera and held native mouth action. When disabled, Aibu selects the generic AutoKiss trigger path; the generic path operates without entering the dedicated camera. Advanced setting (not in the in-game panel). |
| `OpenPanelOnFreeH` | `true` | Open the panel when entering Free H; AutoKiss starts gameplay closed, AutoHSetup is unavailable during gameplay. |
| `ShowPanelIcon` | `true` | Show the panel icon. When disabled, its former hotspot does not receive input. |
| `DebugMode` | `false` | AutoKiss only: enables diagnostic tools; Advanced settings visibility is independent of DebugMode. |

With `AlwaysKiss = false`, the normal proximity state machine is used. With `AlwaysKiss = true`, camera position, viewport, angle, distance, `EnterHoldSeconds`, `ExitGraceSeconds`, and proximity-based position-change checks no longer control AutoKiss ownership. Mode filters, finish-action policy, game-action safety checks, and conflicting H actions still apply. In Aibu, `UseAibuKissMode` separately decides whether AutoKiss enters and maintains the game's dedicated Aibu kiss mode or uses the generic trigger path.

In multi-partner scenes, `AlwaysKiss` stays on the H scene's primary `hand` / `lstFemale[0]` partner rather than switching the logical target based on camera proximity.

## 02 - Modes (AutoKiss only)

| Setting | Default |
| --- | ---: |
| `EnableInAibu` | `true` |
| `EnableInHoushi` | `false` |
| `EnableInSonyu` | `true` |

Aibu is enabled by default. Note that `UseAibuKissMode = true` together with `AlwaysKiss = true` can keep the dedicated Aibu kiss camera/input state active continuously. If normal H-scene controls become unavailable, press `F1` to open Configuration Manager or use `ToggleAlwaysKissKey` (`K` by default) to turn `AlwaysKiss` off.

## 02 - H scene setup (AutoHSetup only)

| Setting | Default | Description |
| --- | ---: | --- |
| `OverrideInitialHLocation` | `true` | Uses `InitialHLocationCategory` and `InitialHLocationNumber` together to choose the preferred starting H point. A concrete H-position request takes priority if incompatible. |
| `InitialHLocationCategory` | `Laying` | Preferred semantic H-point category, such as Laying, Standing, or Wall. |
| `InitialHLocationNumber` | `00` | Preferred two-digit HPointMove point number, selectable from `00` through `29`. It is the zero-based ordinal among physical H points in `InitialHLocationCategory`, using the game's native point-list order. |
| `OverrideInitialHPosition` | `false` | Selects a concrete initial Aibu/Houshi/Sonyu position. AutoHSetup first searches the active H-point data for the nearest compatible point; KKS retains native `MovePointByChangeAnim` as an additional fallback path. |
| `InitialHPosition` | `game-default` | Displayed as `Game Default`. Dynamic selector over installed Aibu, Houshi, and Sonyu positions. Concrete values are stored as stable `mode:id` keys. |
| `InitialHPositionFallback` | `GameDefault` | Used only if no compatible H point on the current map can provide the selected position. |
| `OverrideInitialFemaleClothes` | `true` | Overrides the primary female character's initial clothing state without modifying the character card/coordinate. |
| `InitialFemaleClothesPreset` | `Half 1` | `Game Default`, `Dressed` (State 0), `Half 1` (State 1), `Half 2` (State 2), `Undressed` (State 3), or `Custom`. |
| `CustomInitialFemaleTopState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleBottomState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleBraState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleShortsState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleGlovesState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemalePantyhoseState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleSocksState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleIndoorShoesState` | `GameDefault` | Used only when the preset is `Custom`. |
| `CustomInitialFemaleOutdoorShoesState` | `GameDefault` | Used only when the preset is `Custom`. |
| `AutoTransitionAibuToSonyu` | `true` | If the final initial mode is Aibu, requests one Sonyu transition after the configured delay. |
| `AibuToSonyuDelaySeconds` | `10.0` | Delay before the one-shot Aibu → Sonyu transition. The timer pauses while settings UI owns input. |
| `SonyuTargetPositionId` | `-2` | Displayed as `Missionary / 正常位 (Auto)`. Preferred Sonyu position (`Sonyu (Insert) target position` in Configuration Manager). KKS can use native animation-driven point relocation; KK uses explicit compatible-point movement. |
| `SonyuPositionFallback` | `FirstAvailableSonyu` | Used only when no compatible H point on the current map can provide the preferred Sonyu position. |
| `ShowAibuToSonyuCountdown` | `true` | Shows user-facing countdown feedback while the Aibu → Sonyu timer is active. |
| `AibuToSonyuCountdownStyle` | `ProgressBarAndSeconds` | Displays `Seconds`, `ProgressBar`, or `ProgressBarAndSeconds`. |

AutoHSetup is independent from AutoKiss. For a concrete initial H position, **position is the primary request and location is a preference**. AutoHSetup prepares the nearest compatible H point before requesting the exact animation. KKS can additionally use the game's native `MovePointByChangeAnim` relocation path. Position fallback settings apply only after the requested position cannot be resolved or used.

`InitialHLocationCategory` is a semantic HPointMove category such as Laying/Standing/Wall. `InitialHLocationNumber` is not another category ID; it is the zero-based ordinal among physical H points in the selected semantic category, using the game's native point-list order.

`InitialHPosition` discovers Aibu, Houshi, and Sonyu animations from the installed game and caches their ID/name catalog. On a fresh installation the catalog is unavailable until an H scene has been entered once; Configuration Manager and the in-game panel show that requirement while the catalog is empty. `[+]`/`[-]` markers are transient and reflect availability at the current H point.

Initial clothing uses the game's nine standard slots (Top, Bottom, Bra, Shorts, Gloves, Pantyhose, Socks, indoor shoes, outdoor shoes). Uniform presets request one raw state for all slots. `Custom` enables the `CustomInitialFemale...State` entries. The override is applied to the fully created H-scene `ChaControl`, after `dictStateType` is available. Unsupported requested states are normalized to the smallest supported state greater than or equal to the request, or to the item's highest supported state when no higher state exists. Empty slots are left untouched.

`SonyuTargetPositionId` uses the same compatible-point and exact-position policy during delayed Aibu → Sonyu transitions. `SonyuPositionFallback` is used only when the preferred target cannot be used.

The countdown overlay is enabled by default so users can see that an automatic mode change is pending. It reads the controller's actual remaining time. When Configuration Manager or the game's Config scene has input priority, the timer and overlay pause together and display `PAUSED`.

## 03 - Finish actions (AutoKiss only)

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

## 04 - Distance (AutoKiss only)

| Setting | Default | Description |
| --- | ---: | --- |
| `UseWorldDistance` | `false` | Includes world-space distance in trigger decisions. |
| `StartDistance` | `0.20` | Maximum distance that may begin a kiss. |
| `EndDistance` | `0.40` | Distance threshold used while an active kiss is evaluated. |
| `ReferenceFov` | `60` | Reference vertical FOV for optical distance. |

With `UseWorldDistance = false`, AutoKiss uses optical distance. With it enabled, AutoKiss uses the smaller valid value of world and optical distance for entry and continuation.

## 05 - Detection (AutoKiss only)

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

After a dedicated Aibu proximity exit, move outside StartDistance after cleanup before approaching again. This prevents immediate re-entry from a restored camera position. These are proximity-mode settings. Spatial entry/exit checks are bypassed while `AlwaysKiss` is active; `CooldownSeconds` still prevents immediate restart loops after cleanup or failure.

## 06 - Shortcuts (AutoKiss) / 03 - Shortcuts (AutoHSetup)

`ToggleAlwaysKissKey` defaults to `K`. All other shortcuts default to `Not Set`.

| Setting | Availability |
| --- | --- |
| `ToggleAutoKissKey` | Normal configuration; default `Not Set` |
| `ToggleAlwaysKissKey` | Normal configuration; default `K` |
| `ToggleAibuKissModeKey` | Advanced configuration; default `Not Set`; not exposed in the in-game panel |
| `TogglePanelKey` | Normal configuration; default `Not Set` |

AutoHSetup icon and panel are available at each loaded Free H entry when gameplay shells are absent; AutoHSetup toggle/capture/input blocking are inactive elsewhere. Both icons are on the right (AutoHSetup below AutoKiss), normally at y=98 and y=146 pixels respectively, and are clamped to the screen; windows may overlap but leave the icon column clear. The AutoKiss panel exposes the three normal shortcuts (panel, AutoKiss, AlwaysKiss). The advanced Aibu mode shortcut is configurable only in Configuration Manager. AutoHSetup exposes only TogglePanelKey. The panel key takes priority over other shortcuts when the panel is available. For AutoKiss, at most one eligible shortcut action runs per frame, in this order: panel, debug overlay, AutoKiss toggle, AlwaysKiss toggle, Aibu mode toggle, debug target cycle, debug manual action. This also applies to simultaneous distinct keys within AutoKiss. The two independent plugins do not coordinate shortcut assignments; use distinct keys. External settings UI and its release grace suppress runtime shortcuts and cancel shortcut capture. Use the Close button even when the icon is hidden. If both the icon and shortcut are disabled, reconfigure them in Configuration Manager. Click the shortcut value, then press the desired key while optionally holding Ctrl/Alt/Shift. Esc cancels; Backspace/Delete clears the binding to `Not Set`. **Reset** restores the setting default (`K` for `ToggleAlwaysKissKey`, `Not Set` for the other three).

## 07 - Aibu (AutoKiss only; Advanced settings)

| Setting | Default | Description |
| --- | ---: | --- |
| `RestoreAibuContext` | `true` | Captures and restores the previous Aibu item after a plugin-owned kiss. |
| `RestartAibuItem` | `true` | Restarts the captured Aibu item when the game method is available. |
| `BlockExistingMouthAction` | `true` | Prevents AutoKiss from starting over an already-selected mouth action. |
| `RestoreDelaySeconds` | `0.12` | Delay before restoring the captured Aibu item. |

With `UseAibuKissMode = true` (the default), AutoKiss enters the game's native `HandCtrl.OnCollision()` mouth path so the game initializes `action`, `ctrl=drag`, `isKiss`, and the dedicated Aibu kiss camera exactly as it does for a real mouth click. AutoKiss then reports left button 0 as held only inside that primary HandCtrl's drag action while it owns the kiss. With `UseAibuKissMode = false`, AutoKiss does not enter that dedicated mouth path and instead uses the generic `AddKiss` / `DragStart` trigger used by the other H modes. On automatic dedicated exit, the same live native drag is released through the game’s own release path if no real left input is held; captured restoration occurs only after native release. Other input and other `HandCtrl` instances remain unmodified. The optional provider start arbitration is limited to the same owned native action.

`UseAibuKissMode` is in `01 - General`, not `07 - Aibu`. `EnableInAibu` in `02 - Modes` independently determines whether automatic acquisition is allowed in Aibu. The four recovery settings in `07 - Aibu` retain their keys and defaults; all four are Advanced settings. This setting is independent of `AlwaysKiss`: `AlwaysKiss` controls spatial entry/exit ownership, while `UseAibuKissMode` chooses the Aibu-specific game-side kiss implementation. The recovery path remains conservative and restores only the captured item when the same H-scene context remains valid.

## 08 - Debug (AutoKiss only)

All entries in this section are Advanced settings, visible in Configuration Manager whenever Advanced settings is enabled, regardless of `DebugMode`. DebugMode still controls execution of diagnostic tools. AutoHSetup has no DebugMode or debug section; it keeps normal operational and failure logs and a fixed 0.75-second scene scan interval.

| Setting | Default | Description |
| --- | ---: | --- |
| `ToggleOverlayKey` | `Not Set` | Toggles the diagnostic overlay. |
| `CycleTargetKey` | `Not Set` | Cycles the selected female target for diagnostics. |
| `ManualKissKey` | `Not Set` | Starts/stops the kiss engine manually for testing. |
| `Overlay` | `true` | Shows the diagnostic overlay while Debug Mode is enabled. |
| `LogSamples` | `true` | Writes diagnostic summaries to the BepInEx log (periodic for AutoKiss). |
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

The in-game AutoKiss panel is intentionally different: opening or using it during H does **not** release an active AutoKiss or suppress automatic acquisition. The panel consumes its own pointer input to reduce click-through into the game. The AutoHSetup panel is available only at the Free H entry screen. During H, its startup automation and countdown pause when external settings UI has input priority.

## Panel labels

AutoKiss exposes `StartDistance` and `EndDistance` in the `Kiss Distance (Camera-to-Mouth)` panel section. The buttons adjust the same values used by Configuration Manager by 0.01 m per click, within their existing configuration ranges (0.01–3.00 m and 0.01–5.00 m). Keep EndDistance above StartDistance. The AutoKiss panel labels `AutoKissEnabled` as `AutoKiss` and `AlwaysKiss` as `Always Kiss`. Both panels use Aibu (Tease), Houshi (Serv), Sonyu (Insert) in user-facing mode labels, without renaming keys, enum values or catalog IDs.
