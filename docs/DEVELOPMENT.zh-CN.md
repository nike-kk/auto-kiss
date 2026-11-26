# 开发与发布

用户说明：[English](../README.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)。全部设置：[配置参考](CONFIGURATION.zh-CN.md)。

## 构建

仅支持桌面版 KK 和 KKS。排除 VR 可执行文件、VR 启动参数、检测到的 VR H 场景及 Studio。两个插件均使用 BepInEx 5、目标专用 Unity 引用和 Harmony。Configuration Manager 为可选项。SensibleH 1.2.6 集成范围受限；可选方法不可用时采用故障开放策略，不保证其他版本。

两个产品均分别构建 Koikatsu（KK）和 Koikatsu Sunshine（KKS）的 DLL。两个目标使用不同的 Unity 引用集合及不同的 .NET Framework 目标版本。

### 工具链

- Windows
- Visual Studio 或 Visual Studio Build Tools
- MSBuild
- KK 的 .NET Framework 3.5 Targeting Pack
- KKS 的 .NET Framework 4.6 Targeting Pack

较新的 .NET Framework 运行时不能替代所需的目标框架包。

### 引用程序集

构建需要所选目标的 BepInEx、Harmony 和 Unity 引用程序集。当前基准要求引用 0Harmony.dll 提供的六参数 Harmony.Patch API；不支持仅有四或五参数的旧 API。

本地开发时，省略 `-GameRoot` 后构建脚本在 `.dependencies/` 下查找以下布局。`.dependencies/` 由 Git 忽略，不属于已发布的仓库。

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

也可以使用 `-GameRoot` 显式传入其他引用根目录；它必须提供所选目标预期的相同目录结构。

### 构建单个目标

```cmd
scripts\build.cmd
```

CMD 包装脚本为交互式。它询问目标（`KK` 或 `KKS`）和产品（`AutoKiss` 或 `AutoHSetup`），然后询问是否使用 `.dependencies/`。不使用 `.dependencies/` 时提示输入其他引用根目录。

等效 PowerShell 命令：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" -Target KK
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" -Target KKS
```

非交互构建或使用额外选项时，直接调用 `scripts/build.ps1`。显式指定引用根目录的示例：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" `
  -Target KKS `
  -GameRoot "C:\path\to\kks-references"
```

可选 PowerShell 参数：

```text
-Product AutoKiss|AutoHSetup
-MSBuild <path-to-MSBuild.exe>
```

打包脚本仅构建 Release。Debug 编译请直接使用带 `/p:Configuration=Debug` 的 MSBuild；不会创建发布归档。

### 构建全部四种产品/游戏组合

```cmd
scripts\build-all.cmd
```

或：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build-all.ps1"
```

可使用 `-KKGameRoot` 和 `-KKSGameRoot` 显式指定根目录。

### 输出

```text
dist/AutoKiss_v0.6.0_KK.zip
dist/AutoKiss_v0.6.0_KKS.zip
dist/AutoHSetup_v0.6.0_KK.zip
dist/AutoHSetup_v0.6.0_KKS.zip
dist/SHA256SUMS.txt
```

每个归档包含 `BepInEx/plugins/<Product>/` 下的目标 DLL 和归档根目录的 MIT `LICENSE`。用户说明位于仓库 README，而非 ZIP 中。中间文件和输出文件按产品、游戏和配置分离。

构建全部四个包后，在仓库根目录运行 `python scripts/verify_release.py`（Python 3，仅使用标准库）。验证器检查归档内容及校验和，不检查 DLL 行为。

Release 构建禁用 PDB/调试元数据，`scripts/build.ps1` 扫描生成的 DLL，查找仓库路径、引用根目录和当前 `USERPROFILE`。如二进制中仍嵌有任一此类本地绝对路径，停止打包。

### 直接使用 MSBuild

`AutoKiss.csproj` 使用 `GameRoot`、`GameDataDir`、`GameTarget` 和 `ProductTarget` 属性。

示例：

```powershell
msbuild .\src\AutoKiss\AutoKiss.csproj `
  /t:Rebuild `
  /p:Configuration=Release `
  /p:GameTarget=KKS `
  /p:ProductTarget=AutoKiss `
  /p:GameRoot="C:\path\to\kks-references" `
  /p:GameDataDir=KoikatsuSunshine_Data
