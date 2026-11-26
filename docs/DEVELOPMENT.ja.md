# 開発・リリース

利用者向け説明：[English](../README.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)。全設定：[設定リファレンス](CONFIGURATION.ja.md)。

## ビルド

対応対象はデスクトップ版KK・KKSのみです。VR実行ファイル、VR起動引数、検出されたVR Hシーン、およびStudioは対象外です。両プラグインともBepInEx 5、対象別Unity参照アセンブリ、Harmonyを使用します。Configuration Managerは任意です。SensibleH 1.2.6との連携は限定されており、任意メソッドを利用できない場合は処理を妨げずに通過させます。他バージョンでの動作は保証しません。

両製品ともKoikatsu（KK）とKoikatsu Sunshine（KKS）用のDLLを個別にビルドします。2つの対象は異なるUnity参照セットと異なる.NET Frameworkターゲットバージョンを使用します。

### ツールチェーン

- Windows
- Visual Studio または Visual Studio Build Tools
- MSBuild
- KK用 .NET Framework 3.5 Targeting Pack
- KKS用 .NET Framework 4.6 Targeting Pack

新しい.NET Frameworkランタイムは必要なターゲティングパックの代わりにはなりません。

### 参照アセンブリ

ビルドには選択した対象用のBepInEx、Harmony、Unity参照アセンブリが必要です。現在の基準は参照0Harmony.dllが提供する6引数のHarmony.Patch APIを必要とします。古い4引数または5引数のみのAPIには対応しません。

ローカル開発では `-GameRoot` を省略した場合、ビルドスクリプトは `.dependencies/` の下に以下の構造を探します。`.dependencies/` はGit管理対象外で、公開リポジトリには含まれません。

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

`-GameRoot` で別の参照ルートを明示的に指定することもできます。選択対象が期待するものと同じディレクトリ構造を提供する必要があります。

### 個別ビルド

```cmd
scripts\build.cmd
```

CMDラッパーは対話式です。対象（`KK` または `KKS`）と製品（`AutoKiss` または `AutoHSetup`）を尋ね、次に `.dependencies/` を使用するか尋ねます。`.dependencies/` を使わない場合は別の参照ルートの入力を求めます。

PowerShellでの同等コマンド：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" -Target KK
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" -Target KKS
```

非対話ビルドや追加オプションを使う場合は `scripts/build.ps1` を直接呼び出します。参照ルートを明示する例：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build.ps1" `
  -Target KKS `
  -GameRoot "C:\path\to\kks-references"
```

任意のPowerShell引数：

```text
-Product AutoKiss|AutoHSetup
-MSBuild <path-to-MSBuild.exe>
```

パッケージ作成スクリプトはReleaseのみをビルドします。DebugコンパイルにはMSBuildを直接 `/p:Configuration=Debug` 付きで使用します。リリースアーカイブは作成されません。

### 製品・ゲームの全4組合せをビルド

```cmd
scripts\build-all.cmd
```

または：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build-all.ps1"
```

`-KKGameRoot` と `-KKSGameRoot` でルートを明示できます。

### 出力

```text
dist/AutoKiss_v0.6.0_KK.zip
dist/AutoKiss_v0.6.0_KKS.zip
dist/AutoHSetup_v0.6.0_KK.zip
dist/AutoHSetup_v0.6.0_KKS.zip
dist/SHA256SUMS.txt
```

各アーカイブには `BepInEx/plugins/<Product>/` 以下の対象DLLと、アーカイブルートのMIT `LICENSE` が含まれます。利用者向け説明はZIPではなくリポジトリのREADMEにあります。中間・出力ファイルは製品、ゲーム、構成ごとに分離されます。

全4パッケージのビルド後、リポジトリルートから `python scripts/verify_release.py` を実行します（Python 3、標準ライブラリのみ）。検証器はアーカイブ内容とチェックサムを検査し、DLLの動作は検査しません。

ReleaseビルドではPDB・デバッグメタデータを無効にし、`scripts/build.ps1` が生成DLL内のリポジトリパス、参照ルート、現在の `USERPROFILE` を検索します。これらのローカル絶対パスがバイナリに残る場合はパッケージ作成を停止します。

### MSBuildの直接使用

`AutoKiss.csproj` は `GameRoot`、`GameDataDir`、`GameTarget`、`ProductTarget` プロパティを使用します。

例：

```powershell
msbuild .\src\AutoKiss\AutoKiss.csproj `
  /t:Rebuild `
  /p:Configuration=Release `
  /p:GameTarget=KKS `
  /p:ProductTarget=AutoKiss `
  /p:GameRoot="C:\path\to\kks-references" `
  /p:GameDataDir=KoikatsuSunshine_Data
