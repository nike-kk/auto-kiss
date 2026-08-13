# AutoKiss Flow

AutoKiss Flowは、**コイカツ（KK）**および**コイカツ！サンシャイン（KKS）**向けのBepInEx 5プラグインです。通常の非VR Hシーンで、カメラと口元の接近からゲームのキス動作を開始できるほか、任意の`AlwaysKiss`モードではカメラ位置に関係なく自動キスの所有状態を維持できます。

キス自動化を中心機能としつつ、接近判定、モード判定、Finishアクションのポリシー、Hシーン進行の自動化をこのプラグインが管理します。ゲーム側のキス実行にはAutoKiss内蔵エンジンを使用し、必要に応じてSensibleHをフォールバックまたは明示的なプロバイダーとして利用できます。

> **バージョン：** `0.5.0`

English: [README.md](README.md)  
简体中文: [README.zh-CN.md](README.zh-CN.md)

## 対応ゲーム

| ゲーム | DLL | リリースZIP |
| --- | --- | --- |
| コイカツ | `KK_AutoKissFlow.dll` | `AutoKissFlow_v0.5.0_KK.zip` |
| コイカツ！サンシャイン | `KKS_AutoKissFlow.dll` | `AutoKissFlow_v0.5.0_KKS.zip` |

KK版とKKS版は別ビルドです。対象ゲームに対応するDLLだけを導入してください。

## 主な機能

- 通常の非VR Hシーンで、カメラと女性の口元の接近に応じてキスを開始する
- `AlwaysKiss`を有効にすると、カメラ位置・画面内外・角度・距離による開始／終了条件を無視しつつ、Aibu専用キスモードの使用は`UseAibuKissMode`で独立して制御する
- 複数女性シーンの接近モードではカメラに明確に近い女性を選び、`AlwaysKiss`ではHシーン側のメイン女性を維持する
- FOVを考慮したOptical distanceを既定で使用し、カメラMODによるFOV変更に追従する
- 必要に応じてWorld distanceも距離判定に加える
- Aibu・Houshi・Sonyuをそれぞれ独立して有効／無効にする
- `UseAibuKissMode = true`ではゲーム標準のAibu専用キスカメラと継続入力を使用し、OFFでは汎用AutoKiss経路を使用する
- 開始Hポイントを、ゲームのHPointMoveに対応した2つのプルダウン（`寝`/`立ち`等に対応する場所タイプと、`00`～`29`の2桁ポイント番号）で指定する。番号は、選択した場所タイプに属するHポイントをゲームのネイティブ順に並べたときの0始まりの番号として扱う
- Free Hのキャラカード／マップ選択画面にコンパクトな設定パネルを表示し、非VR Hシーン中も画面右上のホバー時のみ見えるアイコンから開けるようにする。通常の3つのランタイムショートカットもこのパネルで変更できる
- インストール済みゲームのカタログからAibu・Houshi・Sonyuの開始体位を選択し、現在地で実行できない場合はまずその体位と互換性のある最寄りHポイントへ移動する。KKSではさらにゲーム標準の`MovePointByChangeAnim`経路も最終的な移動候補として利用する
- メイン女性の開始時衣服状態を`Game Default`、`Dressed`、`Half 1`、`Half 2`、`Undressed`、または部位別`Custom`で指定し、キャラクターカード自体は変更しない
- 最終的な開始モードがAibuの対象Hシーンを設定時間後にSonyuへ自動遷移させ、既定で画面上にカウントダウンを表示する
- 遅延遷移用のSonyu体位カタログを検出し、`正常位 / Missionary`、`First Available`、フォールバックを利用できるようにする
- AutoKiss中のFinish動作を4種類のポリシーから選択する
- 体位変更後も開始条件を満たす場合はAutoKissを継続または即時再開する
- 設定に応じて、プラグイン所有のキスで中断されたAibuアイテムを復元する
- SensibleHを任意のキスエンジン／視線制御プロバイダーとして利用する
- AutoKissが視線制御を所有するとき、首・視線・まばたき・目の開き具合を制御する
- 任意のデバッグログと画面上診断オーバーレイを提供する

AutoKiss Flowは、舌アニメーション、FrenchKiss強制、口ブレンドシェイプ、唾液表現を実装しません。

## 必要環境

### 実行

- コイカツまたはコイカツ！サンシャイン
- BepInEx 5

### ソースからのビルド

- Windows
- Visual StudioまたはVisual Studio Build ToolsとMSBuild
- KK：.NET Framework 3.5 Targeting Pack
- KKS：.NET Framework 4.6 Targeting Pack
- 対象ゲームとBepInExの参照DLL

[docs/BUILDING.md](docs/BUILDING.md)に記載したビルド用参照DLLを用意してからコンパイルしてください。ローカルの参照ファイルは、Gitで無視される`.dependencies/`に配置できます。

