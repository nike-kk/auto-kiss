# AutoKiss / AutoHSetup

[English](../README.md) · [简体中文](README.zh-CN.md)

**コイカツ（KK）・コイカツサンシャイン（KKS）**のBepInEx 5プラグインです。

| プラグイン | 機能 |
| --- | --- |
| **AutoKiss** | カメラと口の距離に応じて自動的にキスします。 |
| **AutoHSetup** | H開始時の位置や体位を指定します。 |

それぞれ単独で使え、同時に使うこともできます。

> **バージョン:** `0.6.0`

## 対応ゲーム

| Game | AutoKiss | AutoHSetup |
| --- | --- | --- |
| Koikatsu | `KK_AutoKiss.dll` | `KK_AutoHSetup.dll` |
| Koikatsu Sunshine | `KKS_AutoKiss.dll` | `KKS_AutoHSetup.dll` |

通常の非VRプレイ専用です。Studioには対応していません。

## 導入方法

[Releases](https://github.com/nike-kk/auto-kiss/releases) から対象ZIPを取得し、DLLを `BepInEx/plugins/` より下の階層に配置します。

Configは `BepInEx/config/` に作成されます。

```text
AutoKiss:   com.autokiss.kk.standalone.cfg / com.autokiss.kks.standalone.cfg
AutoHSetup: com.autohsetup.kk.cfg / com.autohsetup.kks.cfg
```

**v0.5.0からの更新：** 旧v0.5.0のDLLファイルは削除してください。v0.6.0のAutoKissのConfigが存在しない初回起動時に、対応する旧 `com.autokiss.kk.cfg` / `com.autokiss.kks.cfg` から存続する設定を引き継ぎます。AutoKissの新規・欠落項目は既定値が使用されます。AutoHSetupはすべて既定値が使用されます。v0.5.0のcfgファイルは変更されません。

## 既定の動作

全設定の詳細は [設定リファレンス](CONFIGURATION.ja.md) を参照してください。

### AutoKiss

| 設定 | 既定値 |
| --- | --- |
| AutoKiss | `有効` |
| AlwaysKiss | `無効` |
| Finish during AutoKiss | `Allow finish + stop kiss` |
| Aibu (Tease) | `有効` |
| Houshi (Serv) | `無効` |
| Sonyu (Insert) | `有効` |
| StartDistance | `0.20 m` |
| EndDistance | `0.40 m` |
| AlwaysKiss ショートカット | `K` |

### AutoHSetup

| 設定 | 既定値 |
| --- | --- |
| Override initial location | `有効` |
| Location type | `Laying` |
| Location number | `00` |
| Override initial position | `無効` |
| Override initial clothes | `有効` |
| Clothes preset | `Half 1` |
| Auto transition | `有効` |
| 遅延時間 | `10秒` |
| Show countdown | `有効` |

## 動作環境

- コイカツまたはコイカツサンシャイン
- BepInEx 5と対応するHarmony
- Configuration Manager（任意、詳細設定のため推奨）

## 他のプラグインとの互換性

AutoKissはSensibleH 1.2.6との限定的な連携に対応し、CyuNoVRは診断目的でのみ参照します。いずれも必須ではなく、他のプラグインの設定は変更しません。

## リポジトリ

- GitHub: <https://github.com/nike-kk/auto-kiss>
- Codeberg: <https://codeberg.org/nike-kk/auto-kiss>

## ビルド

Windows、MSBuild、.NET Framework 3.5（KK）/ 4.6（KKS）のターゲティングパック、ゲーム・BepInExの参照アセンブリが必要です。

```cmd
scripts\build-all.cmd
```

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-all.ps1
```

個別ビルドには `scripts/build.cmd` を使用します。4種類のZIPと `SHA256SUMS.txt` が `dist/` に出力されます。[開発資料](DEVELOPMENT.ja.md) に参照配置・ビルドオプション・試験・公開手順を記載しています。

## ライセンス

[MIT License](../LICENSE)