```

検証器では4つのReleaseビルド出力が `src/AutoKiss/bin/<Product>/<Game>/Release/` に残っている必要があります。パッケージ内の各DLLを対応するビルド出力とバイト単位で比較します。DLL動作を検証するものではありません。全組合せのビルドは参照ルート検証前に旧チェックサムリストを無効化します。単一Releaseビルドも（引数検証後）参照ルートやツールを確認する前にリストを無効化します。全組合せのビルドが成功した場合のみ再生成します。

MSBuildを直接使用する場合は非対応のGameTarget/ProductTarget値を拒否し、アセンブリ解決前に必須の明示参照パスをすべて確認します。

リリーススクリプトは対象・製品の大文字小文字を区別せず入力を受け付け、`KK` / `KKS`、`AutoKiss` / `AutoHSetup` に正規化します。MSBuildの直接使用ではこれらの正規表記を使用してください。C#のゲームシンボルは入力時の大文字小文字に関係なく正規表記に固定されます。

## アーキテクチャ

1プロジェクトから独立した2製品をビルドします。`Plugin` は `AutoKissSession`（AutoKiss）または `HSceneSetupSession`（AutoHSetup）を作成します。共通ランタイム基盤はシーン検出、リフレクションヘルパー、入力ゲート、設定パネルです。プラグイン間API、ロード排他、共有cfgはありません。両者とも非VRプロセス・シーンの範囲を制限し、固有のライフサイクルとリソースを所有します。

AutoKissだけがキス動作ブリッジ、近接サンプリング、キス・Finishパッチ、診断（既存のCyuNoVR読み取り専用診断を含む）をコンパイルします。AutoHSetupだけが開始時の場所・体位・衣服・カタログ・コントローラー・カウントダウンのコードをコンパイルします。設定による遷移は既存のゲーム標準メソッドで実行します。独立した首・目・眉・まばたき制御、プロバイダー固有の視覚連携、互換性警告はありません。任意のAibuProviderPatchは自動所有中の限定通知ガードを維持し、同じ自動所有のネイティブAibu handに対するSensibleHの自律StartMoMi開始のみを阻止します。プロバイダーの停止、設定変更、他の音のミュートは行いません。通常のネイティブ自動終了時は先にAutoKissゲートを解放し、実際の左入力が押されていない場合は生存中の所有handのネイティブDragActionを1回呼び出します。限定的な解放時の入力合成ではプロバイダーによる疑似保持ではなく実入力を読みます。取得コンテキストを復元する前にネイティブ状態を確認します。別動作、置換されたコンテキスト、Finishによる引継ぎに対して強制解放してはいけません。

### v0.5.0設定の一度限りの移行

旧設定を取り込むのはAutoKissのみで、新Configファイルが存在しない場合の初回バインド前に限ります。対応する旧ファイルを保存無効のBepInEx ConfigFileで読みます。現行の型と検証を用い、存続項目を元のセクション・キーでバインドし、新規既定値メタデータを変更せずに値をコピーして、バインド後に新ファイルを1回保存します。`03 - H scene flow/ShowPreHSettingsPanel` を `OpenPanelOnFreeH` と `ShowPanelIcon` の両方に対応させます。`TogglePanelKey` に旧設定はありません。廃止項目やAutoHSetupの設定は取り込みません。欠落・無効値は通常の検証に従い現行既定値を使用し、読み取り不能の旧ファイルはログに記録して既定値を使用します。初期化後は読み取り器を破棄します。旧ファイルへの書き込み・削除は一切行いません。

### 近接処理パイプライン

#### ゲームプレイカメラの解決

`DesktopCameraResolver` は口の可視性ではなく主にカメラの役割と階層からプレイヤー視点カメラを特定します。口が画面外に出てもUI、RenderTexture、補助カメラが近接判定の原点になることを防ぎます。

- `Canvas`、`UI`、`GUI`、`EventSystem` の階層区分下にあるカメラは除外する。
- `Camera.main` と通常の `HScene/CameraBase` 階層に大きな正の重みを付ける。
- RenderTextureおよび背面・補助カメラは減点する。
- 口のビューポート可視性は同点時の判定にのみ使用する。
- 明確に優れたゲームプレイ候補が現れない限り、現在の有効なカメラを維持する。

#### 女性対象の選択

`FemaleResolver` はHシーン開始時、短いウォームアップ中、キャッシュ対象が無効になった場合にキャラクター階層を検出します。近接モードではカメラ移動に応じて既に検出した対象を再採点します。

複数女性シーンではカメラ背後の対象を除外し、可視の口を優先し、距離にキストリガーと同じ光学・ワールド距離方針を使用します。小さなヒステリシスで対象の急速な往復切替を防ぎます。別対象が有意に近づく場合は新対象への再待機前に現在のプラグイン所有キスを解放します。

これは近接対象の選択のみで、ゲームや外部キスエンジンにキャラクター別キス動作を強制するものではありません。`AlwaysKiss` ではカメラによるパートナー切替ではなくHシーンの主女性（主 `hand` を持つ `lstFemale[0]`）を優先します。

#### 口アンカーの解決

近接判定は舌のTransformではなく安定した顔の口アンカーを使用します。

- 正確な `cf_J_MouthCavity` と `cf_J_MouthBase` アンカーを優先する。
- 既知の顔候補は解決された頭部から頭部ローカル座標で `0.14` 単位以内である必要がある。
- 未知の口らしいTransformを推測しない。
- `o_tang` と `cf_J_Tang_*` は近接アンカーに使用しない。
- 信頼できる口Transformが存在しない場合は決定的な頭部相対フォールバックを使用する。

解決された同一の点をビューポート判定、視線・顔角度、光学・ワールド距離、対象採点に使用します。

#### 距離モデル

既定のトリガー指標は光学距離です。

```text
opticalDistance = cameraDepth × tan(currentFov / 2) / tan(referenceFov / 2)
```

これによりFOV変化が知覚上の近接に反映されます。`UseWorldDistance` が有効な場合、開始・継続はワールド距離と光学距離の有効値のうち小さい方を使用します。

`AlwaysKiss` は空間的な開始・終了範囲を迂回しますが、ゲーム側動作コンテキストの更新、モードフィルター、Finish方針を維持し、安全でない動作または競合するH動作には制御を譲ります。

### ゲーム側キス動作の実行

#### Aibu専用キスモード

`UseAibuKissMode = true` はゲーム標準のAibu口開始・保持フローを使用します。AutoKissは左ボタン押下開始判定を狭い範囲に限定して置換した `HandCtrl.OnCollision()` を呼び出すため、ゲーム自身が口動作、非公開hand状態、専用カメラを初期化します。AutoKissがそのAibuキスを所有する間、主 `HandCtrl` のドラッグ・互換キス経路ではボタン0を押下中として扱います。

ネイティブ開始時の置換は厳密にAutoKiss所有の呼び出しに限定します。保持入力については早期Harmonyトランスパイラが元の左ボタン呼び出しを維持し、所有するHandCtrlだけその真偽値を補強します。後続入力トランスパイラは元の呼び出しを引き続き置換でき、その結果はAutoKissが当該コンテキストを所有しない場合に維持されます。停止、Finish引継ぎ、コンテキスト置換、破棄、または `UseAibuKissMode` 無効化によって保持ゲートを解放し、ゲームの通常終了処理を可能にします。

現在の動作がネイティブ経路から開始され、専用継続ゲートが適用され、ネイティブ動作がまだ有効な場合、AutoKissはMaintainで汎用クリック・DragStart呼び出しを繰り返しません。標準OnCollision/DragActionがこれらの処理を所有します。それ以外の汎用維持処理は変更しません。

`UseAibuKissMode = false` の場合、Aibuは汎用 `AddKiss` / `DragStart` ブリッジを代わりに使います。この選択はAibuの実行経路ではなく空間的所有を制御する `AlwaysKiss` とは独立しています。

#### Finish動作の追跡

`HFlag.finish` はFinish要求後も残留する可能性があるため、Finish動作の継続時間の正本として扱いません。`StandardKissBridge` はFinishエッジ・クリック値、観測した `SetPlay` 遷移、アニメーション状態、Animator遷移、および利用可能な場合のHoushi `rePlay` からFinishシーケンスを追跡します。

選択したFinish方針はキス停止、Finish抑止、キスを維持しながらFinishを許可、またはFinishシーケンスごとに1回のランダム選択を行えます。

### AutoHSetupの開始時自動処理

`HSceneSetupController` はHシーンごとに1回の開始・遷移方針を所有します。`HSceneProc`、`HFlag`、作成された女性、現在アニメーション、全アニメーション・現在使用可能リストの準備を待ちます。開始時の再試行可能な未取得状態は短時間再試行し、永続的な非互換は設定された方針に従いフォールバックします。

具体的なH体位が主要求です。設定されたH場所は希望条件であり、要求されたアニメーションを実行できる最寄りのHポイントに置き換わる場合があります。

#### Hポイントの選択

`HSceneLocationBridge` は対象固有のHポイントソースを使用します。

- **KKS**：ゲームの `GetCloseCategory` フローが生成したライブ `HSceneProc.closeHpointData`。
- **KK**：標準Hポイントprefabの検出。

`InitialHLocationCategory` はLaying/Standing/Wallなどの意味上のHPointMoveカテゴリを解決します。`InitialHLocationNumber` はそのカテゴリに属する物理ポイントの、標準リスト順を維持した0始まりの順序番号です。直接移動は `HSceneProc.ChangeCategory(HPointData, category)` を使用します。

#### 体位遷移と衣服

`HSceneTransitionBridge` は全アニメーションカタログ（`lstAnimInfo`）と現在Hポイントで利用可能なリスト（`lstUseAnimInfo`）をキャッシュします。具体的な開始時体位または遅延Sonyu体位を要求する前に、必要に応じてAutoHSetupが適合Hポイントを準備します。KKSは追加でゲーム標準の `MovePointByChangeAnim` 移動経路にフォールバックできます。

`HSceneAppearanceBridge` は実際の `ChaControl` と対応衣服状態テーブルが利用可能になった後、Hシーンの主女性のみに衣服を適用します。非対応の要求状態は要求以上の最も近い対応状態に、より上位が存在しない場合は最高対応状態に正規化します。空スロットはスキップします。

遅延Aibu → Sonyu遷移は同じ適合ポイント・厳密な体位指定方針を再利用します。

### 設定UIの入力所有

BepInEx Configuration Manager とゲーム自身の `Config` シーンはAutoKissに優先します。`InputUiGate` はこれらのUIを繰り返しのシーン全体走査なしで検出します。任意のConfiguration Managerの公開boolean `DisplayingWindow` getterは検出時に一度 `Func<bool>` にバインドし、通常ポーリングで `PropertyInfo.GetValue` を使用しません。破棄されたインスタンスやバインド失敗は既存の1秒間隔の検出再試行を起動します。いずれかに入るとプラグイン所有のキスを解放し、新規取得・再開を抑止します。ゲームプレイへの復帰時は短い `0.25 s` の猶予を設けます。

H中、`ShowPanelIcon` がtrueの場合は折りたたまれたAutoKissアイコン（右端、通常y=98ピクセル）がホバーまで透明で、展開中は表示されたままです。falseの場合は描画もヒットテストも行いません。`OpenPanelOnFreeH` は入場時に適用します。AutoKissはゲームプレイ開始時に閉じています。AutoHSetupにはゲームプレイ中のパネル、アイコン、ショートカット取得、入力遮断がありません。再入場を含め、H/HProcゲームプレイシェルがなくFreeHがロード済みであることが設定セッション・パネル両方の正本となる入場面です。パネル内部から閉じることができ、`TogglePanelKey` で切替できます。外部設定UIと解除後猶予は実行時ショートカットを抑止し、キー取得を取り消します。それ以外はキー取得が一時的にキーボード入力を所有し、対象画面でパネル切替が優先します。

### 実行時の検出とキャッシュ

Unityのシーン全体検索は通常ポーリングではなく、復旧・検出時の処理です。

- Hシーンコントローラー、`ChaControl`、口・頭部、`HandCtrl`、`HFlag`、`HSceneProc` の参照をキャッシュし、無効化時のみ再バインドする。
- すべてのカメラを繰り返し列挙せず、有効なゲームプレイカメラを保持する。
- 任意プラグインの型検索は検出済み・未検出の型をキャッシュし、アセンブリロードで未検出を無効化する。検出中にアセンブリがロードされた場合は古い未検出結果の登録を避ける。
- フィールド・プロパティ検索は実行時型、名前、メンバー種別、静的・インスタンス範囲ごとにメタデータ（値ではない）をキャッシュする。例外的な検出結果はキャッシュしない。
- コントローラー採点は候補ごとにflagsメンバーを一度読み、該当する2つの加点にHFlag型チェックを再利用する。走査周期は変更しない。
- シーン名・ロード状態の検索は直接SceneManager APIを使用する。アクティブシーン変更は実行時キャッシュ無効化を予約し、追加ロード・アンロードはフロー状態を無条件にリセットせず検出器の再検出を予約する。購読は破棄可能なセッションに所属する。
- 互換性設定項目は一度検出して再利用する。
- 近接サンプルと診断状態は必要時のみ割り当てる。
- 高コストの安全性リフレクションは現在状態が必要とするまで遅延する。

### 製品境界と検証

2つのパネルは異なるウィンドウID、アイコンラベル、既定アンカーを持ちます。各自の入力処理を保持します。同時のネイティブ動作とUI挙動はゲーム内で検証する必要があります。コンパイルリストは明示的です。後述の実機チェックリストを参照してください。

### ネイティブAibu近接再待機
取得済みの自動ネイティブAibu動作が空間条件で終了した場合、次の近接開始前に終了処理後の有効な距離がStartDistanceの外側である必要があり、ゲームによって復元されたカメラ位置からの自動再開始を防ぎます。復元・クールダウンが先に完了し、復元を実行したtickのサンプルは採用しません。手動・汎用・AlwaysKiss開始は既存の方針を維持します。ガードは元のゲームコンテキストと専用モードに属します。

## 実機試験チェックリスト

全4リリースアーカイブをビルド・検証します。ビルド前に `python -m unittest discover -s tests -q` を実行してください。ソース検査は実機試験ではありません。実際のゲーム、プラグインバージョン、設定、観測結果を記録してください。コンパイル結果から実機PASSを推定してはいけません。

### 製品分離と同時使用（KK・KKS）

- 新製品をそれぞれ単独で導入し、当該製品の設定キー、ログ識別、機能だけが存在することを確認する。置換対象の旧DLLを先に削除する。
- 既定値以外を設定したv0.5.0のConfigと、新AutoKiss Configがない状態で更新する。改名セクションをまたぐ存続値、両パネルフラグ、廃止項目がないこと、新規AutoHSetup既定値、旧ファイルがバイト単位で不変であることを確認する。旧値を変更して再起動し、新ファイルが優先されることを確認する。旧ファイルなし、無効値ありの場合も繰り返す。
- 両方導入し、両方がロードされ、独立cfg・マスタースイッチを持ち、ロード排他がないことを確認する。各々独立して有効・無効にする。
- Free H入場時に両パネルを開く。右側のAutoKissアイコンがAutoHSetupの上（通常y=98、y=146ピクセル）にあり、ゲームプレイ中AutoKissはy=98にあることを確認する。ゲームUIとアイコンが重ならず、ウィンドウが重なっても両アイコンにアクセスできることを確認する。クリック・ドラッグ・閉じる操作、ショートカット取得、アイコン非表示を確認し、小画面での挙動と意図しないゲームクリックがないことを検証する。別々のキー割当を試験し、意図的な重複割当を記録する。
- 独立の視覚制御が行われず、SensibleH固有の警告がないことを確認する。SensibleH導入時はその視覚制御が上書きされないことを確認する。他のネイティブ動作の重複は実際の試験が必要である。
- 両製品を有効にし、開始時の場所・体位・衣服、遅延遷移、自動キス、AlwaysKissを確認する。ネイティブ遷移でどちらの製品も停止状態に取り残されないことを確認する。Configuration Managerでの一時停止とシーン退出・再入場を確認する。
- 通常プロセスと非VR挙動を確認し、可能な場合は既知のVR起動除外を検証する。実施できない試験をPASSとしない。

### 近接モード

#### 距離と継続

- `AlwaysKiss = false` で開始条件範囲に入り、設定された開始保持時間の後にのみキスが開始することを確認する。
- `EndDistance` を超えて移動し、設定された終了猶予後にキスが終了することを確認する。
- FOVを変更するカメラMODで試験し、光学距離の挙動が安定することを確認する。
- `UseWorldDistance` を有効にし、開始・継続が意図した指標を使うことを確認する。
- 開始条件を満たしたままH体位を変更し、別途離れて再接近することなくAutoKissが継続・即時再開することを確認する。
- 開始範囲外で体位を変更し、AutoKissが継続を強制しないことを確認する。

#### カメラの安定性

- 選択カメラが `Canvas`/UI階層でなくゲームプレイ・Hシーン階層に属することを確認する。
- 選択したゲームプレイカメラが有効なまま女性の口を画面外に移動し、口が見えなくなっただけで無関係なライブカメラに切り替わらないことを確認する。
- カメラを口に戻し、Hシーン再起動なしで通常の再待機が機能することを確認する。
- カメラMODが実際により強いゲームプレイ `MainCamera` を有効化した場合、AutoKissが切り替えられることを確認する。

#### 口アンカーと複数パートナー対象選択

- 通常キャラクターで、利用可能な場合に `cf_J_MouthCavity` または `cf_J_MouthBase` が解決されることを確認する。
- 舌が変位したキャラクター・頭部MODを試験し、`o_tang` / `cf_J_Tang_*` が近接アンカーとして使用されないことを確認する。
- 診断上のソースが `head-relative fallback` の場合、明らかな誤トリガーなしにアニメーションする頭部に追従することを確認する。
- 女性2人のシーンで順に各口へ明らかに接近し、近接対象がより近い有効対象に追従することを確認する。
- 両方の口の見かけの距離をほぼ等しく保ち、対象選択が急速に往復しないことを確認する。
- 対象切替時は再待機前に現在のAutoKiss所有キスが解放されることを確認する。

### AlwaysKissとFinish動作

- `AutoKissEnabled = true` と `AlwaysKiss = true` にし、有効モードでカメラ近接なしに開始できることを確認する。
- カメラを遠方、キャラクター背後、ビューポート外へ移動し、FOVも大きく変更して、所有キスが有効なままであることを確認する。
- 体位・アニメーションを変更し、キスを維持するか置換されたH動作コンテキストが安全になり次第再取得することを確認する。
- モード別スイッチを無効にし、AlwaysKissがそのモードで動作しないことを確認する。
- 複数女性シーンでAlwaysKissがカメラ駆動の対象切替ではなく、Hシーンの主 `hand` / `lstFemale[0]` パートナーに関連付けられ続けることを確認する。
- `AlwaysKiss = true` の間に `AutoKissEnabled = false` とし、自動キスが停止することを確認する。
- AlwaysKiss所有動作中に既定の `K` ショートカットを押し、AlwaysKissがOFFになって現在のプラグイン所有キスが解放されることを確認する。再度押してAlwaysKissがONになることを確認する。

すべての `FinishDuringAutoKiss` 方針を試験する。

- `AllowFinishAndStopKiss`：Finishが進行しAutoKissが停止し、Finishシーケンスが安全になった後に再取得できる。
- `SuppressFinishAndKeepKiss`：AutoKissの所有を維持し、Finishを阻止する。
- `AllowFinishAndKeepKiss`：AutoKissの所有を不必要に解放せずFinishが進行する。
- `RandomPerFinish`：同じシーケンス中に変動せず、Finishシーケンスごとに1回方針が選択される。

代表的なOLoop、sameW/sameS、inside/outside、通常アニメーションへの復帰経路を確認する。

### AutoHSetupの開始時自動処理の試験

- FreeH退出またはH/HProcロード時（FreeHがまだ有効な場合を含む）にAutoHSetupパネル・アイコン・切替・取得・入力遮断が消えることを確認する。FreeHに戻り、設定された自動開き動作を確認する。開始時動作とカウントダウンが引き続き実行されることを確認する。Configuration Managerは利用可能なままである。

#### 初期場所・体位

- `OverrideInitialHLocation`、`OverrideInitialHPosition`、`AutoTransitionAibuToSonyu` をOFFにし、ゲーム本来の開始場所・モード・体位が変更されないことを確認する。
- `OverrideInitialHLocation` のみを有効にし、場所タイプと `00`-`29` の番号選択欄が独立していることを確認する。
- 複数Hポイントのあるカテゴリで、`00` がその意味カテゴリの標準先頭ポイント、`01` が2番目などを選択することを確認する。
- 範囲外の番号を選択し、ポイントを作り出すのではなく現在・ゲーム既定の場所を変更しないことを確認する。
- 現在マップにないカテゴリを選択し、開始時の一時的な再試行後に正常にフォールバックすることを確認する。
- 特殊・複数パートナーコンテキストが通常の1対1初期場所経路で書き換えられないことを確認する。

- H体位カタログがキャッシュされていない新規導入で、Configuration Managerとゲーム内パネルが体位の検出・キャッシュには一度Hシーンに入る必要があると説明することを確認する。
- 一度Hに入った後ゲームを再起動し、キャッシュした体位名が引き続き利用可能であることを確認する。
- H中に `[+]` / `[-]` マーカーが現在Hポイントの利用可否を反映することを確認する。
- 利用可能なAibu、Houshi、Sonyu体位を順に選択し、各々厳密に要求したアニメーションが初期体位になることを確認する。
- 現在Hポイントでは利用できないが別の場所で利用可能な体位を選択し、厳密なアニメーションを要求する前にAutoHSetupが適合Hポイントへ移動することを確認する。KKSでは明示的準備を完了できない場合に標準 `MovePointByChangeAnim` フォールバックが利用可能であることも検証する。
- 不適合な場所希望と体位希望を同時に有効にし、場所が希望条件として扱われ、**体位が優先**されることを確認する。
- 適合ポイントがない場合、要求体位を使用できないことが確定してからのみ `InitialHPositionFallback` が適用されることを検証する。

#### 初期衣服

- `OverrideInitialFemaleClothes = false` でゲームから渡された衣服状態が維持されることを確認する。
- `Dressed`、`Half 1`、`Half 2`、`Undressed` が9標準スロットすべてに状態0/1/2/3を要求することを検証する。
- `Custom` で個別の `CustomInitialFemale...State` 項目を変更し、`GameDefault` のスロットが変更されないことを確認する。
- 中間状態を持たない衣服で試験し、要求状態が次の対応状態、必要に応じて最高対応状態へ正規化されることを確認する。
- 特殊・複数パートナーコンテキストでは通常1対1用の衣服上書きがスキップされることを確認する。

#### Aibu → Sonyu遷移

- `AutoTransitionAibuToSonyu` を有効にし、初期フローをAibuで終え、カウントダウンが `AibuToSonyuDelaySeconds` を使用し1回だけ遷移することを確認する。
- すべてのカウントダウン様式を検証し、`ShowAibuToSonyuCountdown` の無効化はオーバーレイのみを非表示にし遷移は無効にしないことを確認する。
- カウントダウン中にConfiguration ManagerまたはゲームConfigシーンを開き、タイマーとオーバーレイが同時に一時停止し、UI優先が終了した後に再開することを確認する。
- 遅延終了前に手動でAibuを退出し、そのHシーンの1回限りの遷移がキャンセルされることを確認する。
- HoushiまたはSonyuで開始し、Aibuタイマーが待機状態にならないことを確認する。
- 現在Hポイントでは利用できないが別の場所で利用可能なSonyu対象を選択し、厳密な遷移の前に適合ポイントが準備されることを確認する。希望対象が使用できない場合のみフォールバックが働くことを検証する。
- Aibu専用キスモードとAlwaysKissが有効な場合、AutoKissが遷移前にAibuキス・入力状態を解放し、Sonyuが安定した後に再取得できることを確認する。

### Aibu専用キスモードの試験

- Aibuを有効にし `UseAibuKissMode = true` のままにする。物理的に左マウスボタンを押し続けずにキスを開始し、ゲームの専用Aibuカメラ・口動作が有効なままであることを確認する。
- キス開始と即時終了処理の間で動作が反復しないことを確認する。
- `UseAibuKissMode = true` でも `EnableInAibu = false` がAibuの自動取得を阻止することを確認する。汎用経路（`UseAibuKissMode = false`、`EnableInAibu = true`）は別に試験する。
- `AlwaysKiss = false` で近接継続範囲を離れ、専用保持ゲートが解放されゲームが正常に終了することを確認する。
- `AlwaysKiss = true` でカメラ位置に関係なくAibu専用キスが有効なままであることを確認する。
- Aibu専用キス動作中に `UseAibuKissMode` を切り替え（`ToggleAibuKissModeKey` 経由を含む）、経路切替前に現在の専用キスが解放されることを確認する。
- Finish動作と体位変更を試験し、AutoKissが制御を譲る・停止するたび継続ゲートが解放されることを確認する。
- 既存Aibuアイテムがある場合とない場合で開始する。AutoKiss終了後の復元が保守的で、Finish動作を上書きしないことを確認する。

### 性能とリリース

各製品の単独使用と同時使用で、シーン検出頻度、パネルのメモリ割当、診断を確認します。性能比較では利用可能な基準版と候補版で同じゲーム、マップ、MOD、解像度、Configを比較し、ウォームアップを別に記録します。アイドル、安定シーン、パネル開閉それぞれ最低60秒を取得し、計測手段が利用可能ならプロファイラーCPU時間、GC割当、走査回数を記録します。プロファイラーがない場合は観察した応答性と引っ掛かりだけを記録し、測定性能を推定しません。シーン再入場は同名シーンを退出・再入場し、追加マップを変更し、新規コンテキストの再バインドと各新コンテキストにつき1回の開始処理を検証します。小画面挙動では両パネルをネイティブ解像度とより小さい対応解像度で試験し、アイコンの可視性、スクロール、ドラッグ、閉じる操作、ポインター分離を検証します。新規警告・エラーがないことを確認し、READMEリンクを検証して、入手可能なら実際のスクリーンショットを収集します。

### 重点リリース確認

- 両製品：パネルタイトルは製品名のみ。AutoKissセクション順は設定リファレンスに従う。Advanced OFFでAibu復元・Debug項目が非表示となり、ONでDebugModeに関係なく表示される（診断には引き続きDebugModeが必要）。
- AutoKiss：`Kiss Distance (Camera-to-Mouth)` 見出し、両距離操作がメートルを表示し、同じcfg設定を0.01 mずつ変更し、範囲を守り、パネル再表示後に値を保持することを確認する。
- AutoHSetup：体位選択、遷移・カウントダウン、Configuration Managerのモード表示名と、ID・cfgキーが不変であることを確認する。Free Hへの再入場を2回確認し、新コンテキストごとに開始処理が1回適用されることを確認する。
- 専用Aibu回帰：開始0.20 m、終了0.40 mで終了距離をわずかに超えて離れる。カメラ復元後、F1なしで通常入力が機能し、意図しない再開始がないことを確認する。開始距離外に移動してから接近し、新規開始が許可されることを確認する。大きく離れる場合、クールダウン0、遅延・復元なし、モード・コンテキスト切替、AlwaysKissを確認する。
- SensibleH 1.2.6の有無それぞれで専用開始・保持・終了、通常入力、独立した手動操作を検証する。システムSE ONで自動動作中の通知音反復がなく、無関係な音は聞こえることを確認する。ネイティブ解放警告があれば確認し、ログから音響上の成功を推定しない。
- 4パッケージは `python scripts/verify_release.py` に合格する必要がある。厳密にDLLとLICENSEのみ、DLLビルド出力・SHA-256と一致すること。利用可能な各ゲームで試験し、実施不能の実機試験を明示的に記録する。

## リリースチェックリスト

1. `Plugin.PluginVersion` と三言語すべてのREADMEのバージョンを確認する。アセンブリバージョン・ZIP名はバージョン定数から生成される。
2. `python -m unittest discover -s tests -q` を実行し、4つのRelease対象すべてをビルドし、`python scripts/verify_release.py` を実行する。KKとKKSの実機結果を別々に記録し、実施不能の試験はPASSとしない。
3. ステージされた正確なファイル、パッケージメンバー一覧、DLLメタデータ、ライセンスを確認する。Releaseビルドはデバッグシンボルを省略し、ビルドスクリプトは埋め込まれたソース・参照・プロファイルパスを拒否する。`.dependencies`、ローカル設定、ログ、生成バイナリ、個人的なスクリーンショットをコミットしない。
4. コミット・タグ付け前にGitの識別情報を確認する：`git var GIT_AUTHOR_IDENT`、`git var GIT_COMMITTER_IDENT`、`git log --all --format="%h %an <%ae> %cn <%ce>"`。確認済みの公開別名とアカウント提供のプライバシー保護メールを使用する。注釈付きタグを使う場合はそのメタデータを確認する。新しい安全な識別情報では古いコミットから個人情報は除去されない。公開前に過去の露出を解決し、明示承認なしに共有履歴を書き換えない。
5. 差分をレビューし、承認済みコミットとタグ `v0.6.0` のみを公開する。4つのZIPと `SHA256SUMS.txt` をリリースに添付する。`.git`、依存アセンブリ、非公開ビルド・実行時ログを含む作業ツリーアーカイブはアップロードしない。 変更履歴は独立した変更履歴ファイルではなく、GitのコミットメッセージとGitHub・Codebergのリリースノートに記録する。
