# AutoKiss Flow

AutoKiss Flow is a BepInEx 5 plugin for **Koikatsu (KK)** and **Koikatsu Sunshine (KKS)**. In non-VR H scenes, it can start the game's kiss action from camera-to-mouth proximity or keep automatic kiss ownership active independently of camera position with the optional `AlwaysKiss` mode.

Automatic kissing remains the core feature; AutoKiss Flow also owns proximity detection, mode filtering, finish-action policy, and its runtime state machine. The game-side kiss action can use AutoKiss's built-in engine or SensibleH as an optional fallback/provider.

> **Version:** `0.5.0`

Japanese: [README.ja.md](README.ja.md)  
Simplified Chinese: [README.zh-CN.md](README.zh-CN.md)

## Supported games

| Game | Plugin DLL | Release archive |
| --- | --- | --- |
| Koikatsu | `KK_AutoKissFlow.dll` | `AutoKissFlow_v0.5.0_KK.zip` |
| Koikatsu Sunshine | `KKS_AutoKissFlow.dll` | `AutoKissFlow_v0.5.0_KKS.zip` |

KK and KKS use separate builds. Install only the DLL for the target game.

## Features

- Starts kisses from camera-to-mouth proximity in normal, non-VR H scenes.
- Enables optional `AlwaysKiss` mode to bypass camera position, viewport, angle, and distance entry/exit conditions while letting Aibu independently use the game's dedicated kiss mode via `UseAibuKissMode`.
- Selects the visibly closer female mouth in multi-partner proximity mode while keeping `AlwaysKiss` on the H scene's primary female partner.
- Uses FOV-aware optical distance by default for better behavior with camera mods.
- Includes optional world-space distance in proximity decisions.
- Supports independent enable/disable settings for Aibu, Houshi, and Sonyu.
- Uses the game's dedicated Aibu kiss camera and held mouth action when `UseAibuKissMode = true`, or the generic AutoKiss trigger path when it is disabled.
- Selects a preferred initial H point with two dropdowns matching the game's HPointMove flow: a semantic location type such as Laying/Standing and a two-digit point number `00`-`29`. The number is interpreted as the zero-based point ordinal within the selected type, following the game's native H-point list order.
- Shows an optional compact AutoKiss Flow panel on the Free H character/map selection screen and keeps it available during non-VR H scenes through a hover-only top-right icon; the panel also edits the three normal runtime shortcuts.
- Selects an initial Aibu, Houshi, or Sonyu position from the installed game catalog and first moves to the nearest compatible H point when the current point cannot run it; KKS retains its native `MovePointByChangeAnim` path as an additional fallback.
- Overrides the primary female character's initial clothing state with `Game Default`, `Dressed`, `Half 1`, `Half 2`, `Undressed`, or per-slot `Custom` values without modifying the character card.
- Transitions eligible H scenes whose final initial mode is Aibu to Sonyu after a configurable delay, and shows the countdown on screen by default.
- Discovers selectable Sonyu positions for the delayed transition from the installed game catalog, with `Missionary / normal position`, `First Available`, and fallback behavior.
- Provides four policies for finish actions during AutoKiss.
- Continues or immediately resumes AutoKiss after position changes when the new position still satisfies the start conditions.
- Restores an interrupted Aibu item after a plugin-owned kiss when configured.
- Supports SensibleH as an optional kiss engine and gaze provider.
- Controls neck target, eye target, blinking, and eye openness when AutoKiss owns gaze.
- Includes optional debug logging and an on-screen diagnostics overlay.

AutoKiss Flow does not implement tongue animation, forced French kiss, mouth blend-shape animation, or saliva effects.

## Requirements

### Runtime

- Koikatsu or Koikatsu Sunshine
- BepInEx 5

### Building from source

- Windows
- Visual Studio or Visual Studio Build Tools with MSBuild
- .NET Framework 3.5 Targeting Pack for KK
- .NET Framework 4.6 Targeting Pack for KKS
- Reference assemblies for the target game and BepInEx

Prepare the build-time reference assemblies described in [docs/BUILDING.md](docs/BUILDING.md) before compiling. Local reference files may be kept under `.dependencies/`, which is ignored by Git.

## Installation

1. Download the archive for your game.
2. Extract it into the game root.
3. Confirm that the DLL is installed at one of the following paths:

