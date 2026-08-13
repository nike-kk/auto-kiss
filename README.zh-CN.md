# AutoKiss Flow

AutoKiss Flow 是面向 **Koikatsu（KK）** 和 **Koikatsu Sunshine（KKS）** 的 BepInEx 5 插件。在普通的非 VR H 场景中，它既可以根据摄像机与嘴部的接近程度启动游戏的接吻动作，也可以通过可选的 `AlwaysKiss` 模式在不考虑摄像机位置的情况下持续保持自动接吻所有权。

插件以自动接吻为核心，同时负责距离检测、模式过滤、Finish 动作策略以及 H 场景流程自动化。游戏侧的接吻动作可以使用 AutoKiss 内置引擎，也可以把 SensibleH 作为可选的后备或显式提供者。

> **版本：** `0.5.0`

English: [README.md](README.md)  
日本語: [README.ja.md](README.ja.md)

## 支持的游戏

| 游戏 | 插件 DLL | 发布压缩包 |
| --- | --- | --- |
| Koikatsu | `KK_AutoKissFlow.dll` | `AutoKissFlow_v0.5.0_KK.zip` |
| Koikatsu Sunshine | `KKS_AutoKissFlow.dll` | `AutoKissFlow_v0.5.0_KKS.zip` |

KK 与 KKS 使用不同的构建产物。请只安装与你的游戏对应的 DLL。

## 功能

- 启动普通非 VR H 场景中的接吻，并根据摄像机与女性嘴部的接近程度决定触发时机。
- 启用可选的 `AlwaysKiss` 模式，以忽略摄像机位置、画面范围、角度和距离的进入／退出条件，同时由 `UseAibuKissMode` 独立控制 Aibu 专用接吻模式。
- 选择多女性接近模式中明显更靠近摄像机的女性，并在 `AlwaysKiss` 中保持 H 场景的主要女性角色。
- 使用考虑 FOV 的 Optical distance 作为默认距离，以更好地兼容摄像机 MOD。
- 加入可选的 World distance 参与距离判断。
- 分别启用或禁用 Aibu、Houshi 和 Sonyu。
- 使用游戏自带的 Aibu 专用接吻镜头和持续输入（`UseAibuKissMode = true`），或在关闭时改用通用 AutoKiss 路径。
- 使用与游戏 HPointMove 流程对应的两个下拉框指定初始 H 点：Laying/Standing 等地点类型，以及 `00`～`29` 的两位地点编号。编号按所选地点类型中的原生 H 点顺序从 0 开始解释。
- 在 Free H 的角色卡／地图选择画面上显示可选的紧凑 AutoKiss Flow 面板，并在非 VR H 场景中通过右上角仅悬停时可见的图标继续提供该面板；三个普通运行时快捷键也可直接在面板中修改。
- 从已安装游戏目录中选择 Aibu、Houshi 或 Sonyu 初始体位；如果当前 H 点无法执行该体位，则先移动到最近的兼容 H 点。KKS 还保留游戏原生 `MovePointByChangeAnim` 路径作为额外后备。
- 以 `Game Default`、`Dressed`、`Half 1`、`Half 2`、`Undressed` 或逐部位 `Custom` 的方式指定主要女性角色的初始衣物状态，同时不修改角色卡本身。
- 让最终初始模式为 Aibu 的符合条件 H 场景在设定延迟后自动切换到 Sonyu，并默认在画面上显示倒计时。
- 检测用于延迟切换的 Sonyu 体位，同时支持 `Missionary / 正常位`、`First Available` 和后备策略。
- 提供四种 AutoKiss 期间 Finish 动作策略。
- 在体位变化后仍满足开始条件时继续或立即恢复 AutoKiss。
- 根据设置恢复被插件接吻中断的 Aibu 项目。
- 支持 SensibleH 作为可选的接吻引擎和视线控制提供者。
- 在 AutoKiss 拥有视线控制权时控制颈部目标、眼睛目标、眨眼和眼睛张开程度。
- 提供可选的调试日志和屏幕诊断覆盖层。

AutoKiss Flow 不实现舌头动画、强制 French Kiss、嘴部 BlendShape 动画或唾液效果。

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
BepInEx/plugins/AutoKissFlow/KK_AutoKissFlow.dll
```

```text
BepInEx/plugins/AutoKissFlow/KKS_AutoKissFlow.dll
```

> **从旧版 AutoKiss 升级时：** 请先删除 `KK_AutoKiss.dll` / `KKS_AutoKiss.dll`，避免 BepInEx 同时加载使用相同 GUID 的旧 DLL 与新 DLL。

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
- 覆盖 H 场景初始地点：禁用
- 初始地点类型：`Standing`
- 初始地点编号：`00`
- Free H 开始前设置面板：启用
- 覆盖 H 场景初始体位：禁用
- 初始体位：`Game Default`
- 覆盖初始女性服装状态：禁用
- 初始女性服装预设：`Dressed`
- 初始 Aibu 自动切换到 Sonyu：禁用
- Aibu→Sonyu 延迟：`10 秒`
- Aibu→Sonyu 倒计时显示：启用
- 倒计时样式：`ProgressBarAndSeconds`
- Sonyu 目标体位：`正常位 / Missionary (Auto)`
- Houshi：禁用
- Sonyu：启用
- 开始距离：`0.20 m`
- 结束距离：`0.40 m`
- World distance：禁用
- KissEngineProvider：`Auto`
- GazeProvider：`Auto`
- Debug mode：禁用
- 诊断覆盖层：启用 Debug mode 时默认启用
- 诊断日志样本：启用 Debug mode 时默认启用
- AlwaysKiss 快捷键：`K`
- 其他快捷键：`Not Set`

> **Aibu 注意事项：** Aibu 默认关闭。如果同时启用 Aibu、`UseAibuKissMode` 和 `AlwaysKiss`，Aibu 专用接吻镜头可能会持续占用普通 H 场景操作。此时可按 `K`（AlwaysKiss 默认快捷键），或按 `F1` 打开设置并关闭 `AlwaysKiss`。

`KissEngineProvider = Auto` 会先尝试 AutoKiss 内置引擎。只有在内置的游戏侧接吻路径无法启动接吻时，才会把 SensibleH 作为后备候选。

## 配置

配置项按插件功能顺序分组：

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

仅用于调试的配置项只有在启用 `DebugMode` 时才会显示。调试专用快捷键也统一放在 **11 - Debug**，而不是 **10 - Shortcuts**。完整说明请参阅 [docs/CONFIGURATION.md](docs/CONFIGURATION.md)。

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
dist/AutoKissFlow_v0.5.0_KK.zip
dist/AutoKissFlow_v0.5.0_KKS.zip
dist/SHA256SUMS.txt
```

参考程序集的目录结构和命令参数请参阅 [docs/BUILDING.md](docs/BUILDING.md)。

## 可选插件兼容性

AutoKiss 会在运行时检测可选集成；它们不是编译时依赖。

- **SensibleH** 可以作为可选的接吻引擎后备，也可以负责视线控制。
- SensibleH 设置为 `Disable`，或在非 VR 场景中设置为 `VrOnly` 时，会被视为未运行。
- **CyuNoVR** 仅用于诊断和外部插件冲突信息。
- AutoKiss Flow 不会自动修改其他插件的配置。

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
