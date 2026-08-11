# AutoKiss

AutoKiss 是面向 **Koikatsu（KK）** 和 **Koikatsu Sunshine（KKS）** 的 BepInEx 5 插件。在普通的非 VR H 场景中，它既可以根据摄像机与嘴部的接近程度启动接吻，也可以通过可选的 `AlwaysKiss` 模式在不考虑摄像机位置的情况下持续保持自动接吻所有权。是否在 Aibu 中使用游戏自带的专用接吻模式（包括专用接吻镜头），由 `UseAibuKissMode` 单独控制。

插件负责距离检测、模式过滤、Finish 动作策略以及 AutoKiss 的运行状态机。游戏侧的接吻动作可以使用 AutoKiss 内置引擎，也可以把 SensibleH 作为可选的后备或显式提供者。

> **版本：** `0.3.0`

English: [README.md](README.md)  
日本語: [README.ja.md](README.ja.md)

## 支持的游戏

| 游戏 | 插件 DLL | 发布压缩包 |
| --- | --- | --- |
| Koikatsu | `KK_AutoKiss.dll` | `AutoKiss_v0.3.0_KK.zip` |
| Koikatsu Sunshine | `KKS_AutoKiss.dll` | `AutoKiss_v0.3.0_KKS.zip` |

KK 与 KKS 使用不同的构建产物。请只安装与你的游戏对应的 DLL。

## 功能

- 在普通的非 VR H 场景中，根据摄像机与嘴部的接近程度自动开始接吻。
- 可选的 `AlwaysKiss` 模式会忽略摄像机位置、是否在画面内、角度和距离的进入／退出条件；是否在 Aibu 中使用游戏自带的专用接吻模式（包括专用接吻镜头），由 `UseAibuKissMode` 单独控制。
- 在多女性场景中，普通接近模式会跟随明显更靠近摄像机的女性；`AlwaysKiss` 则使用 H 场景当前的主要女性角色。
- 默认使用考虑 FOV 的 Optical distance，以更好地兼容摄像机 MOD。
- 可选地在距离判断中加入 World distance。
- Aibu、Houshi、Sonyu 可以分别启用或禁用。
- `UseAibuKissMode = true` 使用游戏自带的 Aibu 专用接吻镜头和持续输入；关闭后改用通用 AutoKiss 触发路径。该设置位于 `01 - General`，紧邻 `AlwaysKiss` 下方。
- AutoKiss 期间的 Finish 动作可从四种策略中选择。
- 体位变化后，如果新体位仍满足开始条件，可以继续或立即恢复 AutoKiss。
- 可以在插件发起的接吻结束后恢复被中断的 Aibu 项目。
- SensibleH 可以作为可选的接吻引擎和视线控制提供者。
- 当 AutoKiss 拥有视线控制权时，可以控制颈部目标、眼睛目标、眨眼和眼睛张开程度。
- 提供可选的调试日志和屏幕诊断覆盖层。

AutoKiss 不实现舌头动画、强制 French Kiss、嘴部 BlendShape 动画或唾液效果。

## 依赖

### 运行环境

- Koikatsu 或 Koikatsu Sunshine
- BepInEx 5

### 从源码构建

- Windows
- Visual Studio 或 Visual Studio Build Tools（含 MSBuild）
- KK：.NET Framework 3.5 Targeting Pack
- KKS：.NET Framework 4.6 Targeting Pack
- 目标游戏和 BepInEx 的编译时参考程序集

编译前请按照 [docs/BUILDING.md](docs/BUILDING.md) 准备参考程序集。仅用于本地开发的参考文件可以放在 `.dependencies/` 中；该目录会被 Git 忽略。

## 安装

1. 下载与你的游戏对应的发布压缩包。
2. 解压到游戏根目录。
3. 确认 DLL 位于以下路径之一：

```text
BepInEx/plugins/AutoKiss/KK_AutoKiss.dll
```

```text
BepInEx/plugins/AutoKiss/KKS_AutoKiss.dll
```

首次启动后会生成配置文件：

```text
KK:  BepInEx/config/com.autokiss.kk.cfg
KKS: BepInEx/config/com.autokiss.kks.cfg
```

## 默认行为

- 插件：启用
- 距离触发 AutoKiss：启用
- AlwaysKiss：禁用
- Aibu：禁用
- Aibu 专用接吻模式：启用
- Houshi：禁用
- Sonyu：启用
- 开始距离：`0.20 m`
- 结束距离：`0.40 m`
- World distance：禁用
- KissEngineProvider：`Auto`
- GazeProvider：`Auto`
- Debug mode：禁用
- 诊断覆盖层：禁用
- AlwaysKiss 快捷键：`K`
- 其他快捷键：`Not Set`

> **Aibu 注意事项：** Aibu 默认关闭。如果同时启用 Aibu、`UseAibuKissMode` 和 `AlwaysKiss`，Aibu 专用接吻镜头可能会持续占用普通 H 场景操作。此时可按 `K`（AlwaysKiss 默认快捷键），或按 `F1` 打开设置并关闭 `AlwaysKiss`。

`KissEngineProvider = Auto` 会先尝试 AutoKiss 内置引擎。只有在内置的游戏侧接吻路径无法启动接吻时，才会把 SensibleH 作为后备候选。

## 配置

配置项按插件功能顺序分组：

1. General
2. Modes
3. Distance
4. Detection
5. Finish actions
6. Aibu
7. Gaze and eyes
8. Compatibility
9. Shortcuts
10. Debug

仅用于调试的配置项只有在启用 `DebugMode` 时才会显示。完整说明请参阅 [docs/CONFIGURATION.md](docs/CONFIGURATION.md)。

## 代码仓库

- GitHub: https://github.com/nike-kk/auto-kiss
- Codeberg 镜像: https://codeberg.org/nike-kk/auto-kiss

## 构建

```cmd
build.cmd
```

`build.cmd` 会依次询问：构建 KK 还是 KKS、是否使用本地 `.dependencies/` 参考目录；如果不使用，则要求输入参考根目录。

也可以直接使用 PowerShell：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KK
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KKS
```

同时构建两个发布压缩包：

```cmd
build-all.cmd
```

或：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build-all.ps1"
```

输出：

```text
dist/AutoKiss_v0.3.0_KK.zip
dist/AutoKiss_v0.3.0_KKS.zip
dist/SHA256SUMS.txt
```

参考程序集的目录结构和命令参数请参阅 [docs/BUILDING.md](docs/BUILDING.md)。

## 可选插件兼容性

AutoKiss 会在运行时检测可选集成；它们不是编译时依赖。

- **SensibleH** 可以作为可选的接吻引擎后备，也可以负责视线控制。
- SensibleH 设置为 `Disable`，或在非 VR 场景中设置为 `VrOnly` 时，会被视为未运行。
- **CyuNoVR** 仅用于诊断和外部插件冲突信息。
- AutoKiss 不会自动修改其他插件的配置。

详细信息请参阅 [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md)。

## 文档

- [Architecture](docs/ARCHITECTURE.md)
- [Building](docs/BUILDING.md)
- [Configuration](docs/CONFIGURATION.md)
- [Compatibility](docs/COMPATIBILITY.md)
- [Testing](docs/TESTING.md)
- [Release procedure](RELEASING.md)

## 许可证

AutoKiss 源代码采用 [MIT License](LICENSE)。