```text
BepInEx/plugins/AutoKissFlow/KK_AutoKissFlow.dll
```

```text
BepInEx/plugins/AutoKissFlow/KKS_AutoKissFlow.dll
```

> **Upgrading from the old `AutoKiss` DLL name:** remove `KK_AutoKiss.dll` / `KKS_AutoKiss.dll` before installing AutoKiss Flow so BepInEx does not load two copies of the same plugin GUID.

The configuration file is created on first launch:

```text
KK:  BepInEx/config/com.autokiss.kk.cfg
KKS: BepInEx/config/com.autokiss.kks.cfg
```

## Default behavior

- Plugin: enabled
- Proximity AutoKiss: enabled
- AlwaysKiss: disabled
- Aibu: disabled
- Use Aibu kiss mode: enabled
- Override initial H location: disabled
- Initial H location type: `Standing`
- Initial H location number: `00`
- Free H pre-start settings panel: enabled
- Override initial H position: disabled
- Initial H position: `Game Default`
- Override initial female clothing: disabled
- Initial female clothing preset: `Dressed`
- Auto-transition initial Aibu to Sonyu: disabled
- Aibu-to-Sonyu delay: `10 s`
- Aibu-to-Sonyu countdown: enabled
- Countdown style: `ProgressBarAndSeconds`
- Sonyu target position: `Missionary / normal position (Auto)`
- Houshi: disabled
- Sonyu: enabled
- Start distance: `0.20 m`
- End distance: `0.40 m`
- World distance: disabled
- Kiss engine provider: `Auto`
- Gaze provider: `Auto`
- Debug mode: disabled
- Diagnostics overlay: enabled when Debug mode is enabled
- Diagnostic log samples: enabled when Debug mode is enabled
- AlwaysKiss shortcut: `K`
- Other keyboard shortcuts: `Not Set`

> **Aibu note:** Aibu is disabled by default. If Aibu, `UseAibuKissMode`, and `AlwaysKiss` are enabled together, the dedicated Aibu kiss camera can keep normal H-scene controls unavailable. Press `K` (default AlwaysKiss shortcut) or open settings with `F1` and turn `AlwaysKiss` off.

`KissEngineProvider = Auto` tries the built-in AutoKiss engine first. SensibleH is used only as a fallback when the built-in game-side kiss path cannot start the kiss.

## Configuration

Settings are grouped in functional order:

1. General
2. Modes
3. H scene flow
4. Finish actions
5. Distance
6. Detection
7. Aibu
8. Gaze and eyes
9. Compatibility
10. Shortcuts
11. Debug

Debug-only settings are hidden unless `DebugMode` is enabled. Debug-only shortcuts are grouped under **11 - Debug**, not **10 - Shortcuts**. See [docs/CONFIGURATION.md](docs/CONFIGURATION.md) for the complete reference.

## Repositories

- GitHub: https://github.com/nike-kk/auto-kiss
- Codeberg mirror: https://codeberg.org/nike-kk/auto-kiss

## Building

```cmd
build.cmd
```

`build.cmd` asks which target to build, whether to use the local `.dependencies/` reference directory, and, if not, which reference root to use.

PowerShell equivalents:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KK
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KKS
```

Build both release archives:

```cmd
build-all.cmd
```

or:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build-all.ps1"
```

Output:

```text
dist/AutoKissFlow_v0.5.0_KK.zip
dist/AutoKissFlow_v0.5.0_KKS.zip
dist/SHA256SUMS.txt
```

See [docs/BUILDING.md](docs/BUILDING.md) for reference layout and command options.

## Optional plugin compatibility

AutoKiss Flow detects optional integrations at runtime; they are not compile-time dependencies.

- **SensibleH** can act as an optional kiss-engine fallback and can own gaze control.
- SensibleH in `Disable`, or `VrOnly` during a non-VR scene, is treated as non-operational.
- **CyuNoVR** is inspected only for diagnostics and external-plugin conflict information.
- AutoKiss Flow does not change another plugin's configuration automatically.

See [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md).

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Building](docs/BUILDING.md)
- [Configuration](docs/CONFIGURATION.md)
- [Compatibility](docs/COMPATIBILITY.md)
- [Testing](docs/TESTING.md)
- [Release procedure](RELEASING.md)

## License

AutoKiss Flow source code is released under the [MIT License](LICENSE).
