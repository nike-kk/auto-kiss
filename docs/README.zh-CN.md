# AutoKiss / AutoHSetup

[English](../README.md) · [日本語](README.ja.md)

适用于 **Koikatsu（KK）和 Koikatsu Sunshine（KKS）** 的 BepInEx 5 插件。

| 插件 | 功能 |
| --- | --- |
| **AutoKiss** | 根据摄像机与嘴部之间的距离自动接吻。 |
| **AutoHSetup** | 指定 H 场景开始时的地点和姿势。 |

两个插件可以独立使用，也可以同时使用。

> **版本：** `0.6.0`

## 支持的游戏

| Game | AutoKiss | AutoHSetup |
| --- | --- | --- |
| Koikatsu | `KK_AutoKiss.dll` | `KK_AutoHSetup.dll` |
| Koikatsu Sunshine | `KKS_AutoKiss.dll` | `KKS_AutoHSetup.dll` |

仅支持普通非 VR 游戏模式，不支持 Studio。

## 安装方法

从 [Releases](https://github.com/nike-kk/auto-kiss/releases) 下载对应的 ZIP，将 DLL 放在 `BepInEx/plugins/` 下的目录中。

配置文件会在 `BepInEx/config/` 中创建。

```text
AutoKiss:   com.autokiss.kk.standalone.cfg / com.autokiss.kks.standalone.cfg
AutoHSetup: com.autohsetup.kk.cfg / com.autohsetup.kks.cfg
```

**从 v0.5.0 升级：** 请删除旧版 v0.5.0 的 DLL 文件。在 v0.6.0 的 AutoKiss 配置文件尚不存在的首次启动时，从对应的旧 `com.autokiss.kk.cfg` / `com.autokiss.kks.cfg` 导入仍保留的设置。AutoKiss 的新增或缺失项目使用默认值。AutoHSetup 的所有项目均使用默认值。v0.5.0 的 cfg 文件不会被修改。

## 默认行为

所有设置的详细说明请参阅[设置参考](CONFIGURATION.zh-CN.md)。

### AutoKiss

| 设置 | 默认值 |
| --- | --- |
| AutoKiss | `启用` |
| AlwaysKiss | `禁用` |
| Finish during AutoKiss | `Allow finish + stop kiss` |
| Aibu (Tease) | `启用` |
| Houshi (Serv) | `禁用` |
| Sonyu (Insert) | `启用` |
| StartDistance | `0.20 m` |
| EndDistance | `0.40 m` |
| AlwaysKiss 快捷键 | `K` |

### AutoHSetup

| 设置 | 默认值 |
| --- | --- |
| Override initial location | `启用` |
| Location type | `Laying` |
| Location number | `00` |
| Override initial position | `禁用` |
| Override initial clothes | `启用` |
| Clothes preset | `Half 1` |
| Auto transition | `启用` |
| 延迟时间 | `10 秒` |
| Show countdown | `启用` |

## 运行环境

- Koikatsu 或 Koikatsu Sunshine
- BepInEx 5 和兼容的 Harmony
- Configuration Manager（可选，推荐用于详细设置）

## 与其他插件的兼容性

AutoKiss 支持与 SensibleH 1.2.6 的有限集成，仅出于诊断目的读取 CyuNoVR。两者都不是必需的，也不会修改其他插件的设置。

## 代码仓库

- GitHub: <https://github.com/nike-kk/auto-kiss>
- Codeberg: <https://codeberg.org/nike-kk/auto-kiss>

## 构建

需要 Windows、MSBuild、.NET Framework 3.5（KK）/ 4.6（KKS）目标框架包，以及游戏和 BepInEx 的引用程序集。

```cmd
scripts\build-all.cmd
```

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-all.ps1
```

单独构建时使用 `scripts/build.cmd`。四个 ZIP 和 `SHA256SUMS.txt` 将输出到 `dist/`。[开发资料](DEVELOPMENT.zh-CN.md) 说明了引用程序集的目录布局、构建选项、测试及发布流程。

## 许可证

[MIT License](../LICENSE)
