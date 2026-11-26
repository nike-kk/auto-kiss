# Development and release

User instructions: [English](../README.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md). Full settings: [Configuration](CONFIGURATION.md).

## Build

Supported targets are desktop KK and KKS only. VR executables, VR launch arguments and detected VR H scenes are excluded, as is Studio. Both plugins use BepInEx 5, the target-specific Unity references and Harmony. Configuration Manager is optional. SensibleH 1.2.6 integration is scoped and fails open when optional methods are unavailable; other versions are not guaranteed.

Both products build separate DLLs for Koikatsu (KK) and Koikatsu Sunshine (KKS). The two targets use different Unity reference sets and different .NET Framework target versions.

### Toolchain

- Windows
- Visual Studio or Visual Studio Build Tools
- MSBuild
- .NET Framework 3.5 Targeting Pack for KK
- .NET Framework 4.6 Targeting Pack for KKS

A newer .NET Framework runtime does not replace the required targeting pack.

### Reference assemblies

The build requires BepInEx, Harmony, and Unity reference assemblies for the selected target. The current baseline requires the six-parameter Harmony.Patch API provided by the reference 0Harmony.dll; older four/five-parameter-only APIs are not supported.

For local development, the build scripts look for the following layout under `.dependencies/` when `-GameRoot` is omitted. `.dependencies/` is ignored by Git and is not part of the published repository.

```text
.dependencies/
├─ BepInEx/
│  └─ core/
│     ├─ BepInEx.dll
│     └─ 0Harmony.dll
├─ Koikatu_Data/
│  └─ Managed/
│     └─ UnityEngine.dll
└─ KoikatsuSunshine_Data/
   └─ Managed/
      ├─ UnityEngine.dll
      ├─ UnityEngine.CoreModule.dll
      ├─ UnityEngine.AnimationModule.dll
      ├─ UnityEngine.IMGUIModule.dll
      ├─ UnityEngine.InputLegacyModule.dll
      └─ UnityEngine.TextRenderingModule.dll
```

You can also pass another reference root explicitly with `-GameRoot`; it must expose the same directory structure expected by the selected target.

### Build one target

```cmd
scripts\build.cmd
```

The CMD wrapper is interactive. It asks for the target (`KK` or `KKS`) and product (`AutoKiss` or `AutoHSetup`), then asks whether to use `.dependencies/`. If `.dependencies/` is not used, it prompts for another reference root.

PowerShell equivalents:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" -Target KK
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" -Target KKS
```

For non-interactive builds or additional options, invoke `scripts/build.ps1` directly. Example with an explicit reference root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" `
  -Target KKS `
  -GameRoot "C:\path\to\kks-references"
```

Optional PowerShell arguments:

```text
-Product AutoKiss|AutoHSetup
-MSBuild <path-to-MSBuild.exe>
```

The packaging scripts build Release only. For Debug compilation, use direct MSBuild with `/p:Configuration=Debug`; it does not create a release archive.

### Build all four product/game combinations

```cmd
scripts\build-all.cmd
```

or:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build-all.ps1"
```

Explicit roots can be supplied with `-KKGameRoot` and `-KKSGameRoot`.

### Output

```text
dist/AutoKiss_v0.6.0_KK.zip
dist/AutoKiss_v0.6.0_KKS.zip
dist/AutoHSetup_v0.6.0_KK.zip
dist/AutoHSetup_v0.6.0_KKS.zip
dist/SHA256SUMS.txt
```

Each archive contains the target DLL under `BepInEx/plugins/<Product>/`, and the MIT `LICENSE` at the archive root. User instructions are in the repository README files, not in the ZIPs. Intermediate and output files are separated by product, game and configuration.

After building all four packages, run `python scripts/verify_release.py` from the repository root (Python 3, standard library only). The verifier checks archive contents and checksums, not DLL behavior.

Release builds disable PDB/debug metadata and `scripts/build.ps1` scans the produced DLL for the repository path, reference root, and current `USERPROFILE`. Packaging stops if one of those local absolute paths is still embedded in the binary.

### Direct MSBuild usage

`AutoKiss.csproj` uses the `GameRoot`, `GameDataDir`, `GameTarget`, and `ProductTarget` properties.

Example:

```powershell
msbuild .\src\AutoKiss\AutoKiss.csproj `
  /t:Rebuild `
  /p:Configuration=Release `
  /p:GameTarget=KKS `
  /p:ProductTarget=AutoKiss `
  /p:GameRoot="C:\path\to\kks-references" `
  /p:GameDataDir=KoikatsuSunshine_Data