```

验证器要求四个 Release 构建输出保留在 `src/AutoKiss/bin/<Product>/<Game>/Release/`；它将每个打包 DLL 与对应构建输出逐字节比较。这不验证 DLL 行为。完整矩阵构建在验证引用根目录之前使旧校验和列表失效。单个 Release 构建也在检查引用根目录或工具之前（参数验证之后）使列表失效；仅成功的完整矩阵构建重新生成列表。

直接使用 MSBuild 时拒绝不支持的 GameTarget/ProductTarget 值，并在程序集解析前检查所有必需的显式引用路径。

发布脚本接受不区分大小写的目标/产品输入，并归一化为 `KK` / `KKS` 和 `AutoKiss` / `AutoHSetup`。直接使用 MSBuild 时请使用这些规范拼写。C# 游戏符号固定为规范拼写，不受输入大小写影响。

## 架构

从一个项目构建两个独立产品。`Plugin` 创建 `AutoKissSession`（AutoKiss）或 `HSceneSetupSession`（AutoHSetup）。共享运行时基础设施包括场景检测、反射辅助工具、输入门控及设置面板。不存在插件间 API、加载排斥或共享 cfg。两者均限制于非 VR 进程及场景范围，各自管理生命周期和资源。

只有 AutoKiss 编译接吻操作桥接、接近采样、接吻/Finish 补丁及诊断（包括现有 CyuNoVR 只读诊断）。只有 AutoHSetup 编译初始地点、姿势、服装、目录、控制器及倒计时代码。设置转换通过已有游戏原生方法执行。无独立颈部/眼睛/眉毛/眨眼控制，无提供程序专用视觉集成或兼容性警告。可选 AibuProviderPatch 保留自动拥有期间的隔离通知防护，仅阻止 SensibleH 对同一自动拥有的原生 Aibu hand 自主进入 StartMoMi。它不停止提供程序、不更改设置、不静音其他声音。正常原生自动退出时，先释放 AutoKiss 门控；若真实左键输入未按住，则对仍有效且拥有的 hand 调用一次原生 DragAction；其限定释放输入合成读取真实输入而非提供程序模拟按住。恢复捕获上下文之前检查原生状态。不得对其他操作、已替换上下文或 Finish 接管强制释放。

### 一次性导入 v0.5.0 配置

仅 AutoKiss 导入旧配置，且仅在新配置文件不存在时的首次绑定之前。使用禁用保存的 BepInEx ConfigFile 读取对应旧文件。按原节名和键，使用当前类型及验证绑定保留的项目，在不改变新默认元数据的情况下复制值，并在绑定后保存新文件一次。将 `03 - H scene flow/ShowPreHSettingsPanel` 映射至 `OpenPanelOnFreeH` 和 `ShowPanelIcon`；`TogglePanelKey` 没有旧来源。不导入已删除项目或任何 AutoHSetup 配置。缺失/无效值使用当前默认值，并适用常规验证；旧文件无法读取时记录日志并使用默认值。初始化后丢弃读取器。绝不写入或删除旧文件。

### 接近处理管线

#### 游戏摄像机解析

`DesktopCameraResolver` 主要根据摄像机角色和层级而非嘴部可见性识别玩家视角摄像机。这避免嘴部离屏时 UI、RenderTexture 或辅助摄像机成为接近判定原点。

- 拒绝位于 `Canvas`、`UI`、`GUI` 或 `EventSystem` 层级段下的摄像机；
- 对 `Camera.main` 和正常 `HScene/CameraBase` 层级给予较高正权重；
- 降低 RenderTexture 和后置/辅助摄像机的权重；
- 嘴部视口可见性仅用于打破平局；
- 除非出现明显更强的游戏摄像机候选，否则保留当前有效摄像机。

#### 女性目标选择

`FemaleResolver` 在 H 场景启动、短暂预热以及缓存目标失效时发现角色层级。接近模式中，随摄像机移动对已发现目标重新评分。

在多女性场景中拒绝摄像机后方的目标，优先可见嘴部，距离采用与接吻触发器相同的光学/世界距离策略。少量迟滞防止目标快速来回切换。另一目标明显更近时，AutoKiss 在对新目标重新就绪前释放当前插件拥有的接吻。

这仅选择接近目标，不强制游戏或外部接吻引擎执行针对各角色的接吻操作。`AlwaysKiss` 优先 H 场景的主要女性（具有主要 `hand` 的 `lstFemale[0]`），而非由摄像机驱动切换伙伴。

#### 嘴部锚点解析

接近判定使用稳定的面部嘴部锚点，而非舌部 Transform：

- 优先精确的 `cf_J_MouthCavity` 和 `cf_J_MouthBase` 锚点；
- 已知面部候选必须位于解析出的头部 `0.14` 个头部局部单位内；
- 不猜测未知的类似嘴部 Transform；
- `o_tang` 和 `cf_J_Tang_*` 永不作为接近锚点；
- 不存在可信的嘴部 Transform 时，使用确定性的头部相对回退。

同一解析点用于视口测试、视线/面部角度、光学/世界距离和目标评分。

#### 距离模型

默认触发指标为光学距离：

```text
opticalDistance = cameraDepth × tan(currentFov / 2) / tan(referenceFov / 2)
```

这使 FOV 变化能够影响感知上的接近程度。`UseWorldDistance` 启用时，进入和继续使用世界距离和光学距离中较小的有效值。

`AlwaysKiss` 跳过空间进入/退出范围，但仍刷新游戏侧操作上下文、应用模式筛选、遵守 Finish 策略，并让位于不安全或冲突的 H 操作。

### 游戏侧接吻执行

#### Aibu 专用接吻模式

`UseAibuKissMode = true` 使用游戏原生 Aibu 嘴部进入及保持流程。AutoKiss 调用 `HandCtrl.OnCollision()`，仅在很窄的范围替换其左键按下沿检查，使游戏自行初始化嘴部操作、私有 hand 状态及专用摄像机。当 AutoKiss 拥有该 Aibu 接吻时，主要 `HandCtrl` 的拖动/兼容接吻路径视按钮 0 为按住。

原生启动替换严格限定于 AutoKiss 拥有的调用。对于保持输入，早期 Harmony transpiler 保留原左键调用，仅对拥有的 HandCtrl 增强其布尔结果。后续输入 transpiler 仍可替换原调用；AutoKiss 不拥有该上下文时保留其结果。停止、Finish 接管、上下文替换、释放或禁用 `UseAibuKissMode` 时释放保持门控，允许游戏正常清理。

当前操作通过原生路径启动、专用继续门控适用且原生操作仍活动时，AutoKiss 不在 Maintain 中重复通用点击和 DragStart 调用；原生 OnCollision/DragAction 管理这些操作。其他通用维持逻辑不变。

`UseAibuKissMode = false` 时，Aibu 改用通用 `AddKiss` / `DragStart` 桥接。此选择独立于 `AlwaysKiss`，后者控制空间所有权而非 Aibu 执行路径。

#### Finish 操作跟踪

`HFlag.finish` 可能在 Finish 请求后保持，因此不作为 Finish 操作持续时间的权威依据。`StandardKissBridge` 根据 Finish 边沿/点击值、观察到的 `SetPlay` 转换、动画状态、Animator 转换，以及可用时的 Houshi `rePlay` 跟踪 Finish 序列。

所选 Finish 策略可停止接吻、抑制 Finish、保持接吻同时允许 Finish，或每个 Finish 序列随机选择一次。

### AutoHSetup 初始自动化

`HSceneSetupController` 管理 H 场景一次性开始/转换策略。等待 `HSceneProc`、`HFlag`、已创建女性、当前动画及完整/当前可用动画列表准备就绪。启动时可重试的缺失短暂重试；永久不兼容则按配置策略回退。

具体 H 姿势是主要请求。配置的 H 地点是偏好条件，可被能够运行所请求动画的最近 H 点替换。

#### H 点选择

`HSceneLocationBridge` 使用目标专用 H 点来源：

- **KKS**：游戏 `GetCloseCategory` 流程生成的实时 `HSceneProc.closeHpointData`；
- **KK**：原生 H 点 prefab 发现。

`InitialHLocationCategory` 解析 Laying/Standing/Wall 等语义 HPointMove 类别。`InitialHLocationNumber` 是该类别内物理点保持原生列表顺序的从零开始序号。直接移动使用 `HSceneProc.ChangeCategory(HPointData, category)`。

#### 姿势转换与服装

`HSceneTransitionBridge` 缓存完整动画目录（`lstAnimInfo`）和当前 H 点可用列表（`lstUseAnimInfo`）。请求具体初始姿势或延迟 Sonyu 姿势之前，AutoHSetup 在必要时准备兼容 H 点。KKS 还可回退至游戏原生 `MovePointByChangeAnim` 移动路径。

`HSceneAppearanceBridge` 在实际 `ChaControl` 及其支持服装状态表可用后，仅对 H 场景的主要女性应用服装。不支持的请求状态归一化为大于或等于请求值的最近支持状态；若无更高状态，则使用最高支持状态。跳过空槽位。

延迟 Aibu → Sonyu 转换复用相同的兼容点及精确姿势策略。

### 设置 UI 输入所有权

BepInEx Configuration Manager 和游戏自身的 `Config` 场景优先于 AutoKiss。`InputUiGate` 无需反复全场景扫描即可检测这些 UI。可选 Configuration Manager 的公开布尔 `DisplayingWindow` getter 在发现时一次性绑定至 `Func<bool>`；常规轮询不使用 `PropertyInfo.GetValue`。已销毁实例及绑定失败触发现有的一秒发现重试。进入任一 UI 释放插件拥有的接吻并抑制新取得/恢复；短暂的 `0.25 s` 宽限覆盖返回游戏的 UI 转换。

H 场景中，`ShowPanelIcon` 为 true 时，收起的 AutoKiss 图标（右边缘，通常 y=98 像素）在悬停前透明，展开时保持可见。为 false 时既不绘制也不进行命中测试。`OpenPanelOnFreeH` 在进入时应用；AutoKiss 游戏开始时面板关闭；AutoHSetup 无游戏内面板、图标、快捷键捕获或输入阻断。FreeH 已加载且无 H/HProc 游戏外壳是设置会话和面板共同的权威入口，包括重新进入。面板可从内部关闭并通过 `TogglePanelKey` 切换。外部设置 UI 及退出宽限抑制运行时快捷键并取消捕获；其他时候捕获临时拥有键盘输入，符合条件的屏幕上面板切换优先。

### 运行时发现与缓存

Unity 全场景搜索用于恢复/发现，而非常规轮询：

- 缓存 H 场景控制器、`ChaControl`、嘴部/头部、`HandCtrl`、`HFlag` 和 `HSceneProc` 引用，仅在失效时重新绑定；
- 保留有效的游戏摄像机，而非反复枚举所有摄像机；
- 可选插件类型查找缓存找到及缺失的类型，程序集加载时使缺失记录失效，并在发现期间加载程序集时避免登记陈旧缺失结果；
- 字段和属性查找按运行时类型、名称、成员种类、静态/实例范围缓存元数据（非值）；异常发现结果不缓存；
- 控制器评分对每个候选读取 flags 成员一次，并为两个适用加分复用 HFlag 类型检查；扫描频率不变；
- 场景名称及加载状态查询直接使用 SceneManager API；活动场景变化安排运行时缓存失效，附加加载/卸载安排检测器重新发现而非无条件重置流程状态；订阅属于可释放的会话；
- 兼容性配置项发现一次后复用；
- 仅在需要时分配接近样本和诊断状态；
- 昂贵的安全反射推迟至当前状态需要时执行。

### 产品边界与验证

两个面板具有不同的窗口 ID、图标标签和默认锚点。各自保留输入处理；并发原生操作和 UI 行为必须在游戏中验证。编译列表为显式列表。参见下方运行时检查清单。

### 原生 Aibu 接近重新就绪
已取得的自动原生 Aibu 操作因空间条件退出后，再次接近进入前必须获得清理后位于 StartDistance 之外的有效距离，避免从游戏恢复的摄像机位置自动重启。先完成恢复和冷却；不接受执行恢复的 tick 的样本。手动、通用和 AlwaysKiss 进入保留现有策略。防护属于原游戏上下文和专用模式。

## 运行时测试清单

构建并验证全部四个发布归档；构建前运行 `python -m unittest discover -s tests -q`。源码检查不是运行时测试。记录实际游戏、插件版本、设置及观察结果。不得由编译成功推断运行时 PASS。

### 产品隔离及同时使用（KK 和 KKS）

- 分别安装各新产品，确认仅存在其配置键、日志标识及功能。先删除已被取代的插件 DLL。
- 使用非默认 v0.5.0 配置且没有新 AutoKiss 配置进行升级：检查跨重命名节的保留值、两个面板标志、已删除项不存在、全新 AutoHSetup 默认值，以及原文件逐字节不变。更改旧值后重启，确认新文件优先；再测试无旧文件和存在无效值的情况。
- 同时安装两者，确认均加载、cfg 独立、总开关独立且无加载排斥。独立启用/禁用任一产品。
- 进入 Free H 时打开两个面板。检查右侧 AutoKiss 图标在 AutoHSetup 上方（通常 y=98 和 y=146 像素），游戏中 AutoKiss 位于 y=98；检查游戏 UI 不再与图标重叠，窗口重叠时两图标仍可访问；检查点击/拖动/关闭、快捷键捕获和隐藏图标；验证小屏幕行为且没有意外游戏点击。测试不同的快捷键分配；记录故意重复的快捷键。
- 验证没有独立视觉控制，也没有 SensibleH 专用警告。安装 SensibleH 时确认其视觉控制未被覆盖。其他原生操作重叠需要实际测试。
- 两产品均启用时，检查初始地点/姿势/服装、延迟转换、自动接吻和 AlwaysKiss；确认原生转换不会使任一产品卡住。检查 Configuration Manager 暂停及场景退出/重新进入。
- 检查普通进程及非 VR 行为；如可用，验证已知 VR 启动排除。不得将无法执行的测试标记为 PASS。

### 接近模式

#### 距离与继续

- 在 `AlwaysKiss = false` 时进入开始范围，确认仅在配置的进入保持时间之后开始接吻。
- 移动超过 `EndDistance`，确认在配置的退出宽限后结束接吻。
- 使用改变 FOV 的摄像机 MOD 测试，验证光学距离行为保持稳定。
- 启用 `UseWorldDistance`，验证进入/继续使用预期指标。
- 在仍满足开始条件时变更 H 姿势，确认 AutoKiss 无需单独退出再进入即可继续或立即恢复。
- 在开始范围之外变更姿势，确认 AutoKiss 不强制继续。

#### 摄像机稳定性

- 确认所选摄像机属于游戏/H 场景层级而非 `Canvas`/UI 层级。
- 在所选游戏摄像机仍有效时将女性嘴部移出屏幕，确认 AutoKiss 不会仅因嘴部不可见而切换至无关的活动摄像机。
- 将摄像机移回嘴部，确认无需重启 H 场景即可正常重新就绪。
- 如摄像机 MOD 确实激活更强的游戏 `MainCamera`，确认 AutoKiss 可以切换至该摄像机。

#### 嘴部锚点与多伙伴目标选择

- 确认普通角色在可用时解析出 `cf_J_MouthCavity` 或 `cf_J_MouthBase`。
- 测试舌部偏移的角色/头部 MOD，确认 `o_tang` / `cf_J_Tang_*` 不作为接近锚点。
- 若诊断来源为 `head-relative fallback`，确认回退跟随动画头部且没有明显误触发。
- 在双女性场景中依次明显靠近各嘴部，确认接近目标跟随更近的有效目标。
- 使两个嘴部的表观距离几乎相等，确认目标选择不会快速来回振荡。
- 确认切换目标时在重新就绪前释放任何当前 AutoKiss 拥有的接吻。

### AlwaysKiss 与 Finish 行为

- 设置 `AutoKissEnabled = true` 和 `AlwaysKiss = true`，确认已启用模式可在无摄像机接近时启动。
- 将摄像机移至远处、角色后方、视口之外，并大幅改变 FOV；确认拥有的接吻保持活动。
- 变更姿势/动画，确认接吻保持活动，或在替换后的 H 操作上下文安全时立即重新取得。
- 禁用某个模式开关，确认 AlwaysKiss 不在该模式中运行。
- 在多女性场景中，确认 AlwaysKiss 仍关联 H 场景的主要 `hand` / `lstFemale[0]` 伙伴，而非摄像机驱动目标切换。
- 在 `AlwaysKiss = true` 时设置 `AutoKissEnabled = false`，确认自动接吻停止。
- AlwaysKiss 拥有操作期间按默认 `K` 快捷键，确认 AlwaysKiss 关闭并释放当前插件拥有的接吻；再次按键确认 AlwaysKiss 开启。

测试所有 `FinishDuringAutoKiss` 策略：

- `AllowFinishAndStopKiss`：Finish 继续，AutoKiss 停止，并可在 Finish 序列安全后重新取得。
- `SuppressFinishAndKeepKiss`：保持 AutoKiss 所有权并阻止 Finish。
- `AllowFinishAndKeepKiss`：Finish 继续，不必不必要地释放 AutoKiss 所有权。
- `RandomPerFinish`：每个 Finish 序列选择一次策略，而非在同一序列期间波动。

验证代表性的 OLoop、sameW/sameS、inside/outside 及返回正常动画的路径。

### AutoHSetup 初始自动化测试

- 检查退出 FreeH 或加载 H/HProc 时（包括 FreeH 仍活动时）AutoHSetup 面板/图标/切换/捕获/输入阻断消失；返回 FreeH 并检查配置的自动打开设置。验证初始操作及倒计时仍运行。Configuration Manager 保持可用。

#### 初始地点和姿势

- 将 `OverrideInitialHLocation`、`OverrideInitialHPosition` 和 `AutoTransitionAibuToSonyu` 设为 OFF，确认游戏原始初始地点/模式/姿势不变。
- 仅启用 `OverrideInitialHLocation`；验证独立的地点类型和 `00`-`29` 编号选择器。
- 在具有多个 H 点的类别中，确认 `00` 选择该语义类别的第一个原生点，`01` 选择第二个，依此类推。
- 选择超范围编号，确认插件保持当前/游戏默认地点不变，而非凭空创建点。
- 选择当前地图不可用的类别，确认启动时的短暂重试后正常回退。
- 确认特殊/多伙伴上下文不会被普通一对一初始地点路径重写。

- 在无缓存 H 姿势目录的全新安装中，确认 Configuration Manager 和游戏内面板说明必须先进入一次 H 场景才能发现和缓存姿势。
- 进入 H 一次后重启游戏，确认缓存的姿势名称仍可用。
- 在 H 中确认 `[+]` / `[-]` 标记反映当前 H 点的可用性。
- 依次选择可用的 Aibu、Houshi 和 Sonyu 姿势，确认各确切请求的动画成为初始姿势。
- 选择当前 H 点不可用但其他地点可用的姿势，确认 AutoHSetup 在请求确切动画前移动至兼容 H 点。在 KKS 上还要验证显式准备无法完成时可使用原生 `MovePointByChangeAnim` 回退。
- 同时启用不兼容的地点和姿势偏好，确认**姿势优先**，而地点作为偏好条件。
- 不存在兼容点时，验证仅在无法使用所请求姿势之后才应用 `InitialHPositionFallback`。

#### 初始服装

- 在 `OverrideInitialFemaleClothes = false` 时确认保留游戏传入的服装状态。
- 验证 `Dressed`、`Half 1`、`Half 2` 和 `Undressed` 对九个标准槽位请求状态 0/1/2/3。
- 使用 `Custom` 更改各 `CustomInitialFemale...State` 项，确认 `GameDefault` 槽位保持不变。
- 测试缺少中间状态的服装，确认请求状态归一化为下一个支持状态，必要时使用最高支持状态。
- 确认特殊/多伙伴上下文跳过普通一对一服装覆盖。

#### Aibu → Sonyu 转换

- 启用 `AutoTransitionAibuToSonyu`，使初始流程在 Aibu 结束，确认倒计时使用 `AibuToSonyuDelaySeconds` 且转换一次。
- 验证所有倒计时样式，确认禁用 `ShowAibuToSonyuCountdown` 仅隐藏叠加层，而不禁用转换。
- 倒计时期间打开 Configuration Manager 或游戏 Config 场景，确认计时器/叠加层一起暂停并在 UI 优先结束后恢复。
- 延迟结束前手动离开 Aibu，确认取消该 H 场景的一次性转换。
- 从 Houshi 或 Sonyu 开始，确认没有 Aibu 计时器就绪。
- 选择当前 H 点不可用但其他地点可用的 Sonyu 目标，确认在精确转换前准备兼容点；验证仅在无法使用首选目标时回退。
- Aibu 专用接吻模式和 AlwaysKiss 活动时，确认 AutoKiss 在转换前释放 Aibu 接吻/输入状态，并可在 Sonyu 稳定后重新取得。

### Aibu 专用接吻模式测试

- 启用 Aibu 并保持 `UseAibuKissMode = true`；在不实际按住鼠标左键的情况下开始接吻，确认游戏专用 Aibu 摄像机/嘴部操作保持活动。
- 确认操作不会在接吻开始与立即清理之间反复循环。
- 确认即使 `UseAibuKissMode = true`，`EnableInAibu = false` 也阻止 Aibu 的自动取得。单独测试通用路径（`UseAibuKissMode = false` 且 `EnableInAibu = true`）。
- 在 `AlwaysKiss = false` 时离开接近继续范围，确认释放专用保持门控且游戏正常退出。
- 在 `AlwaysKiss = true` 时确认 Aibu 专用接吻不受摄像机位置影响而保持活动。
- Aibu 专用接吻活动时切换 `UseAibuKissMode`（包括通过 `ToggleAibuKissModeKey`），确认切换路径前释放当前专用接吻。
- 测试 Finish 操作和姿势变更，确认每当 AutoKiss 让位或停止时释放继续门控。
- 分别在存在及不存在已有 Aibu 物品时开始；AutoKiss 结束后确认恢复谨慎且不覆盖 Finish 操作。

### 性能与发布

分别及同时使用各产品时检查场景发现频率、面板分配及诊断。性能比较在可用基准与候选版上使用相同游戏、地图、MOD、分辨率及配置；单独记录预热；空闲、稳定场景、面板打开/关闭各采集至少 60 秒，有测量工具时记录分析器 CPU 时间、GC 分配及扫描次数。没有分析器时只记录观察到的响应性和卡顿，不推断测量性能。对于场景重入，离开并重新进入同名场景，更改附加地图，验证新上下文绑定及每个新上下文仅一次启动。小屏幕行为测试两个面板在原生分辨率及较小的受支持分辨率下的表现；验证图标可见性、滚动、拖动、关闭及指针隔离。确认无新警告/错误；验证 README 链接，并在可用时收集真实截图。

### 重点发布检查

- 两产品：面板标题仅为产品名；AutoKiss 节顺序遵循配置参考。Advanced 关闭时隐藏 Aibu 恢复和 Debug 项，开启时不受 DebugMode 影响而显示（诊断仍需 DebugMode）。
- AutoKiss：`Kiss Distance (Camera-to-Mouth)` 标题；两个距离控件显示米、以 0.01 m 更改同一 cfg 设置、遵守边界并在重新打开面板后保留值。
- AutoHSetup：检查姿势选择器、转换/倒计时及 Configuration Manager 的模式显示名；ID 和 cfg 键不变。检查两次 Free H 重入，且每个新上下文应用一次初始操作。
- 专用 Aibu 回归：开始 0.20 m、结束 0.40 m 时退至刚超过结束距离；摄像机恢复后确保无需 F1 即可正常输入且无意外重启。移出开始距离后再靠近；允许新开始。检查更大退离、零冷却、延迟/无恢复、模式/上下文切换及 AlwaysKiss。
- 在安装及未安装 SensibleH 1.2.6 时验证专用启动/保持/退出、正常输入及独立手动操作。系统 SE 开启时，检查自动操作期间没有重复通知且无关声音仍可听见。如有原生释放警告则检查；不得由日志推断声音测试成功。
- 四个包必须通过 `python scripts/verify_release.py`：仅包含确切的 DLL 和 LICENSE，并与 DLL 构建输出及 SHA-256 匹配。测试各可用游戏，明确记录无法执行的运行时检查。

## 发布检查清单

1. 检查 `Plugin.PluginVersion` 和全部三种语言 README 的版本。程序集版本及 ZIP 名称派生自版本常量。
2. 运行 `python -m unittest discover -s tests -q`，构建全部四个 Release 目标并运行 `python scripts/verify_release.py`。分别记录 KK 和 KKS 运行时结果；无法执行的测试不是 PASS。
3. 检查确切的暂存文件、包成员列表、DLL 元数据和许可证。Release 构建省略调试符号；构建脚本拒绝嵌入的源码/引用/用户配置文件路径。绝不提交 `.dependencies`、本地设置、日志、生成的二进制文件或个人截图。
4. 提交或打标签前检查 Git 身份：`git var GIT_AUTHOR_IDENT`、`git var GIT_COMMITTER_IDENT`、`git log --all --format="%h %an <%ae> %cn <%ce>"`。使用已确认的公开别名及账户提供的隐私保护邮箱。若使用附注标签，检查其元数据。新的安全身份不会删除旧提交中的个人数据。发布前解决历史暴露；未经明确批准不得重写共享历史。
5. 审查差异，仅发布已接受的提交和标签 `v0.6.0`。将四个 ZIP 和 `SHA256SUMS.txt` 附加到发布。不得上传包含 `.git`、依赖程序集或私有构建/运行时日志的工作树归档。 将变更记录写入 Git 提交消息及 GitHub/Codeberg 发布说明，而非单独的变更日志文件。
