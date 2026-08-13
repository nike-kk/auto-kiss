# Release Procedure

## Prerequisites

- Visual Studio or Visual Studio Build Tools with MSBuild
- .NET Framework 3.5 Targeting Pack
- .NET Framework 4.6 Targeting Pack
- KK and KKS build reference assemblies prepared for the build scripts

## 1. Review repository state

Before building a release:

- confirm the version declarations and release filenames are correct;
- confirm README files describe the current behavior;
- confirm no developer-specific absolute paths are present;
- keep Release builds free of PDB/debug path metadata; `AutoKiss.csproj` disables it and `build.ps1` rejects DLLs that still contain the source root, reference root, or `USERPROFILE`;
- confirm KK and KKS source files are both included by `AutoKiss.csproj`;
- confirm `LICENSE` contains the intended license text.

## 2. Build both targets

```cmd
build-all.cmd
```

or:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build-all.ps1"
```

If the reference roots are not in the default local location, pass `-KKGameRoot` and `-KKSGameRoot` to `build-all.ps1`.

## 3. Expected artifacts

```text
dist/AutoKissFlow_v0.5.0_KK.zip
dist/AutoKissFlow_v0.5.0_KKS.zip
dist/SHA256SUMS.txt
```

Each archive contains:

```text
BepInEx/plugins/AutoKissFlow/
├─ KK_AutoKissFlow.dll or KKS_AutoKissFlow.dll
├─ README.md
├─ README.ja.md
├─ README.zh-CN.md
└─ LICENSE
```

## 4. Runtime testing

- Test the KK archive against the KK checklist in `docs/TESTING.md`.
- Test the KKS archive against the KKS checklist.
- Confirm that each target creates the correct configuration filename.
- Confirm that no developer-specific path appears in logs or package contents. The Release build performs an automatic binary path-leak check before packaging.

## 5. Publish

Attach both release archives and `SHA256SUMS.txt` to the release.

When the version changes, update version declarations, filenames, and documentation together.
