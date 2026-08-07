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
- the proximity state machine;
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

`FemaleResolver` discovers female character rigs periodically, then rescales the already-discovered targets every frame as the camera moves. In scenes with more than one female character:

- targets behind the active camera are rejected for normal selection;
- visible mouths are preferred over off-screen mouths;
- target distance follows the same optical/world-distance policy used for AutoKiss triggering;
- a small distance hysteresis keeps the current target when two mouths are almost equally close;
- when another target becomes meaningfully closer, the current plugin-owned kiss is released before the state machine arms against the newly selected mouth.

This logic chooses the proximity target only. It does not explicitly tell the game or an external kiss engine which female character must receive the game-side kiss action.

## Mouth anchor resolution

Proximity calculations use a stable facial mouth anchor rather than a tongue transform. `FemaleResolver` resolves mouth position as follows:

- exact `cf_J_MouthCavity` and `cf_J_MouthBase` anchors are preferred;
- known facial mouth candidates must remain within `0.14` head-local units of the resolved head transform;
- unknown mouth-like transforms are not guessed as proximity anchors;
- `o_tang` and `cf_J_Tang_*` are never used as proximity anchors;
- if no trustworthy mouth transform is available, a deterministic head-relative fallback point is used.

The same resolved point feeds viewport tests, look/face angles, optical/world distance, and multi-partner target scoring. This avoids a displaced tongue object causing either a missed kiss or a false-positive trigger.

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
