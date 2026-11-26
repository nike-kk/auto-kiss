# 配置参考

安装及日常使用请参阅 [README](README.zh-CN.md)。本参考文档为可选阅读；所有项目均在 Configuration Manager 中提供说明。

独立的配置文件：

- AutoKiss: `com.autokiss.kk.standalone.cfg` / `com.autokiss.kks.standalone.cfg`
- AutoHSetup: `com.autohsetup.kk.cfg` / `com.autohsetup.kks.cfg`

两个产品可同时加载，但不共享配置。本参考文档中的默认值适用于新增或缺失的项目；已有配置文件中的保存值优先。全新安装时 AutoHSetup 使用默认值，不导入 v0.5.0 的设置。新 AutoKiss 配置不存在时，从对应的 v0.5.0 文件（`com.autokiss.kk.cfg` 或 `com.autokiss.kks.cfg`）一次性导入仍保留的设置。已有的新文件整体优先。导入器按旧节名和键匹配，包括已重命名的节；旧 `ShowPreHSettingsPanel` 同时控制新 `OpenPanelOnFreeH` 和 `ShowPanelIcon`。`TogglePanelKey` 是新增项，使用默认值。已删除的设置及 AutoHSetup 设置不导入。缺失或无效的旧值使用当前默认值（超出范围的值适用 BepInEx 的常规验证）。旧文件无法读取时记录日志并使用全新默认值。绝不写入或删除原文件。升级后请检查设置。通用设置 Enabled、OpenPanelOnFreeH、ShowPanelIcon 和 TogglePanelKey 在两个产品中均存在。DebugMode 和调试设置仅供 AutoKiss 使用。AutoKissEnabled、AlwaysKiss、UseAibuKissMode 及其他所有接吻专用设置仅供 AutoKiss 使用。初始设置仅供 AutoHSetup 使用。两个产品均不独立控制颈部、眼睛、眉毛或眨眼状态。

## 节顺序

两个产品均在第 01 节正上方显示 `Enabled`，不另设节标题（cfg 项仍属于 `01 - General`）。各节按显示顺序注册。下文的四项 Aibu 恢复设置和两项 Aibu 执行模式设置均需启用 Configuration Manager 的 Advanced settings；快捷键还需显示 Keyboard shortcuts。

| AutoKiss | AutoHSetup |
| --- | --- |
| 01 - General | 01 - General |
| 02 - Modes | 02 - H scene setup |
| 03 - Finish actions | 03 - Shortcuts |
| 04 - Distance | |
| 05 - Detection | |
| 06 - Shortcuts | |
| 07 - Aibu (Advanced) | |
| 08 - Debug (Advanced) | |

## 01 - General

| 设置 | 默认值 | 说明 |
| --- | ---: | --- |
| `Enabled` | `true` | 总开关。禁用后释放插件拥有的状态。 |
| `AutoKissEnabled` | `true` | 在插件保持加载时启用自动接吻。 |
| `AlwaysKiss` | `false` | `AutoKissEnabled` 也启用时，在已启用 H 模式中维持自动接吻所有权，跳过摄像机/接近进入与退出条件。Aibu 专用模式由 `UseAibuKissMode` 单独控制。 |
| `UseAibuKissMode` | `true` | 使用游戏专用 Aibu 接吻模式（包括专用摄像机及保持原生嘴部操作）。禁用时，Aibu 选择通用 AutoKiss 触发路径，不进入专用摄像机。高级设置（不在游戏内面板显示）。 |
| `OpenPanelOnFreeH` | `true` | 进入 Free H 时打开面板；AutoKiss 在游戏开始时关闭面板，AutoHSetup 在游戏过程中不可用。 |
| `ShowPanelIcon` | `true` | 显示面板图标。禁用时原热点不接收输入。 |
| `DebugMode` | `false` | 仅 AutoKiss：启用诊断工具；Advanced settings 的可见性独立于 DebugMode。 |

`AlwaysKiss = false` 时使用正常的接近状态机。`AlwaysKiss = true` 时，摄像机位置、视口、角度、距离、`EnterHoldSeconds`、`ExitGraceSeconds` 及基于接近条件的姿势变更检查不再控制 AutoKiss 的所有权。模式筛选、Finish 操作策略、游戏操作安全检查和冲突的 H 操作仍然适用。在 Aibu 中，`UseAibuKissMode` 单独决定 AutoKiss 是进入并维持游戏专用模式，还是使用通用触发路径。