```

The verifier requires the four Release build outputs to remain under `src/AutoKiss/bin/<Product>/<Game>/Release/`; it compares each packaged DLL byte-for-byte to its matching build output. This does not validate DLL behavior. A full matrix build invalidates the previous checksum list before validating reference roots. A single Release build also invalidates the list before checking reference roots or tools (after parameter validation); only a successful full matrix build regenerates it.

Direct MSBuild rejects unsupported GameTarget/ProductTarget values and checks all required explicit reference paths before assembly resolution.

The release script accepts case-insensitive target/product input and normalizes it to `KK` / `KKS` and `AutoKiss` / `AutoHSetup`. Use these canonical spellings for direct MSBuild. The C# game symbols are fixed to the canonical spelling independently of input case.

## Architecture

Two independent product builds from one project. `Plugin` creates either `AutoKissSession` (AutoKiss) or `HSceneSetupSession` (AutoHSetup). Shared runtime infrastructure consists of scene detection, reflection helpers, input gate and settings panel. No inter-plugin API, loader exclusion or shared cfg. Both guard non-VR process and scene scope. Each owns its own lifecycle and resources.

AutoKiss alone compiles the kiss action bridge, proximity sampling, kiss/finish patches and diagnostics, including existing CyuNoVR read-only diagnostics. AutoHSetup alone compiles startup location/position/clothing/catalog/controller/countdown code. Setup transitions are performed through existing native game methods. No independent neck/eye/eyebrow/blink control or provider-specific visual integration or compatibility warning. The optional AibuProviderPatch preserves the isolated notification guard during automatic ownership and blocks only SensibleH’s autonomous StartMoMi entry for the same automatically owned native Aibu hand. It does not stop the provider, change settings, or mute other sounds. On normal native automatic exit, release the AutoKiss gates first, then invoke the native DragAction once on the still-live owned hand if real left input is not held; its scoped release composition reads real input instead of provider-simulated hold. Check native state before restoring a captured context. Do not force a release on another action, a replaced context, or finish takeover.

### One-time v0.5.0 configuration import

Only AutoKiss imports legacy configuration, and only before its first binding if the new config file is absent. Read the matching old file using BepInEx ConfigFile with saving disabled. Bind the retained entries by original section and key with current types and validation, copy their values without changing new default metadata, and save the new file once after binding. Map `03 - H scene flow/ShowPreHSettingsPanel` to both `OpenPanelOnFreeH` and `ShowPanelIcon`; `TogglePanelKey` has no legacy source. Do not import removed entries or any AutoHSetup configuration. Missing/invalid values use current defaults, subject to normal validation; log unreadable old files and use defaults. Discard the reader after initialization. Never write/delete the legacy file.

### Proximity pipeline

#### Gameplay camera resolution

`DesktopCameraResolver` identifies the player-view camera primarily from camera role and hierarchy rather than mouth visibility. This prevents an off-screen mouth from causing a UI, RenderTexture, or auxiliary camera to become the proximity origin.

- cameras below `Canvas`, `UI`, `GUI`, or `EventSystem` hierarchy segments are rejected;
- `Camera.main` and the normal `HScene/CameraBase` hierarchy receive strong positive weight;
- RenderTexture and back/auxiliary cameras are penalized;
- mouth viewport visibility is only a tie-breaker;
- the current valid camera is retained unless a meaningfully stronger gameplay candidate appears.

#### Female target selection

`FemaleResolver` discovers character hierarchies at H-scene startup, during a short warm-up, and when cached targets become invalid. In proximity mode, already-discovered targets are rescored as the camera moves.

For multi-female scenes, targets behind the camera are rejected, visible mouths are preferred, and distance uses the same optical/world policy as the kiss trigger. A small hysteresis prevents rapid target oscillation. If another target becomes meaningfully closer, AutoKiss releases the current plugin-owned kiss before re-arming against the new target.

This chooses the proximity target only; it does not force the game or an external kiss engine to execute a per-character kiss action. With `AlwaysKiss`, the H scene's primary female (`lstFemale[0]` with the primary `hand`) is preferred instead of camera-driven partner switching.

#### Mouth anchor resolution

Proximity uses a stable facial mouth anchor rather than tongue transforms:

- exact `cf_J_MouthCavity` and `cf_J_MouthBase` anchors are preferred;
- known facial candidates must remain within `0.14` head-local units of the resolved head;
- unknown mouth-like transforms are not guessed;
- `o_tang` and `cf_J_Tang_*` are never proximity anchors;
- if no trustworthy mouth transform exists, a deterministic head-relative fallback is used.

The same resolved point feeds viewport tests, look/face angles, optical/world distance, and target scoring.

#### Distance model

Optical distance is the default trigger metric:

```text
opticalDistance = cameraDepth × tan(currentFov / 2) / tan(referenceFov / 2)
```

This allows FOV changes to affect perceived proximity. When `UseWorldDistance` is enabled, entry and continuation use the smaller valid value of world and optical distance.

`AlwaysKiss` bypasses the spatial entry/exit envelope but still refreshes the game-side action context, applies mode filters, respects finish policy, and yields to unsafe or conflicting H actions.

### Game-side kiss execution

#### Dedicated Aibu kiss mode

`UseAibuKissMode = true` uses the game's native Aibu mouth-entry and hold flow. AutoKiss invokes `HandCtrl.OnCollision()` with a narrowly scoped replacement for its left-button-down check so the game initializes its own mouth action, private hand state, and dedicated kiss camera. While AutoKiss owns that Aibu kiss, the primary `HandCtrl`'s drag/compatibility kiss path sees button 0 as held.

The native-start replacement is scoped to the exact AutoKiss-owned invocation. For held input, an early Harmony transpiler preserves the original left-button call and augments its Boolean result only for the owned HandCtrl. Later input transpilers can still replace the original call, and their result is preserved when AutoKiss does not own that context. Stop, finish takeover, context replacement, disposal, or disabling `UseAibuKissMode` releases the hold gate and allows normal game cleanup.

AutoKiss does not repeat the generic click and DragStart calls in Maintain when the current action was started via the native path, the dedicated continuation gate applies and the native action is still active; vanilla OnCollision/DragAction own these operations. Generic maintenance is otherwise unchanged.

With `UseAibuKissMode = false`, Aibu uses the generic `AddKiss` / `DragStart` bridge instead. This choice is independent of `AlwaysKiss`, which controls spatial ownership rather than the Aibu execution path.

#### Finish-action tracking

`HFlag.finish` can remain sticky after a finish request, so it is not treated as the authoritative duration of a finish action. `StandardKissBridge` tracks a finish sequence from finish edges/click values, observed `SetPlay` transitions, animation state, Animator transitions, and Houshi `rePlay` when available.

The selected finish policy can stop the kiss, suppress the finish, keep the kiss while allowing the finish, or choose randomly once per finish sequence.

### AutoHSetup startup automation

`HSceneSetupController` owns one-shot H-scene start/transition policy. It waits until `HSceneProc`, `HFlag`, the created female, current animation, and the full/current-use animation lists are ready. Retryable startup absence is retried briefly; permanent incompatibility falls back according to the configured policy.

A concrete H position is the primary request. The configured H location is a preference and may be replaced by the nearest H point that can run the requested animation.

#### H-point selection

`HSceneLocationBridge` uses target-specific H-point sources:

- **KKS**: live `HSceneProc.closeHpointData` produced by the game's `GetCloseCategory` flow;
- **KK**: vanilla H-point prefab discovery.

`InitialHLocationCategory` resolves a semantic HPointMove category such as Laying/Standing/Wall. `InitialHLocationNumber` is the zero-based ordinal within the physical points that belong to that category, preserving native list order. Direct movement uses `HSceneProc.ChangeCategory(HPointData, category)`.

#### Position transitions and clothing

`HSceneTransitionBridge` caches the full animation catalog (`lstAnimInfo`) and the current-H-point usable list (`lstUseAnimInfo`). Before a concrete initial or delayed Sonyu position is requested, AutoHSetup prepares a compatible H point when necessary. KKS can additionally fall back to the game's native `MovePointByChangeAnim` relocation path.

`HSceneAppearanceBridge` applies clothing only to the primary H-scene female after the actual `ChaControl` and its supported clothing-state table are available. Unsupported requested states are normalized to the nearest supported state at or above the request, or to the highest supported state when no higher state exists; empty slots are skipped.

The delayed Aibu → Sonyu transition reuses the same compatible-point and exact-position policy.

### Settings UI input ownership

BepInEx Configuration Manager and the game's own `Config` scene have priority over AutoKiss. `InputUiGate` detects these UIs without recurring scene-wide scans. The optional Configuration Manager public boolean `DisplayingWindow` getter is bound once to a `Func<bool>` on discovery; normal polling does not use `PropertyInfo.GetValue`. Destroyed instances and binding failures trigger the existing one-second discovery retry. Entering either one releases a plugin-owned kiss and suppresses new acquisition/resume; a short `0.25 s` grace covers the UI transition back to gameplay.

During H, when `ShowPanelIcon` is true, the collapsed AutoKiss icon (right edge, normally y=98 pixels) is transparent until hovered and remains visible while expanded. When false, the icon is neither drawn nor hit-tested. `OpenPanelOnFreeH` applies on entry; AutoKiss gameplay starts closed; AutoHSetup has no gameplay panel, icon, shortcut capture or input block; loaded FreeH with no H/HProc gameplay shell is the authoritative entry surface for both setup session and panel, including re-entry. The panel can be closed from inside and toggled with `TogglePanelKey`. External settings UI and its release grace suppress runtime shortcuts and cancel shortcut capture; otherwise capture temporarily owns keyboard input, and panel toggle takes priority on eligible screens.

### Runtime discovery and caching

Scene-wide Unity searches are recovery/discovery operations rather than normal polling:

- H-scene controller, `ChaControl`, mouth/head, `HandCtrl`, `HFlag`, and `HSceneProc` references are cached and rebound only when invalidated;
- a valid gameplay camera is retained instead of repeatedly enumerating all cameras;
- optional-plugin type lookup caches found and missing types, invalidating misses on assembly load and avoiding registration of a stale miss when an assembly loads during discovery;
- field and property lookup caches metadata (not values) by runtime type, name, member kind and static/instance scope; exceptional discovery results are not cached;
- controller scoring reads the flags member once per candidate and reuses the HFlag type check for both applicable score bonuses; scan cadence is unchanged;
- scene name and loaded-state lookup uses the direct SceneManager API; active scene changes schedule runtime cache invalidation, while additive load/unload schedules detector re-discovery without unconditionally resetting flow state; subscriptions belong to the disposable session;
- compatibility configuration entries are discovered once and reused;
- proximity samples and diagnostic state are allocated only when needed;
- expensive safety reflection is deferred until required by the current state.

### Product boundary and validation

The two panels have distinct window IDs, icon labels and default anchors. Each retains its own input handling; concurrent native action and UI behavior must be verified in game. Compile lists are explicit. See the runtime checklist below.

### Native Aibu proximity rearm
A spatial exit of an acquired automatic native Aibu action requires a valid post-cleanup distance outside StartDistance before another proximity entry, avoiding an automatic restart at the camera position restored by the game. Recovery and cooldown complete first; the sample from the tick that performs recovery is not accepted. Manual, generic and AlwaysKiss entry retain their existing policy. The guard belongs to the original game context and dedicated mode.

## Runtime test checklist

Build and verify all four release archives; run `python -m unittest discover -s tests -q` before building. Source checks are not runtime tests. Record actual game, plugin versions, settings and observations. Do not infer runtime PASS from compilation.

### Product isolation and simultaneous use (KK and KKS)

- Install each new product separately; confirm only its configuration keys, log identity and functions are present. Remove superseded plugin DLLs first.
- Upgrade with a non-default v0.5.0 config and no new AutoKiss config: check retained values across renamed sections, both panel flags, removed entries absent, fresh AutoHSetup defaults, and the original file byte-for-byte unchanged. Restart with changed old values and verify the new file wins; repeat with no old file and with an invalid value.
- Install both; confirm both load, independent cfg, master switches and no loader exclusion. Enable/disable either independently.
- Open both panels on Free H entry. Check the AutoKiss icon above AutoHSetup at the right (normally y=98 and y=146 pixels), and AutoKiss at y=98 in gameplay; check that the game UI no longer overlaps the icons, both icons remain accessible with overlapping windows; click/drag/close, shortcut capture and hidden icon; verify small screen behavior and no unintended game clicks. Test distinct assigned shortcuts; document deliberately duplicated shortcuts.
- Verify no independent visual control occurs; no SensibleH-specific warning. If SensibleH is installed, verify its visual controls are not overridden. Other native action overlaps require actual testing.
- With both products enabled, check startup location/position/clothes, delayed transition, automatic kiss and AlwaysKiss; verify that native transitions do not leave either product stuck. Check Configuration Manager pause and scene exit/re-entry.
- Normal process and non-VR behavior; verify known VR launch exclusions if available. Do not mark unavailable tests PASS.

### Proximity mode

#### Distance and continuation

- With `AlwaysKiss = false`, enter the start envelope and confirm a kiss begins only after the configured entry hold.
- Move beyond `EndDistance` and confirm the kiss ends after the configured exit grace.
- Test with a camera mod that changes FOV and verify optical-distance behavior remains stable.
- Enable `UseWorldDistance` and verify entry/continuation use the intended metric.
- Change H positions while still satisfying the start conditions and confirm AutoKiss continues or immediately resumes without requiring a separate leave-and-re-enter cycle.
- Change position while outside the start envelope and confirm AutoKiss does not force continuation.

#### Camera stability

- Confirm the selected camera belongs to the gameplay/H-scene hierarchy rather than a `Canvas`/UI hierarchy.
- Move the female mouth off-screen while the selected gameplay camera remains valid; confirm AutoKiss does not switch to an unrelated live camera merely because the mouth is no longer visible.
- Return the camera to the mouth and confirm normal re-arming works without restarting the H scene.
- If a camera mod genuinely activates a stronger gameplay `MainCamera`, confirm AutoKiss can switch to it.

#### Mouth anchor and multi-partner targeting

- Confirm a normal character resolves `cf_J_MouthCavity` or `cf_J_MouthBase` when available.
- Test a character/head mod with a displaced tongue and confirm `o_tang` / `cf_J_Tang_*` are not used as proximity anchors.
- If the diagnostic source is `head-relative fallback`, confirm the fallback tracks the animated head without obvious false triggers.
- In a two-female scene, move clearly closer to each mouth in turn and confirm the proximity target follows the closer valid target.
- Keep both mouths at nearly equal apparent distance and confirm target selection does not rapidly oscillate.
- Confirm switching targets releases any current AutoKiss-owned kiss before re-arming.

### AlwaysKiss and finish behavior

- Set `AlwaysKiss = true` with `AutoKissEnabled = true` and confirm enabled modes can start without camera proximity.
- Move the camera far away, behind the character, outside the viewport, and through large FOV changes; confirm the owned kiss remains active.
- Change positions/animations and confirm the kiss remains active or is reacquired as soon as the replaced H action context is safe.
- Disable a per-mode switch and confirm AlwaysKiss does not operate in that mode.
- In a multi-female scene, confirm AlwaysKiss remains associated with the H scene's primary `hand` / `lstFemale[0]` partner rather than camera-driven target switching.
- Set `AutoKissEnabled = false` while `AlwaysKiss = true` and confirm the automatic kiss stops.
- Press the default `K` shortcut during an AlwaysKiss-owned action and confirm it turns AlwaysKiss OFF and releases the current plugin-owned kiss; press it again and confirm AlwaysKiss turns ON.

Exercise all `FinishDuringAutoKiss` policies:

- `AllowFinishAndStopKiss`: finish proceeds, AutoKiss stops, and can reacquire after the finish sequence becomes safe.
- `SuppressFinishAndKeepKiss`: finish is blocked while AutoKiss remains owned.
- `AllowFinishAndKeepKiss`: finish proceeds without unnecessarily releasing AutoKiss ownership.
- `RandomPerFinish`: one policy is selected per finish sequence rather than fluctuating during the same sequence.

Verify representative OLoop, sameW/sameS, inside/outside, and return-to-normal-animation paths.

### AutoHSetup startup automation tests

- Check AutoHSetup panel/icon/toggle/capture/input blocking disappear on leaving FreeH or loading H/HProc (including while FreeH is still active); return to FreeH and check the configured auto-open setting. Verify startup actions and countdown still run. Configuration Manager remains available.

#### Initial location and position

- With `OverrideInitialHLocation`, `OverrideInitialHPosition`, and `AutoTransitionAibuToSonyu` OFF, confirm the game's original starting location/mode/position is unchanged.
- Enable only `OverrideInitialHLocation`; verify separate location-type and `00`-`29` number selectors.
- In a category with multiple H points, confirm `00` selects the first native point in that semantic category, `01` the second, and so on.
- Select an out-of-range number and confirm the plugin leaves the current/game-default location unchanged rather than inventing a point.
- Select a category unavailable on the current map and confirm the plugin falls back cleanly after transient startup retries.
- Confirm special/multi-partner contexts are not rewritten by the normal one-to-one initial-location path.

- On a fresh install with no cached H-position catalog, confirm Configuration Manager and the in-game panel explain that one H scene must be entered before positions can be discovered and cached.
- After entering H once, restart the game and confirm cached position names remain available.
- During H, confirm `[+]` / `[-]` markers reflect current-H-point availability.
- Select available Aibu, Houshi, and Sonyu positions in turn and confirm each exact requested animation becomes the initial position.
- Select a position unavailable at the current H point but available elsewhere and confirm AutoHSetup moves to a compatible H point before requesting the exact animation. On KKS, also verify the native `MovePointByChangeAnim` fallback can be used when explicit preparation cannot complete.
- Enable incompatible location and position preferences together and confirm **position wins** while location is treated as a preference.
- When no compatible point exists, verify `InitialHPositionFallback` is applied only after the requested position cannot be used.

#### Initial clothing

- With `OverrideInitialFemaleClothes = false`, confirm incoming game clothing state is preserved.
- Verify `Dressed`, `Half 1`, `Half 2`, and `Undressed` request states 0/1/2/3 across the nine standard slots.
- With `Custom`, change individual `CustomInitialFemale...State` entries and confirm `GameDefault` slots remain untouched.
- Test clothing that lacks an intermediate state and confirm the requested state is normalized to the next supported state or the highest supported state when necessary.
- Confirm the normal one-to-one clothing override is skipped in special/multi-partner contexts.

#### Aibu → Sonyu transition

- Enable `AutoTransitionAibuToSonyu`, finish initial flow in Aibu, and confirm the countdown uses `AibuToSonyuDelaySeconds` and transitions once.
- Verify all countdown styles and confirm disabling `ShowAibuToSonyuCountdown` hides only the overlay, not the transition.
- Open Configuration Manager or the game's Config scene during the countdown and confirm the timer/overlay pause together and resume after UI priority ends.
- Leave Aibu manually before the delay expires and confirm the one-shot transition is cancelled for that H scene.
- Start in Houshi or Sonyu and confirm no Aibu timer is armed.
- Select a Sonyu target unavailable at the current H point but available elsewhere and confirm compatible-point preparation occurs before the exact transition; verify fallback behavior only when the preferred target cannot be used.
- With Aibu dedicated kiss mode and AlwaysKiss active, confirm AutoKiss releases the Aibu kiss/input state before transition and can reacquire after Sonyu settles.

### Dedicated Aibu kiss mode tests

- Enable Aibu and leave `UseAibuKissMode = true`; start a kiss without physically holding the left mouse button and confirm the game's dedicated Aibu kiss camera/mouth action remains active.
- Confirm the action does not repeatedly cycle between kiss start and immediate cleanup.
- Confirm `EnableInAibu = false` prevents automatic acquisition in Aibu even with `UseAibuKissMode = true`. Test the generic path (`UseAibuKissMode = false`, with `EnableInAibu = true`) separately.
- With `AlwaysKiss = false`, leave the proximity continuation envelope and confirm the dedicated hold gate is released and the game exits normally.
- With `AlwaysKiss = true`, confirm the dedicated Aibu kiss remains active regardless of camera position.
- Toggle `UseAibuKissMode` during an active dedicated Aibu kiss (including through `ToggleAibuKissModeKey`) and confirm the current dedicated kiss is released before switching paths.
- Exercise finish actions and position changes and confirm the continuation gate is released whenever AutoKiss yields or stops.
- Start with and without an existing Aibu item; after AutoKiss ends, confirm restoration is conservative and does not overwrite a finish action.

### Performance and release

Check scene discovery frequency, panel allocations and diagnostics with each product alone and together. For performance comparison, compare the same game, map, mods, resolution and config on the available baseline and candidate; record warm-up separately, capture at least 60 seconds each of idle, stable scene, and panel open/closed, recording profiler CPU time, GC allocations and scan counts when instrumentation is available. Without a profiler, record only observed responsiveness and hitches; do not infer measured performance. For scene re-entry, leave and re-enter the same named scene, change additive map, and verify fresh context binding and one startup per new context. For small-screen behavior, test both panels at native resolution and a smaller supported resolution; verify icon visibility, scrolling, drag, close and pointer isolation. Confirm no new warnings/errors; verify the README links and collect authentic screenshots if available.

### Focused release checks

- Both products: panel titles are product names only; AutoKiss section order follows the configuration reference. Advanced off hides Aibu recovery and Debug entries; Advanced on reveals them regardless of DebugMode (diagnostics still require DebugMode).
- AutoKiss: `Kiss Distance (Camera-to-Mouth)` heading, both distance controls show metres, change the same cfg settings by 0.01 m, respect their bounds, and retain values after panel reopen.
- AutoHSetup: mode display names in position selector, transition/countdown, and Configuration Manager display labels; IDs and cfg keys unchanged. Check Free H re-entry twice and each new context applies startup once.
- Dedicated Aibu regression: with 0.20 m start, 0.40 m end, retreat just beyond end; after camera restoration, ensure ordinary input works without F1 and no unintended restart. Move outside start distance then approach again; new start is permitted. Check larger retreat, zero cooldown, delayed/no restoration, mode/context switch and AlwaysKiss.
- With and without SensibleH 1.2.6, verify dedicated start/hold/exit, ordinary input and independent manual operation. With system SE on, check no repeated notification during automatic action and unrelated sounds remain audible. Check native release warnings if any; do not infer acoustic success from logs.
- Four packages must pass `python scripts/verify_release.py`: exact DLL and LICENSE only, matching DLL build outputs and SHA-256. Test each game available and explicitly record unavailable runtime checks.

## Release checklist

1. Check the version in `Plugin.PluginVersion`, README in all three languages. Assembly versions and ZIP names derive from the version constant.
2. Run `python -m unittest discover -s tests -q`, build all four Release targets, and run `python scripts/verify_release.py`. Record runtime results separately for KK and KKS; unavailable tests are not PASS.
3. Inspect the exact staged files, package member lists, DLL metadata and license. Release builds omit debug symbols; the build script rejects embedded source/reference/profile paths. Never commit `.dependencies`, local settings, logs, generated binaries or personal screenshots.
4. Inspect Git identity before committing or tagging: `git var GIT_AUTHOR_IDENT`, `git var GIT_COMMITTER_IDENT`, `git log --all --format="%h %an <%ae> %cn <%ce>"`. Use a confirmed public alias and an account-provided privacy-preserving email. Check annotated tag metadata if used. A new safe identity does not remove personal data from older commits. Resolve any historical exposure before publishing; do not rewrite shared history without explicit approval.
5. Review the diff and publish only the accepted commit and tag `v0.6.0`. Attach the four ZIPs and `SHA256SUMS.txt` to the release. Do not upload working-tree archives containing `.git`, dependency assemblies or private build/runtime logs. Record changes in Git commit messages and GitHub/Codeberg release notes rather than a separate changelog file.
