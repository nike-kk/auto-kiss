# AutoKiss / AutoHSetup

[日本語](docs/README.ja.md) · [简体中文](docs/README.zh-CN.md)

BepInEx 5 plugins for **Koikatsu (KK) and Koikatsu Sunshine (KKS)**.

| Plugin | Function |
| --- | --- |
| **AutoKiss** | Automatically kisses based on the distance between the camera and the mouth. |
| **AutoHSetup** | Specifies the location and position at the start of an H scene. |

Each can be used independently or both can be used together.

> **Version:** `0.6.0`

## Supported games

| Game | AutoKiss | AutoHSetup |
| --- | --- | --- |
| Koikatsu | `KK_AutoKiss.dll` | `KK_AutoHSetup.dll` |
| Koikatsu Sunshine | `KKS_AutoKiss.dll` | `KKS_AutoHSetup.dll` |

For normal non-VR gameplay only. Studio is not supported.

## Installation

Download the appropriate ZIP from [Releases](https://github.com/nike-kk/auto-kiss/releases) and place the DLL under `BepInEx/plugins/`.

Config files are created in `BepInEx/config/`.

```text
AutoKiss:   com.autokiss.kk.standalone.cfg / com.autokiss.kks.standalone.cfg
AutoHSetup: com.autohsetup.kk.cfg / com.autohsetup.kks.cfg
```

**Upgrading from v0.5.0:** Delete the old v0.5.0 DLL files. On the first launch when the v0.6.0 AutoKiss config does not exist, retained settings are imported from the corresponding old `com.autokiss.kk.cfg` / `com.autokiss.kks.cfg`. New or missing AutoKiss entries use their defaults. All AutoHSetup entries use their defaults. The v0.5.0 cfg file is not modified.

## Default behavior

For details of all settings, see the [configuration reference](docs/CONFIGURATION.md).

### AutoKiss

| Setting | Default |
| --- | --- |
| AutoKiss | `Enabled` |
| AlwaysKiss | `Disabled` |
| Finish during AutoKiss | `Allow finish + stop kiss` |
| Aibu (Tease) | `Enabled` |
| Houshi (Serv) | `Disabled` |
| Sonyu (Insert) | `Enabled` |
| StartDistance | `0.20 m` |
| EndDistance | `0.40 m` |
| AlwaysKiss shortcut | `K` |

### AutoHSetup

| Setting | Default |
| --- | --- |
| Override initial location | `Enabled` |
| Location type | `Laying` |
| Location number | `00` |
| Override initial position | `Disabled` |
| Override initial clothes | `Enabled` |
| Clothes preset | `Half 1` |
| Auto transition | `Enabled` |
| Delay | `10 seconds` |
| Show countdown | `Enabled` |

## Requirements

- Koikatsu or Koikatsu Sunshine
- BepInEx 5 and compatible Harmony
- Configuration Manager (optional, recommended for detailed settings)

## Compatibility with other plugins

AutoKiss supports limited integration with SensibleH 1.2.6 and refers to CyuNoVR only for diagnostics. Neither is required, and the settings of other plugins are not changed.

## Repositories

- GitHub: <https://github.com/nike-kk/auto-kiss>
- Codeberg: <https://codeberg.org/nike-kk/auto-kiss>

## Building

Windows, MSBuild, .NET Framework 3.5 (KK) / 4.6 (KKS) targeting packs, and game and BepInEx reference assemblies are required.

```cmd
scripts\build-all.cmd
```

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-all.ps1
```

For individual builds, use `scripts/build.cmd`. Four ZIPs and `SHA256SUMS.txt` are output to `dist/`. The [development documentation](docs/DEVELOPMENT.md) describes the reference layout, build options, tests, and release procedure.

## License

[MIT License](LICENSE)
