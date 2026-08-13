# Architecture

AutoKiss Flow separates automatic-kiss policy, game-side kiss execution, H-scene flow automation, visual ownership, and UI input handling. The code does not reference `Assembly-CSharp.dll` directly; game types are resolved through tolerant reflection so one source tree can support both KK and KKS.

## Runtime composition

```text
Unity lifecycle
    ↓
Plugin
    ↓
AutoKissSession
    ├─ HSceneDetector
    ├─ DesktopCameraResolver
    ├─ FemaleResolver
    ├─ ProximityCalculator
    ├─ CompatibilityManager
    ├─ ProximityKissController
    │    └─ StandardKissBridge
    ├─ VisualEnhancementDriver
    ├─ HSceneFlowController
    │    ├─ HSceneLocationBridge
    │    ├─ HSceneTransitionBridge
    │    └─ HSceneAppearanceBridge
    ├─ PreHSettingsPanel / HSceneFlowOverlay
    └─ DebugOverlay / DiagnosticFormatter
```

## Ownership boundaries

AutoKiss Flow owns:

- non-VR H-scene detection;
- gameplay camera and female target selection;
- optical/world distance calculation;
- the automatic-kiss state machine, including proximity and `AlwaysKiss` policies;
- Aibu/Houshi/Sonyu mode filtering;
- finish-action policy selection;
- continuation across position/context changes;
- one-shot H-scene start/transition automation;
- plugin-owned gaze/eye changes when the configured provider permits them;
- its in-game settings UI and diagnostic state.

The actual game-side kiss action is delegated to a kiss engine:

- **AutoKiss engine**: game-native `HFlag`, `HandCtrl`, `AddKiss`, `DragStart`, and Aibu mouth paths;
- **SensibleH engine**: optional runtime integration when SensibleH is operational.

`KissEngineProvider = Auto` tries the AutoKiss engine first and permits SensibleH only as a fallback. Proximity/AlwaysKiss policy, mode filters, finish behavior, and H-scene flow remain owned by AutoKiss Flow regardless of the selected kiss engine.

Gaze is a separate ownership domain from kiss execution. `GazeProvider = Auto` yields neck/eye ownership to SensibleH when its EyeNeck feature is operational; otherwise `VisualEnhancementDriver` changes only the properties it owns and restores only state it captured and modified.

## Proximity pipeline

### Gameplay camera resolution

`DesktopCameraResolver` identifies the player-view camera primarily from camera role and hierarchy rather than mouth visibility. This prevents an off-screen mouth from causing a UI, RenderTexture, or auxiliary camera to become the proximity origin.

- cameras below `Canvas`, `UI`, `GUI`, or `EventSystem` hierarchy segments are rejected;
- `Camera.main` and the normal `HScene/CameraBase` hierarchy receive strong positive weight;
- RenderTexture and back/auxiliary cameras are penalized;
- mouth viewport visibility is only a tie-breaker;
- the current valid camera is retained unless a meaningfully stronger gameplay candidate appears.

### Female target selection

`FemaleResolver` discovers character hierarchies at H-scene startup, during a short warm-up, and when cached targets become invalid. In proximity mode, already-discovered targets are rescored as the camera moves.

For multi-female scenes, targets behind the camera are rejected, visible mouths are preferred, and distance uses the same optical/world policy as the kiss trigger. A small hysteresis prevents rapid target oscillation. If another target becomes meaningfully closer, AutoKiss Flow releases the current plugin-owned kiss before re-arming against the new target.

This chooses the proximity target only; it does not force the game or an external kiss engine to execute a per-character kiss action. With `AlwaysKiss`, the H scene's primary female (`lstFemale[0]` with the primary `hand`) is preferred instead of camera-driven partner switching.

### Mouth anchor resolution

Proximity uses a stable facial mouth anchor rather than tongue transforms:

- exact `cf_J_MouthCavity` and `cf_J_MouthBase` anchors are preferred;
- known facial candidates must remain within `0.14` head-local units of the resolved head;
- unknown mouth-like transforms are not guessed;
- `o_tang` and `cf_J_Tang_*` are never proximity anchors;
- if no trustworthy mouth transform exists, a deterministic head-relative fallback is used.

The same resolved point feeds viewport tests, look/face angles, optical/world distance, and target scoring.

### Distance model

Optical distance is the default trigger metric:

```text
opticalDistance = cameraDepth × tan(currentFov / 2) / tan(referenceFov / 2)
```

This allows FOV changes to affect perceived proximity. When `UseWorldDistance` is enabled, entry and continuation use the smaller valid value of world and optical distance.

`AlwaysKiss` bypasses the spatial entry/exit envelope but still refreshes the game-side action context, applies mode filters, respects finish policy, and yields to unsafe or conflicting H actions.

## Game-side kiss execution

### Dedicated Aibu kiss mode

`UseAibuKissMode = true` uses the game's native Aibu mouth-entry and hold flow. AutoKiss Flow invokes `HandCtrl.OnCollision()` with a narrowly scoped replacement for its left-button-down check so the game initializes its own mouth action, private hand state, and dedicated kiss camera. While AutoKiss Flow owns that Aibu kiss, the primary `HandCtrl`'s drag/compatibility kiss path sees button 0 as held.

