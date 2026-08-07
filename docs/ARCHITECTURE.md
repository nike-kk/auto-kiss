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
