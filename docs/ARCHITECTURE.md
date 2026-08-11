# Architecture

AutoKiss is organized around a small number of runtime responsibilities. The code avoids direct references to `Assembly-CSharp.dll`; game types are resolved through tolerant reflection so the same source tree can support KK and KKS.

## Runtime flow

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
    └─ DebugOverlay / DiagnosticFormatter
```

## Core ownership

AutoKiss always owns:

- non-VR H-scene detection;
- camera and female target selection;
- optical/world distance calculation;
- the automatic-kiss state machine, including proximity and `AlwaysKiss` policies;
- mode filtering;
- finish-action policy selection;
- continuation after position changes;
- debug state production.

The actual game-side kiss action is delegated to a kiss engine:

- **AutoKiss engine**: game-native `HFlag`, `HandCtrl`, `AddKiss`, and `DragStart` paths;
- **SensibleH engine**: optional runtime integration when SensibleH is operational.

`KissEngineProvider = Auto` tries the AutoKiss engine first and permits SensibleH only as a fallback.

## Gaze ownership

Neck, eye direction, blink, and eye-openness control are a separate ownership domain from kiss execution.

- `GazeProvider = Auto` yields to SensibleH when its EyeNeck feature is operational.
- Otherwise, `VisualEnhancementDriver` owns only the properties it actually changes.
- Restoration is ownership-based; AutoKiss does not restore state it did not capture and modify.

## Finish-action tracking

Sticky `HFlag.finish` values are not treated as the authoritative duration of a finish action. `StandardKissBridge` tracks a finish sequence using:

- finish-value edges;
- finish click values;
- observed `SetPlay` transitions;
- current animation name;
- Animator transition state;
- Houshi `rePlay` when available.

The selected finish policy can stop the kiss, suppress the finish, keep the kiss while allowing the finish, or choose randomly per finish sequence.

## Gameplay camera resolution

`DesktopCameraResolver` identifies the player-view camera primarily from camera role and hierarchy rather than from whether the current mouth is visible. This is important because looking far away from a character must not cause a different live Unity camera to become the proximity origin.

- cameras below `Canvas`, `UI`, `GUI`, or `EventSystem` hierarchy segments are rejected as gameplay cameras;
- `Camera.main` and the normal `HScene/CameraBase` hierarchy are strong positive signals;
- RenderTexture and back/auxiliary cameras are penalized;
- mouth viewport visibility is only a small tie-breaker and cannot dominate camera identity;
- while the selected camera remains valid, another camera must exceed it by a meaningful score margin before AutoKiss switches;
- a genuinely stronger camera, such as a newly activated gameplay `MainCamera`, can still replace the current selection.

The diagnostics overlay reports full candidate transform paths and the reason the current camera was retained or replaced.

## Multi-partner target selection

`FemaleResolver` performs character hierarchy discovery when an H scene is first resolved, during a short warm-up, or after a cached target becomes invalid. In proximity mode it then rescales the already-discovered targets every frame as the camera moves. In scenes with more than one female character:

- targets behind the active camera are rejected for normal selection;
- visible mouths are preferred over off-screen mouths;
- target distance follows the same optical/world-distance policy used for AutoKiss triggering;
- a small distance hysteresis keeps the current target when two mouths are almost equally close;
- when another target becomes meaningfully closer, the current plugin-owned kiss is released before the state machine arms against the newly selected mouth.

This logic chooses the proximity target only. It does not explicitly tell the game or an external kiss engine which female character must receive the game-side kiss action.

When `AlwaysKiss` is active, camera proximity no longer selects the logical partner. `StandardKissBridge` exposes the H scene's primary female (`lstFemale[0]`, paired with the primary `hand` controller), and `FemaleResolver` prefers that target for diagnostics and gaze effects. The actual kiss action still remains a game-context action rather than a per-character command.

## Mouth anchor resolution

Proximity calculations use a stable facial mouth anchor rather than a tongue transform. `FemaleResolver` resolves mouth position as follows:

- exact `cf_J_MouthCavity` and `cf_J_MouthBase` anchors are preferred;
- known facial mouth candidates must remain within `0.14` head-local units of the resolved head transform;
- unknown mouth-like transforms are not guessed as proximity anchors;
- `o_tang` and `cf_J_Tang_*` are never used as proximity anchors;
- if no trustworthy mouth transform is available, a deterministic head-relative fallback point is used.

The same resolved point feeds viewport tests, look/face angles, optical/world distance, and multi-partner target scoring. This avoids a displaced tongue object causing either a missed kiss or a false-positive trigger.

## Runtime discovery and caching

Scene-wide Unity searches are treated as recovery/discovery operations rather than normal polling:

- a resolved H-scene controller is reused while its Unity component remains alive and active;
- resolved `ChaControl`, mouth, and head references are cached after H-scene warm-up;
- `HandCtrl`, `HFlag`, and `HSceneProc` are discovered in one pass and rebound only when the cached action context changes;
- finish Animator lookup never falls back to a per-frame scene-wide `ChaControl` scan;
- a stable gameplay camera is retained without repeatedly enumerating `Camera.allCameras`; a full camera scan is triggered by camera invalidation or a changed eligible `MainCamera`;
- optional-plugin type lookup caches both found and missing types, with missing-type cache invalidation on later assembly loads;
- CyuNoVR configuration discovery is performed once and the resolved configuration entry is reused;
- the proximity calculator reuses one frame-sample object instead of allocating a new diagnostics object every update;
- diagnostic state objects are constructed only when sample logging or the overlay actually requests them;
- idle game-state safety reflection is deferred until the spatial entry envelope is satisfied, while an already-observed finish sequence continues to be maintained until it settles.

When `AutoKissEnabled` is off and no manual plugin-owned kiss or active diagnostics require runtime data, scene, proximity, camera, compatibility, and action-bridge polling are skipped. A configured manual debug kiss performs a one-shot H-scene detection when invoked.

`AlwaysKiss` reuses the same controller and game-side bridge but bypasses the spatial entry/exit envelope. It still refreshes the H action context, applies mode filters, respects finish policy, and yields to unsafe/conflicting game actions. Position or camera changes do not stop an AlwaysKiss-owned action solely because spatial data changed.


## Dedicated Aibu kiss mode

`UseAibuKissMode` selects an Aibu-specific bridge. In the native KK flow, a mouth click is initialized by `HandCtrl.OnCollision()`: that path sets the private hand state (`action=action`, `ctrl=drag`, `isKiss=true`), switches to the Aibu kiss camera, and calls `AddKiss()`. The earlier `AddKiss()`/`DragStart()`-only bridge did not initialize that private state, so `HAibu` could enter `K_Touch`/`K_Loop` and then immediately leave when it observed `hand.action == none`.

The native mouth action then runs through `HandCtrl.DragAction()`. `DragAction()` calls `FinishDrag()` and `FinishAction()` when the physical left mouse button is no longer held. When `UseAibuKissMode = true`, AutoKiss therefore uses two narrow Harmony gates:

- `HandCtrl.OnCollision()` has only its `Input.GetMouseButtonDown(int)` calls wrapped. During the single AutoKiss start invocation, button 0 is reported as pressed for the exact primary `HandCtrl`; this lets the game execute its own complete mouth-start sequence instead of AutoKiss reconstructing private state manually.
- `HandCtrl.DragAction()` has only its `Input.GetMouseButton(int)` calls wrapped. While AutoKiss owns an automatic Aibu kiss and `UseAibuKissMode` is enabled, button 0 is reported as held for that same primary `HandCtrl`.
- `HandCtrl.KissAction()` receives the same held-button wrapper only as a compatibility fallback for game variants; the normal native Aibu mouth path uses `ctrl=drag` and therefore `DragAction()`.
- every wrapper falls through to the real Unity input state outside its narrowly scoped AutoKiss gate, so ordinary clicks, other Aibu actions, and secondary `HandCtrl` instances remain unmodified.
- stop, finish takeover, context replacement, disposal, or disabling `UseAibuKissMode` releases the hold gate and lets the game's normal `DragAction()` cleanup run.

`UseAibuKissMode` defaults to `true`. Setting it to `false` bypasses the dedicated native Aibu mouth-entry/hold path and uses the generic `AddKiss` / `DragStart` bridge instead. This remains independent of `AlwaysKiss`, which only controls spatial start/stop ownership.

## Distance model

Optical distance is the default trigger metric:

```text
opticalDistance = cameraDepth × tan(currentFov / 2) / tan(referenceFov / 2)
```

This lets a camera mod's FOV changes contribute to perceived distance. When `UseWorldDistance` is enabled, entry and continuation use the smaller valid value of world and optical distance.

## Cross-game strategy

- KK target framework: .NET Framework 3.5
- KKS target framework: .NET Framework 4.6
- Compile-time constants: `KK` or `KKS`
- Game and optional-plugin APIs: reflection
- Harmony API differences: `HarmonyPatchCompat`

## Public boundaries

AutoKiss does not implement:

- forced French kiss;
- tongue animation;
- mouth blend-shape animation;
- saliva rendering;
- VR support.

These exclusions keep the plugin focused and reduce conflict with specialized H-scene plugins.

### Settings UI input ownership

`InputUiGate` gives both BepInEx Configuration Manager and the game's own `Config` scene priority over AutoKiss. Configuration Manager remains an optional reflection-only integration whose instance and `DisplayingWindow` property are cached. The game settings UI is detected cheaply through Unity `SceneManager` using the standard `Config` scene name. Entering either UI releases a plugin-owned kiss and suppresses new acquisition/resume; a `0.25 s` release grace bridges Configuration Manager → game Config and Config → H-scene transitions. This avoids recurring scene-wide object scans and prevents dedicated Aibu mouth startup from fighting either UI for `GameCursor`, cursor lock, or keyboard input.
## H-scene flow automation

`HSceneFlowController` owns one-shot H-scene progression policy. It captures the initial resolved H mode, pauses the Aibu delay while settings UI owns input, cancels the delayed transition if the user leaves Aibu, and suppresses new automatic kiss acquisition briefly while a Sonyu change settles.

`HSceneTransitionBridge` caches the active `HSceneProc`, `HFlag`, usable animation lists, and the game's animation-change entry points. Concrete selector choices resolve by the selected Sonyu animation ID from the already-filtered `lstUseAnimInfo[2]` list, so game availability/release restrictions remain authoritative. The special `Missionary / 正常位 (Auto)` choice resolves by the live animation name instead of assuming that KK and KKS assign the same numeric ID; `First Available` selects the first currently usable Sonyu entry. `HSceneFlowPatchGate` retains KK's known `appointAction = 4` startup shortcut only on KK. KKS deliberately avoids that numeric assumption and queues the selected live Sonyu candidate after H initialization through the same `selectAnimationListInfo` state consumed by the vanilla H-scene controller.

`SonyuPositionCatalog` uses game-specific catalog loaders. KK reads the tab-separated `AnimationInfo_02` text data. KKS reads `AnimationInfoData` assets from the `h/list/` bundles, applying `AssetBundleCheck.IsFile` and `HFlag.BundleCheck` before loading them, matching the KKS animation-data model used by established modding utilities. The catalog is supplemented from `HSceneProc.lstAnimInfo[2]` / `lstUseAnimInfo[2]` when a scene is available, persisted as an ID/name cache in the BepInEx config directory for future launches, and never scanned per frame. The current `lstUseAnimInfo[2]` IDs are tracked separately as transient H-point availability metadata so the selector can distinguish installed positions from positions usable at the current location. `SonyuPositionSelector` keeps concrete selections as integer IDs plus two negative AutoKiss-only sentinel values and presents the discovered names through Configuration Manager's optional `CustomDrawer` hook.

The flow layer does not change `HFlag.mode` directly and does not construct H animation state itself. Before a timed transition, `AutoKissSession` releases any plugin-owned kiss, then lets the vanilla H-scene controller perform animation, camera, HandCtrl, IK, and position cleanup/reinitialization.

H-scene flow remains independent from `AutoKissEnabled`. When only flow automation is active, the session performs H-controller detection but intentionally skips camera and female-mouth discovery to preserve the no-periodic-scan performance rules introduced in v0.1.2.