The Harmony input replacements apply only to the exact AutoKiss-owned invocation/context and fall through to real Unity input otherwise. Stop, finish takeover, context replacement, disposal, or disabling `UseAibuKissMode` releases the hold gate and allows normal game cleanup.

With `UseAibuKissMode = false`, Aibu uses the generic `AddKiss` / `DragStart` bridge instead. This choice is independent of `AlwaysKiss`, which controls spatial ownership rather than the Aibu execution path.

### Finish-action tracking

`HFlag.finish` can remain sticky after a finish request, so it is not treated as the authoritative duration of a finish action. `StandardKissBridge` tracks a finish sequence from finish edges/click values, observed `SetPlay` transitions, animation state, Animator transitions, and Houshi `rePlay` when available.

The selected finish policy can stop the kiss, suppress the finish, keep the kiss while allowing the finish, or choose randomly once per finish sequence.

## H-scene flow automation

`HSceneFlowController` owns one-shot H-scene start/transition policy. It waits until `HSceneProc`, `HFlag`, the created female, current animation, and the full/current-use animation lists are ready. Retryable startup absence is retried briefly; permanent incompatibility falls back according to the configured policy.

A concrete H position is the primary request. The configured H location is a preference and may be replaced by the nearest H point that can run the requested animation.

### H-point selection

`HSceneLocationBridge` uses target-specific H-point sources:

- **KKS**: live `HSceneProc.closeHpointData` produced by the game's `GetCloseCategory` flow;
- **KK**: vanilla H-point prefab discovery.

`InitialHLocationCategory` resolves a semantic HPointMove category such as Laying/Standing/Wall. `InitialHLocationNumber` is the zero-based ordinal within the physical points that belong to that category, preserving native list order. Direct movement uses `HSceneProc.ChangeCategory(HPointData, category)`.

### Position transitions and clothing

`HSceneTransitionBridge` caches the full animation catalog (`lstAnimInfo`) and the current-H-point usable list (`lstUseAnimInfo`). Before a concrete initial or delayed Sonyu position is requested, AutoKiss Flow prepares a compatible H point when necessary. KKS can additionally fall back to the game's native `MovePointByChangeAnim` relocation path.

`HSceneAppearanceBridge` applies clothing only to the primary H-scene female after the actual `ChaControl` and its supported clothing-state table are available. Unsupported requested states are normalized to the nearest supported state at or above the request, or to the highest supported state when no higher state exists; empty slots are skipped.

The delayed Aibu → Sonyu transition reuses the same compatible-point and exact-position policy.

## Settings UI input ownership

BepInEx Configuration Manager and the game's own `Config` scene have priority over AutoKiss. `InputUiGate` detects these UIs without recurring scene-wide scans. Entering either one releases a plugin-owned kiss and suppresses new acquisition/resume; a short `0.25 s` grace covers the UI transition back to gameplay.

The in-game AutoKiss Flow panel has different semantics. On Free H and non-VR H scenes it consumes IMGUI pointer events and uses a best-effort `Input.ResetInputAxes()` on mouse-down to reduce click-through, but merely opening, hovering, or operating the panel during H does not release or suppress AutoKiss. H-scene flow automation may pause while its own settings are being edited.

During H, the collapsed top-right icon is transparent until hovered and remains visible while expanded. Shortcut capture temporarily owns keyboard input so an assigned key does not also fire an existing AutoKiss shortcut in the same frame.

## Runtime discovery and caching

Scene-wide Unity searches are recovery/discovery operations rather than normal polling:

- H-scene controller, `ChaControl`, mouth/head, `HandCtrl`, `HFlag`, and `HSceneProc` references are cached and rebound only when invalidated;
- a valid gameplay camera is retained instead of repeatedly enumerating all cameras;
- optional-plugin type lookup caches found and missing types, with missing entries invalidated when later assemblies load;
- compatibility configuration entries are discovered once and reused;
- proximity samples and diagnostic state are allocated only when needed;
- expensive safety reflection is deferred until required by the current state.

When `AutoKissEnabled` is off and no manual/debug action requires runtime data, normal scene, proximity, camera, compatibility, and action-bridge polling are skipped. H-scene flow automation remains independent and can still run when its own features are enabled.

## Cross-game and compatibility strategy

- KK target framework: .NET Framework 3.5
- KKS target framework: .NET Framework 4.6
- compile-time constants: `KK` or `KKS`
- game and optional-plugin APIs: reflection
- Harmony API differences: `HarmonyPatchCompat`

Optional integrations are runtime-only; see [COMPATIBILITY.md](COMPATIBILITY.md).

## Deliberate exclusions

AutoKiss Flow does not implement:

- forced French kiss;
- tongue animation;
- mouth blend-shape animation;
- saliva rendering;
- VR support.

These exclusions keep kiss automation ownership narrow and reduce conflicts with specialized H-scene plugins.
