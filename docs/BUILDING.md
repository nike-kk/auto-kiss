# Building AutoKiss Flow

AutoKiss Flow builds separate DLLs for Koikatsu (KK) and Koikatsu Sunshine (KKS). The two targets use different Unity reference sets and different .NET Framework target versions.

## Toolchain

- Windows
- Visual Studio or Visual Studio Build Tools
- MSBuild
- .NET Framework 3.5 Targeting Pack for KK
- .NET Framework 4.6 Targeting Pack for KKS

A newer .NET Framework runtime does not replace the required targeting pack.

## Reference assemblies

The build requires BepInEx, Harmony, and Unity reference assemblies for the selected target.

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

## Build one target

```cmd
build.cmd
```

The CMD wrapper is interactive. It asks for the target (`KK` or `KKS`), then asks whether to use `.dependencies/`. If `.dependencies/` is not used, it prompts for another reference root.

PowerShell equivalents:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KK
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KKS
```

For non-interactive builds or additional options, invoke `build.ps1` directly. Example with an explicit reference root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" `
  -Target KKS `
  -GameRoot "C:\path\to\kks-references"
```

Optional PowerShell arguments:

```text
-Configuration Debug|Release
-MSBuild <path-to-MSBuild.exe>
```

## Build both targets

```cmd
build-all.cmd
```

or:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build-all.ps1"
```

Explicit roots can be supplied with `-KKGameRoot` and `-KKSGameRoot`.

## Output

```text
dist/AutoKissFlow_v0.5.0_KK.zip
dist/AutoKissFlow_v0.5.0_KKS.zip
dist/SHA256SUMS.txt
```

Each archive contains the target DLL, the English, Japanese, and Simplified Chinese README files, and the MIT `LICENSE` file.

Release builds disable PDB/debug metadata and `build.ps1` scans the produced DLL for the repository path, reference root, and current `USERPROFILE`. Packaging stops if one of those local absolute paths is still embedded in the binary.

## Direct MSBuild usage

`AutoKiss.csproj` uses the `GameRoot`, `GameDataDir`, and `GameTarget` properties.

Example:

```powershell
msbuild .\src\AutoKiss\AutoKiss.csproj `
  /t:Rebuild `
  /p:Configuration=Release `
  /p:GameTarget=KKS `
  /p:GameRoot="C:\path\to\kks-references" `
  /p:GameDataDir=KoikatsuSunshine_Data
```