在多伙伴场景中，`AlwaysKiss` 保持 H 场景的主要 `hand` / `lstFemale[0]` 伙伴，而不根据摄像机距离切换逻辑目标。

## 02 - Modes (仅 AutoKiss)

| 设置 | 默认值 |
| --- | ---: |
| `EnableInAibu` | `true` |
| `EnableInHoushi` | `false` |
| `EnableInSonyu` | `true` |

Aibu 默认启用。注意，同时设置 `UseAibuKissMode = true` 和 `AlwaysKiss = true` 可能使专用摄像机及输入状态持续有效。如果无法进行正常 H 场景操作，请按 `F1` 打开 Configuration Manager，或使用 `ToggleAlwaysKissKey`（默认 `K`）关闭 `AlwaysKiss`。

## 02 - H scene setup (仅 AutoHSetup)

| 设置 | 默认值 | 说明 |
| --- | ---: | --- |
| `OverrideInitialHLocation` | `true` | 同时使用 `InitialHLocationCategory` 和 `InitialHLocationNumber` 选择首选初始 H 点。不兼容时具体姿势请求优先。 |
| `InitialHLocationCategory` | `Laying` | 首选语义 H 点类别，例如 Laying、Standing 或 Wall。 |
| `InitialHLocationNumber` | `00` | 首选两位 HPointMove 点编号，可选 `00` 至 `29`。它是 `InitialHLocationCategory` 内物理 H 点按游戏原生列表顺序排列的从零开始的序号。 |
| `OverrideInitialHPosition` | `false` | 选择具体的初始 Aibu/Houshi/Sonyu 姿势。AutoHSetup 先在活动 H 点数据中搜索最近的兼容点；KKS 保留原生 `MovePointByChangeAnim` 作为额外回退路径。 |
| `InitialHPosition` | `game-default` | 显示为 `Game Default`。动态选择已安装的 Aibu、Houshi 和 Sonyu 姿势。具体值以稳定的 `mode:id` 键存储。 |
| `InitialHPositionFallback` | `GameDefault` | 仅当当前地图没有可提供所选姿势的兼容 H 点时使用。 |
| `OverrideInitialFemaleClothes` | `true` | 覆盖主要女性角色的初始服装状态，不修改角色卡或服装坐标文件。 |
| `InitialFemaleClothesPreset` | `Half 1` | `Game Default`、`Dressed`（State 0）、`Half 1`（State 1）、`Half 2`（State 2）、`Undressed`（State 3）或 `Custom`。 |
| `CustomInitialFemaleTopState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemaleBottomState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemaleBraState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemaleShortsState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemaleGlovesState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemalePantyhoseState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemaleSocksState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemaleIndoorShoesState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `CustomInitialFemaleOutdoorShoesState` | `GameDefault` | 仅在预设为 `Custom` 时使用。 |
| `AutoTransitionAibuToSonyu` | `true` | 若最终初始模式为 Aibu，则在配置的延迟后请求一次 Sonyu 转换。 |
| `AibuToSonyuDelaySeconds` | `10.0` | 一次性 Aibu → Sonyu 转换之前的延迟。设置 UI 拥有输入时计时器暂停。 |
| `SonyuTargetPositionId` | `-2` | 显示为 `Missionary / 正常位 (Auto)`。首选 Sonyu 姿势（Configuration Manager 中为 `Sonyu (Insert) target position`）。KKS 可使用原生动画驱动的点移动；KK 使用显式兼容点移动。 |
| `SonyuPositionFallback` | `FirstAvailableSonyu` | 仅当当前地图没有可提供首选 Sonyu 姿势的兼容 H 点时使用。 |
| `ShowAibuToSonyuCountdown` | `true` | 在 Aibu → Sonyu 计时器活动时显示面向用户的倒计时反馈。 |
| `AibuToSonyuCountdownStyle` | `ProgressBarAndSeconds` | 显示 `Seconds`、`ProgressBar` 或 `ProgressBarAndSeconds`。 |

AutoHSetup 独立于 AutoKiss。指定具体初始姿势时，**姿势是主要请求，地点是偏好条件**。AutoHSetup 在请求确切动画之前准备最近的兼容 H 点。KKS 还可使用游戏原生的 `MovePointByChangeAnim` 移动路径。仅在无法解析或使用所请求姿势后才应用姿势回退设置。

`InitialHLocationCategory` 是 Laying/Standing/Wall 等语义 HPointMove 类别。`InitialHLocationNumber` 不是另一个类别 ID，而是所选语义类别中物理 H 点按游戏原生点列表顺序排列的从零开始的序号。

`InitialHPosition` 从已安装游戏中发现 Aibu、Houshi 和 Sonyu 动画，并缓存其 ID/名称目录。全新安装时，必须先进入一次 H 场景才能使用目录；目录为空时，Configuration Manager 和游戏内面板会提示这一要求。`[+]`/`[-]` 标记是临时的，表示当前 H 点的可用性。

初始服装使用游戏的九个标准槽位（Top、Bottom、Bra、Shorts、Gloves、Pantyhose、Socks、室内鞋、室外鞋）。统一预设为所有槽位请求相同的原始状态值。`Custom` 启用 `CustomInitialFemale...State` 项。覆盖在 H 场景的 `ChaControl` 完整创建且 `dictStateType` 可用之后应用。不支持的请求状态归一化为大于或等于请求值的最小支持状态；若不存在更高状态，则使用该物品的最高支持状态。空槽位保持不变。

`SonyuTargetPositionId` 在延迟的 Aibu → Sonyu 转换中使用相同的兼容点和精确姿势策略。`SonyuPositionFallback` 仅在无法使用首选目标时应用。

倒计时叠加层默认启用，以便用户知道自动模式变更即将发生。它读取控制器实际剩余时间。当 Configuration Manager 或游戏的 Config 场景拥有输入优先权时，计时器和叠加层同时暂停并显示 `PAUSED`。

## 03 - Finish actions (仅 AutoKiss)

| 设置 | 默认值 | 说明 |
| --- | ---: | --- |
| `FinishDuringAutoKiss` | `AllowFinishAndStopKiss` | 选择 Finish 操作与 AutoKiss 所拥有接吻之间的交互方式。 |
| `FinishRequestConfirmSeconds` | `1.00` | 未确认的 Finish 边沿保持待处理的最长时间。 |
| `FinishReturnStableSeconds` | `0.20` | 释放 Finish 门控前所需的 Finish 后稳定时间。 |

`FinishDuringAutoKiss` 的取值：

| 值 | 行为 |
| --- | --- |
| `AllowFinishAndStopKiss` | 停止 AutoKiss 并允许 Finish 操作。 |
| `SuppressFinishAndKeepKiss` | 维持 AutoKiss 并阻止 Finish 转换。 |
| `AllowFinishAndKeepKiss` | 保持 AutoKiss 活动并允许 Finish 操作。 |
| `RandomPerFinish` | 每个 Finish 序列从上述三种策略中选择一次。 |

## 04 - Distance (仅 AutoKiss)

| 设置 | 默认值 | 说明 |
| --- | ---: | --- |
| `UseWorldDistance` | `false` | 触发判定中纳入世界空间距离。 |
| `StartDistance` | `0.20` | 允许开始接吻的最大距离。 |
| `EndDistance` | `0.40` | 评估活动接吻时使用的距离阈值。 |
| `ReferenceFov` | `60` | 光学距离的参考垂直 FOV。 |

`UseWorldDistance = false` 时，AutoKiss 使用光学距离。启用后，进入和继续判定使用世界空间距离与光学距离中较小的有效值。

## 05 - Detection (仅 AutoKiss)

| 设置 | 默认值 | 说明 |
| --- | ---: | --- |
| `MinimumCameraDepth` | `0.08` | 嘴部目标在游戏摄像机前方所需的最小深度。 |
| `EnterHoldSeconds` | `0.25` | 开始接吻前所有接近进入条件必须持续为真的时间。 |
| `ExitGraceSeconds` | `0.15` | 继续条件不满足后结束接吻之前的宽限期。 |
| `CooldownSeconds` | `0.35` | 停止/失败后恢复正常进入检测之前的清理延迟。 |
| `ContinueAcrossPositionChanges` | `true` | 姿势变更后嘴部仍满足开始条件范围时，保持或立即恢复 AutoKiss。 |
| `ViewportMarginX` | `0.15` | 进入视口左右各边缘排除的水平比例。 |
| `ViewportMarginY` | `0.08` | 进入视口上下各边缘排除的垂直比例。 |
| `ActiveViewportOverscanX` | `0.20` | 插件拥有的接吻活动期间水平屏幕外容许范围。 |
| `ActiveViewportOverscanY` | `0.25` | 插件拥有的接吻活动期间垂直屏幕外容许范围。 |
| `EnterLookAngle` | `25` | 进入时摄像机到嘴部的最大角度（度）。 |
| `EnterFaceAngle` | `55` | 进入时相对面部正面的最大角度（度）。 |
| `ExitLookAngle` | `45` | 接吻期间摄像机到嘴部的角度限制（度）。 |
| `ExitFaceAngle` | `85` | 接吻期间相对面部正面的角度限制（度）。 |

专用 Aibu 模式因接近条件退出后，请在清理完成后先移到 StartDistance 之外再靠近。这可防止从恢复后的摄像机位置立即重新进入。这些是接近模式的设置。`AlwaysKiss` 生效期间跳过空间进入/退出检查，但 `CooldownSeconds` 仍防止清理或失败后的立即重启循环。

## 06 - Shortcuts (AutoKiss) / 03 - Shortcuts (AutoHSetup)

`ToggleAlwaysKissKey` 默认为 `K`。其他所有快捷键默认为 `Not Set`。

| 设置 | 可用性 |
| --- | --- |
| `ToggleAutoKissKey` | 普通配置；默认 `Not Set` |
| `ToggleAlwaysKissKey` | 普通配置；默认 `K` |
| `ToggleAibuKissModeKey` | 高级配置；默认 `Not Set`；不在游戏内面板显示。 |
| `TogglePanelKey` | 普通配置；默认 `Not Set` |

在游戏玩法外壳不存在且 Free H 已加载的每次进入时，AutoHSetup 的图标和面板均可用；其他时候其切换、按键捕获和输入阻断均不活动。两个图标位于右侧（AutoHSetup 在 AutoKiss 下方），通常分别位于 y=98 和 y=146 像素，并限制在屏幕范围内；窗口可重叠，但保留图标列。AutoKiss 面板显示三个普通快捷键（面板、AutoKiss、AlwaysKiss）。高级 Aibu 模式快捷键仅可在 Configuration Manager 中配置。AutoHSetup 仅显示 TogglePanelKey。面板可用时，面板键优先于其他快捷键。AutoKiss 每帧最多执行一个符合条件的快捷键操作，顺序为：面板、调试叠加层、AutoKiss 切换、AlwaysKiss 切换、Aibu 模式切换、调试目标轮换、调试手动操作。同时按下 AutoKiss 内不同按键时也适用此规则。两个独立插件不会协调快捷键分配，请使用不同按键。外部设置 UI 及其退出宽限期抑制运行时快捷键并取消按键捕获。即使图标隐藏，也可使用 Close 按钮。如果图标和快捷键均已禁用，请在 Configuration Manager 中重新配置。点击快捷键值，然后按所需键，可同时按住 Ctrl/Alt/Shift。Esc 取消；Backspace/Delete 清除绑定为 `Not Set`。**Reset** 恢复设置默认值（`ToggleAlwaysKissKey` 为 `K`，其余三个为 `Not Set`）。

## 07 - Aibu (仅 AutoKiss; 高级设置)

| 设置 | 默认值 | 说明 |
| --- | ---: | --- |
| `RestoreAibuContext` | `true` | 捕获先前 Aibu 物品并在插件拥有的接吻后恢复。 |
| `RestartAibuItem` | `true` | 游戏方法可用时重新启动已捕获的 Aibu 物品。 |
| `BlockExistingMouthAction` | `true` | 防止 AutoKiss 在已经选中的嘴部操作之上启动。 |
| `RestoreDelaySeconds` | `0.12` | 恢复已捕获 Aibu 物品之前的延迟。 |

`UseAibuKissMode = true`（默认）时，AutoKiss 进入游戏原生 `HandCtrl.OnCollision()` 的嘴部路径，由游戏像真实点击嘴部一样初始化 `action`、`ctrl=drag`、`isKiss` 及专用摄像机。随后，仅在 AutoKiss 拥有接吻操作期间，在该主要 HandCtrl 的拖动操作内部将左键 0 报告为按住。`UseAibuKissMode = false` 时不进入此专用嘴部路径，而使用其他 H 模式采用的通用 `AddKiss` / `DragStart` 触发器。自动退出专用模式时，如果真实左键输入未按住，则通过游戏自身的释放路径释放同一仍有效的原生拖动；仅在原生释放后恢复所捕获状态。其他输入及其他 `HandCtrl` 实例保持不变。可选提供程序的启动仲裁仅限于同一已拥有的原生操作。

`UseAibuKissMode` 位于 `01 - General`，而非 `07 - Aibu`。`02 - Modes` 中的 `EnableInAibu` 独立决定 Aibu 是否允许自动取得所有权。`07 - Aibu` 的四项恢复设置保留原键和默认值，全部为 Advanced settings。此设置独立于 `AlwaysKiss`：`AlwaysKiss` 控制空间进入/退出所有权，而 `UseAibuKissMode` 选择 Aibu 专用的游戏侧实现。恢复路径保持谨慎，仅在同一 H 场景上下文仍有效时恢复捕获的物品。

## 08 - Debug (仅 AutoKiss)

本节所有项目均为 Advanced settings；只要 Configuration Manager 启用 Advanced settings，即可显示，不受 `DebugMode` 影响。DebugMode 仍控制诊断工具的执行。AutoHSetup 不具有 DebugMode 或调试节；保留正常运行及失败日志，并使用固定 0.75 秒场景扫描间隔。

| 设置 | 默认值 | 说明 |
| --- | ---: | --- |
| `ToggleOverlayKey` | `Not Set` | 切换诊断叠加层。 |
| `CycleTargetKey` | `Not Set` | 循环切换诊断选定的女性目标。 |
| `ManualKissKey` | `Not Set` | 为测试手动启动/停止接吻引擎。 |
| `Overlay` | `true` | Debug Mode 启用时显示诊断叠加层。 |
| `LogSamples` | `true` | 将诊断摘要写入 BepInEx 日志（AutoKiss 定期输出）。 |
| `LogIntervalSeconds` | `1.0` | 诊断日志间隔。 |
| `SceneScanIntervalSeconds` | `0.75` | 验证缓存的 H 场景上下文的间隔。 |
| `CameraRescanIntervalSeconds` | `0.35` | 检查是否需要重新解析游戏摄像机的间隔。 |
| `ActionBridgeRescanSeconds` | `0.50` | 验证缓存的 `HandCtrl`/`HFlag` 操作上下文的间隔。 |
| `CompatibilityScanSeconds` | `0.75` | 读取可选插件运行时状态的间隔。 |
| `PlayerMouthOffsetX` | `0.00` | 虚拟玩家嘴部相对摄像机的水平偏移（米）。 |
| `PlayerMouthOffsetY` | `-0.10` | 虚拟玩家嘴部相对摄像机的垂直偏移（米）。 |
| `PlayerMouthOffsetZ` | `0.02` | 虚拟玩家嘴部相对摄像机的前向偏移（米）。 |

### H 场景中的设置编辑

BepInEx Configuration Manager 和游戏自身的 `Config` 场景具有高于 AutoKiss 的输入优先权。进入任一设置 UI 将释放当前由 AutoKiss 拥有的接吻，抑制新的自动开始/恢复，并在 UI 关闭后的短暂 `0.25 s` 转换宽限期内继续抑制。

游戏内 AutoKiss 面板有意采用不同设计：H 场景中打开或操作它**不会**释放活动中的 AutoKiss，也不会抑制自动取得所有权。面板消耗自身的指针输入，以减少点击穿透至游戏。AutoHSetup 面板仅在 Free H 进入界面可用。在 H 场景中，外部设置 UI 具有输入优先权时，其初始自动化和倒计时暂停。

## 面板标签

AutoKiss 在 `Kiss Distance (Camera-to-Mouth)` 面板节显示 `StartDistance` 和 `EndDistance`。按钮每次点击以 0.01 m 为步长，在现有配置范围（0.01–3.00 m 和 0.01–5.00 m）内调整与 Configuration Manager 相同的值。请保持 EndDistance 大于 StartDistance。AutoKiss 面板将 `AutoKissEnabled` 显示为 `AutoKiss`，将 `AlwaysKiss` 显示为 `Always Kiss`。两个面板均在面向用户的模式标签中使用 Aibu (Tease)、Houshi (Serv)、Sonyu (Insert)，不重命名键、枚举值或目录 ID。