## 導入

対象ゲーム用のZIPをゲームルートへ展開します。

```text
BepInEx/plugins/AutoKissFlow/KK_AutoKissFlow.dll
```

または、

```text
BepInEx/plugins/AutoKissFlow/KKS_AutoKissFlow.dll
```

> **旧AutoKissから更新する場合:** `KK_AutoKiss.dll` / `KKS_AutoKiss.dll` は削除してからAutoKiss Flowを導入してください。同一GUIDの旧DLLと新DLLを同時に読み込ませないためです。

初回起動時に次の設定ファイルが生成されます。

```text
KK:  BepInEx/config/com.autokiss.kk.cfg
KKS: BepInEx/config/com.autokiss.kks.cfg
```

## 既定動作

- プラグイン全体：有効
- 距離によるAutoKiss：有効
- AlwaysKiss：無効
- Aibu：無効
- Aibu専用キスモード：有効
- Hシーン開始場所の上書き：無効
- 開始場所タイプ：`Standing`
- 開始場所番号：`00`
- Free H開始前設定パネル：有効
- Hシーン開始体位の上書き：無効
- 開始体位：`Game Default`
- 開始時衣服状態の上書き：無効
- 開始時衣服プリセット：`Dressed`
- 初期AibuからSonyuへ自動遷移：無効
- Aibu→Sonyu遅延：`10秒`
- Aibu→Sonyuカウントダウン表示：有効
- カウントダウン形式：`ProgressBarAndSeconds`
- Sonyu対象体位：`正常位 / Missionary (Auto)`
- Houshi：無効
- Sonyu：有効
- 開始距離：`0.20 m`
- 終了距離：`0.40 m`
- World distance：無効
- KissEngineProvider：`Auto`
- GazeProvider：`Auto`
- Debug mode：無効
- 診断オーバーレイ：Debug mode有効時は既定で有効
- 診断ログサンプル：Debug mode有効時は既定で有効
- AlwaysKissショートカット：`K`
- その他のショートカット：`Not Set`

> **Aibuの注意:** Aibuは既定で無効です。Aibu・`UseAibuKissMode`・`AlwaysKiss`を同時に有効にすると、Aibu専用キスカメラのため通常のHシーン操作ができなくなる場合があります。その場合は`K`（AlwaysKissの既定ショートカット）を押すか、`F1`で設定画面を開いて`AlwaysKiss`をOFFにしてください。

`KissEngineProvider = Auto`では、まずAutoKiss内蔵エンジンを使用し、そのゲーム側キス開始経路で開始できない場合だけSensibleHをフォールバック候補にします。

## 設定

設定項目は機能上の順序に沿って整理されています。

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

デバッグ専用設定は`DebugMode`を有効にした場合だけ表示します。デバッグ専用ショートカットも`10 - Shortcuts`ではなく`11 - Debug`にまとめています。詳細は[docs/CONFIGURATION.md](docs/CONFIGURATION.md)を参照してください。

## リポジトリ

- GitHub: https://github.com/nike-kk/auto-kiss
- Codeberg ミラー: https://codeberg.org/nike-kk/auto-kiss

## ビルド

```cmd
build.cmd
```

`build.cmd`を実行すると、KK／KKSのどちらをビルドするか、ローカルの`.dependencies/`を使用するか、使用しない場合はどの参照ルートを使用するかを順に確認します。

PowerShellから直接実行することもできます。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KK
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1" -Target KKS
```

KK・KKSの両方をビルド：

```cmd
build-all.cmd
```

生成物：

```text
dist/AutoKissFlow_v0.5.0_KK.zip
dist/AutoKissFlow_v0.5.0_KKS.zip
dist/SHA256SUMS.txt
```

参照DLLの構成は[docs/BUILDING.md](docs/BUILDING.md)を参照してください。

## SensibleH・CyuNoVRとの関係

- SensibleHは、任意のキスエンジンおよび視線プロバイダーとして使用できます。
- SensibleHが`Disable`、または非VRで`VrOnly`の場合は非稼働として扱います。
- CyuNoVRは診断と外部プラグイン競合情報のためにのみ確認します。
- AutoKiss Flowは外部プラグインの設定を自動変更しません。

詳細は[docs/COMPATIBILITY.md](docs/COMPATIBILITY.md)を参照してください。

## ドキュメント

- [Architecture](docs/ARCHITECTURE.md)
- [Building](docs/BUILDING.md)
- [Configuration](docs/CONFIGURATION.md)
- [Compatibility](docs/COMPATIBILITY.md)
- [Testing](docs/TESTING.md)
- [Release procedure](RELEASING.md)

## ライセンス

AutoKiss Flowのソースコードは[MIT License](LICENSE)で公開します。
