# 設定リファレンス

導入と日常の使用方法は [README](README.ja.md) を参照してください。このリファレンスの参照は任意です。すべての項目には Configuration Manager 上で説明が表示されます。

独立した設定ファイル：

- AutoKiss: `com.autokiss.kk.standalone.cfg` / `com.autokiss.kks.standalone.cfg`
- AutoHSetup: `com.autohsetup.kk.cfg` / `com.autohsetup.kks.cfg`

両製品を同時に読み込むことができ、Configは共有しません。このリファレンスの既定値は新規・欠落項目に適用され、既存Configの保存値が優先されます。AutoHSetupは新規導入時に既定値を使用し、v0.5.0の設定を取り込みません。新しいAutoKissのConfigが存在しない場合、対応するv0.5.0のファイル（`com.autokiss.kk.cfg` または `com.autokiss.kks.cfg`）から存続する設定を一度だけ取り込みます。新しいファイルが既に存在する場合は、その全体が優先されます。移行処理は、名称変更されたセクションも含め、旧セクションとキーで照合します。旧 `ShowPreHSettingsPanel` は新しい `OpenPanelOnFreeH` と `ShowPanelIcon` の両方を制御します。`TogglePanelKey` は新規項目のため既定値を使用します。廃止済みの設定とAutoHSetupの設定は取り込みません。旧値が欠落または無効な場合は現行の既定値を使用します（範囲外の値には通常のBepInEx検証が適用されます）。旧ファイルが読み取れない場合はログに記録して新規既定値を使用します。旧ファイルへの書き込み・削除は行いません。更新後は設定を確認してください。共通の一般設定は Enabled、OpenPanelOnFreeH、ShowPanelIcon、TogglePanelKey です。DebugModeとデバッグ設定はAutoKiss専用です。AutoKissEnabled、AlwaysKiss、UseAibuKissMode およびその他すべてのキス固有設定はAutoKiss専用です。開始時の設定はAutoHSetup専用です。いずれも首・目・眉・まばたきの状態を独立制御しません。

## セクション順序

両製品とも `Enabled` をセクション01の直上に見出しなしで表示します（cfg項目は `01 - General` のまま）。セクションは表示順で登録されます。後述の4つのAibu復元設定と2つのAibu実行モード設定は Configuration Manager の Advanced settings が必要です。ショートカットには Keyboard shortcuts の表示も必要です。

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

| 設定 | 既定値 | 説明 |
| --- | ---: | --- |
| `Enabled` | `true` | マスタースイッチ。無効にするとプラグインが所有する状態を解放します。 |
| `AutoKissEnabled` | `true` | プラグインのロード状態を維持したまま自動キスを有効にします。 |
| `AlwaysKiss` | `false` | `AutoKissEnabled` も有効な場合、有効なHモードで自動キスの所有を維持し、カメラ・近接による開始・終了条件を省略します。Aibu専用モードは `UseAibuKissMode` で別途制御します。 |
| `UseAibuKissMode` | `true` | ゲーム専用Aibuキスモード（専用カメラとネイティブ口動作の保持を含む）を使用します。無効時はAibuが汎用AutoKissトリガー経路を選択し、専用カメラに入らず動作します。詳細設定（ゲーム内パネル非表示）。 |
| `OpenPanelOnFreeH` | `true` | Free Hに入る際にパネルを開きます。AutoKissはゲームプレイ開始時に閉じており、AutoHSetupはゲームプレイ中利用できません。 |
| `ShowPanelIcon` | `true` | パネルアイコンを表示します。無効時は元の反応領域でも入力を受け付けません。 |
| `DebugMode` | `false` | AutoKiss専用：診断ツールを有効にします。Advanced settingsの表示はDebugModeと独立しています。 |

`AlwaysKiss = false` の場合は通常の近接ステートマシンを使用します。`AlwaysKiss = true` の場合、カメラ位置、ビューポート、角度、距離、`EnterHoldSeconds`、`ExitGraceSeconds`、近接条件に基づく体位変更判定はAutoKissの所有状態を制御しません。モードフィルター、Finish動作方針、ゲーム動作の安全確認、競合するH動作の条件は引き続き適用されます。Aibuでは、`UseAibuKissMode` がゲーム専用モードの開始・維持と汎用トリガー経路のどちらを使用するかを独立して決定します。

複数パートナーのシーンでは、`AlwaysKiss` はカメラ距離に応じて論理対象を切り替えず、Hシーンの主対象 `hand` / `lstFemale[0]` を維持します。

## 02 - Modes (AutoKiss専用)

| 設定 | 既定値 |
| --- | ---: |
| `EnableInAibu` | `true` |
| `EnableInHoushi` | `false` |
| `EnableInSonyu` | `true` |

Aibuは既定で有効です。`UseAibuKissMode = true` と `AlwaysKiss = true` を併用すると、専用カメラ・入力状態が継続する場合があります。通常のHシーン操作ができない場合、`F1` で Configuration Manager を開くか、`ToggleAlwaysKissKey`（既定 `K`）で `AlwaysKiss` を無効にしてください。

## 02 - H scene setup (AutoHSetup専用)

| 設定 | 既定値 | 説明 |
| --- | ---: | --- |
| `OverrideInitialHLocation` | `true` | `InitialHLocationCategory` と `InitialHLocationNumber` を併用して希望の開始Hポイントを選びます。不適合の場合は具体的な体位指定が優先します。 |
| `InitialHLocationCategory` | `Laying` | Laying、Standing、Wallなど、希望する意味上のHポイントカテゴリ。 |
| `InitialHLocationNumber` | `00` | 希望の2桁のHPointMoveポイント番号（`00`〜`29`）。`InitialHLocationCategory` 内の物理Hポイントの、ゲーム標準リスト順による0始まりの順序番号です。 |
| `OverrideInitialHPosition` | `false` | 具体的な初期Aibu/Houshi/Sonyu体位を選択します。AutoHSetupはまず有効なHポイントデータから最寄りの適合ポイントを探します。KKSでは標準 `MovePointByChangeAnim` も追加フォールバックとして維持します。 |
| `InitialHPosition` | `game-default` | 表示名は `Game Default`。インストール済みAibu、Houshi、Sonyu体位の動的選択。具体値は安定した `mode:id` キーで保存します。 |
| `InitialHPositionFallback` | `GameDefault` | 現在のマップに指定体位を実行可能な適合Hポイントがない場合のみ使用します。 |
| `OverrideInitialFemaleClothes` | `true` | キャラクターカード・コーディネートを変更せず、主女性キャラクターの初期衣服状態を上書きします。 |
| `InitialFemaleClothesPreset` | `Half 1` | `Game Default`、`Dressed`（State 0）、`Half 1`（State 1）、`Half 2`（State 2）、`Undressed`（State 3）、または `Custom`。 |
| `CustomInitialFemaleTopState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemaleBottomState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemaleBraState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemaleShortsState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemaleGlovesState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemalePantyhoseState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemaleSocksState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemaleIndoorShoesState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `CustomInitialFemaleOutdoorShoesState` | `GameDefault` | プリセットが `Custom` の場合のみ使用します。 |
| `AutoTransitionAibuToSonyu` | `true` | 確定した初期モードがAibuであれば、設定遅延後にSonyuへの遷移を1回要求します。 |
| `AibuToSonyuDelaySeconds` | `10.0` | 1回限りのAibu → Sonyu遷移までの遅延。設定UIが入力を所有する間はタイマーが一時停止します。 |
| `SonyuTargetPositionId` | `-2` | 表示名は `Missionary / 正常位 (Auto)`。希望Sonyu体位（Configuration Managerでは `Sonyu (Insert) target position`）。KKSは標準のアニメーション駆動ポイント移動を使用でき、KKは明示的な適合ポイント移動を使用します。 |
| `SonyuPositionFallback` | `FirstAvailableSonyu` | 現在のマップに希望Sonyu体位を実行可能な適合Hポイントがない場合のみ使用します。 |
| `ShowAibuToSonyuCountdown` | `true` | Aibu → Sonyuタイマーが動作中に利用者向けのカウントダウンを表示します。 |
| `AibuToSonyuCountdownStyle` | `ProgressBarAndSeconds` | `Seconds`、`ProgressBar`、または `ProgressBarAndSeconds` を表示します。 |

AutoHSetupはAutoKissから独立しています。具体的な初期体位を指定した場合、**体位が主要求であり、場所は希望条件です**。AutoHSetupは指定アニメーションを要求する前に、最も近い適合Hポイントを準備します。KKSではゲーム標準の `MovePointByChangeAnim` による移動経路も利用できます。体位フォールバック設定は、指定体位を解決または使用できない場合にのみ適用されます。

`InitialHLocationCategory` はLaying/Standing/Wallなどの意味上のHPointMoveカテゴリです。`InitialHLocationNumber` は別のカテゴリIDではなく、選択した意味カテゴリに含まれる物理Hポイントの、ゲーム標準のリスト順に従う0始まりの順序番号です。

`InitialHPosition` はインストール済みゲームからAibu、Houshi、Sonyuのアニメーションを検出し、IDと名前のカタログをキャッシュします。新規導入では一度Hシーンに入るまでカタログが利用できません。空の間は Configuration Manager とゲーム内パネルにその要件が表示されます。`[+]`/`[-]` マーカーは一時的なもので、現在のHポイントでの利用可否を示します。

開始時の衣服設定はゲーム標準の9スロット（Top、Bottom、Bra、Shorts、Gloves、Pantyhose、Socks、室内靴、屋外靴）を使用します。一律プリセットはすべてのスロットに同一の生の状態値を要求します。`Custom` は `CustomInitialFemale...State` 項目を有効にします。上書きはHシーンの `ChaControl` が完全に作成され、`dictStateType` が利用可能になった後に適用します。非対応の要求状態は、要求以上の対応状態のうち最小のものに正規化し、より上位の状態がなければそのアイテムの最高対応状態に正規化します。空スロットは変更しません。

`SonyuTargetPositionId` は遅延Aibu → Sonyu遷移時にも同じ適合ポイント・厳密な体位指定方針を使用します。`SonyuPositionFallback` は希望対象を使用できない場合にのみ適用されます。

自動モード変更の予定を利用者が把握できるよう、カウントダウンオーバーレイは既定で有効です。コントローラーの実際の残り時間を読み取ります。Configuration Manager またはゲームのConfigシーンに入力優先権がある場合は、タイマーとオーバーレイが同時に一時停止して `PAUSED` を表示します。

## 03 - Finish actions (AutoKiss専用)

| 設定 | 既定値 | 説明 |
| --- | ---: | --- |
| `FinishDuringAutoKiss` | `AllowFinishAndStopKiss` | Finish動作とAutoKissが所有するキスの相互作用を選択します。 |
| `FinishRequestConfirmSeconds` | `1.00` | 未確認のFinish開始エッジを保留する最大時間。 |
| `FinishReturnStableSeconds` | `0.20` | Finishゲート解放前に必要なFinish後の安定期間。 |

`FinishDuringAutoKiss` の値：

| 値 | 動作 |
| --- | --- |
| `AllowFinishAndStopKiss` | AutoKissを停止し、Finish動作を許可します。 |
| `SuppressFinishAndKeepKiss` | AutoKissを維持し、Finish遷移を阻止します。 |
| `AllowFinishAndKeepKiss` | AutoKissを動作中のまま維持し、Finish動作を許可します。 |
| `RandomPerFinish` | Finishシーケンスごとに前述3方針の1つを1回選択します。 |

## 04 - Distance (AutoKiss専用)

| 設定 | 既定値 | 説明 |
| --- | ---: | --- |
| `UseWorldDistance` | `false` | トリガー判定にワールド空間距離を含めます。 |
| `StartDistance` | `0.20` | キスを開始できる最大距離。 |
| `EndDistance` | `0.40` | 動作中のキスの判定に使用する距離閾値。 |
| `ReferenceFov` | `60` | 光学距離の基準垂直FOV。 |

`UseWorldDistance = false` の場合、AutoKissは光学距離を使用します。有効にすると、開始・継続の判定にワールド距離と光学距離の有効値のうち小さい方を使用します。

## 05 - Detection (AutoKiss専用)

| 設定 | 既定値 | 説明 |
| --- | ---: | --- |
| `MinimumCameraDepth` | `0.08` | 口の対象に要求されるゲームプレイカメラ前方の最小深度。 |
| `EnterHoldSeconds` | `0.25` | キス開始前にすべての近接開始条件が真であり続ける必要がある時間。 |
| `ExitGraceSeconds` | `0.15` | 継続条件が失敗してからキスを終了するまでの猶予期間。 |
| `CooldownSeconds` | `0.35` | 停止・失敗後、通常の開始検出を再開するまでの終了処理遅延。 |
| `ContinueAcrossPositionChanges` | `true` | 体位変更後も口が開始条件範囲を満たす場合、AutoKissを維持または直ちに復元します。 |
| `ViewportMarginX` | `0.15` | 開始ビューポートの左右各端から除外する水平割合。 |
| `ViewportMarginY` | `0.08` | 開始ビューポートの上下各端から除外する垂直割合。 |
| `ActiveViewportOverscanX` | `0.20` | プラグイン所有のキス動作中に許容する水平方向の画面外範囲。 |
| `ActiveViewportOverscanY` | `0.25` | プラグイン所有のキス動作中に許容する垂直方向の画面外範囲。 |
| `EnterLookAngle` | `25` | 開始時のカメラから口への最大角度（度）。 |
| `EnterFaceAngle` | `55` | 開始時の顔正面からの最大角度（度）。 |
| `ExitLookAngle` | `45` | キス中のカメラから口への角度限界（度）。 |
| `ExitFaceAngle` | `85` | キス中の顔正面からの角度限界（度）。 |

専用Aibuモードから近接条件で終了した後は、終了処理が済んでから一度StartDistanceの外側へ移動し、再接近してください。これにより復元されたカメラ位置からの即時再開始を防止します。これらは近接モード用の設定です。`AlwaysKiss` が有効な間は空間的な開始・終了判定を省略しますが、`CooldownSeconds` は終了処理・失敗後の即時再開始ループを引き続き防止します。

## 06 - Shortcuts (AutoKiss) / 03 - Shortcuts (AutoHSetup)

`ToggleAlwaysKissKey` の既定値は `K` です。他のすべてのショートカットの既定値は `Not Set` です。

| 設定 | 利用可否 |
| --- | --- |
| `ToggleAutoKissKey` | 通常設定、既定値 `Not Set` |
| `ToggleAlwaysKissKey` | 通常設定、既定値 `K` |
| `ToggleAibuKissModeKey` | 詳細設定、既定値 `Not Set`、ゲーム内パネルには表示しません。 |
| `TogglePanelKey` | 通常設定、既定値 `Not Set` |

AutoHSetupのアイコンとパネルは、ゲームプレイ用シェルが存在しない、読み込み済みのFree Hに入るたびに利用可能です。それ以外ではAutoHSetupの開閉・キー取得・入力遮断は無効です。両アイコンは右側（AutoHSetupはAutoKissの下）にあり、通常はそれぞれy=98、y=146ピクセルに配置され、画面範囲内に制限されます。ウィンドウが重なってもアイコン列を空けます。AutoKissパネルには通常の3ショートカット（パネル、AutoKiss、AlwaysKiss）が表示されます。Aibuモードの詳細ショートカットは Configuration Manager でのみ設定できます。AutoHSetupはTogglePanelKeyのみを表示します。パネルが利用可能な場合はパネルキーが他のショートカットに優先します。AutoKissは1フレームにつき適格なショートカット動作を最大1つだけ実行し、順序はパネル、デバッグオーバーレイ、AutoKiss切替、AlwaysKiss切替、Aibuモード切替、デバッグ対象切替、デバッグ手動動作です。AutoKiss内で異なるキーを同時に押した場合も同様です。独立した2プラグインはショートカット割当を調整しないため、異なるキーを使用してください。外部設定UIと解除後の猶予期間は実行時ショートカットを抑止し、キー取得を取り消します。アイコンを非表示にしていてもCloseボタンを使用できます。アイコンとショートカットの両方が無効の場合は Configuration Manager で再設定してください。ショートカット値をクリックし、必要に応じCtrl/Alt/Shiftを押しながら希望キーを押してください。Escで取り消し、Backspace/Deleteで `Not Set` に解除します。**Reset** は既定値（`ToggleAlwaysKissKey` は `K`、他の3つは `Not Set`）に戻します。

## 07 - Aibu (AutoKiss専用; 詳細設定)

| 設定 | 既定値 | 説明 |
| --- | ---: | --- |
| `RestoreAibuContext` | `true` | プラグイン所有のキスの後に、以前のAibuアイテムを取得・復元します。 |
| `RestartAibuItem` | `true` | ゲームメソッドが利用可能な場合に取得済みAibuアイテムを再開します。 |
| `BlockExistingMouthAction` | `true` | 既に選択された口動作に重ねてAutoKissが開始することを防ぎます。 |
| `RestoreDelaySeconds` | `0.12` | 取得済みAibuアイテムを復元するまでの遅延。 |

`UseAibuKissMode = true`（既定）では、AutoKissはゲーム標準の `HandCtrl.OnCollision()` の口への経路に入り、実際の口クリックと同じようにゲーム自身が `action`、`ctrl=drag`、`isKiss` と専用カメラを初期化します。その後AutoKissは所有中に限り、主HandCtrlのドラッグ動作内でのみ左ボタン0を押下中と報告します。`UseAibuKissMode = false` では専用の口への経路には入らず、他のHモードで使用する汎用 `AddKiss` / `DragStart` トリガーを使用します。専用モードの自動終了時は、実際の左入力が押下されていなければ、同じ生存中のネイティブドラッグをゲーム固有の解放経路で解放します。取得した状態の復元はネイティブ解放後にのみ行います。他の入力と他の `HandCtrl` インスタンスは変更しません。任意のプロバイダーの開始調停は、所有している同じネイティブ動作に限定します。

`UseAibuKissMode` は `07 - Aibu` ではなく `01 - General` にあります。`02 - Modes` の `EnableInAibu` はAibuにおける自動取得を許可するか独立して決定します。`07 - Aibu` の4つの復元設定はキーと既定値を維持しており、すべてAdvanced settingsです。この設定は `AlwaysKiss` から独立しています。`AlwaysKiss` は空間的な開始・終了の所有状態を制御し、`UseAibuKissMode` はAibu固有のゲーム側実装を選択します。復元経路は保守的であり、同じHシーンコンテキストが有効な場合にのみ取得済みアイテムを復元します。

## 08 - Debug (AutoKiss専用)

このセクションの全項目はAdvanced settingsであり、`DebugMode` に関係なく Configuration Manager でAdvanced settingsを有効にすると表示されます。DebugModeは引き続き診断ツールの実行を制御します。AutoHSetupにはDebugModeもデバッグセクションもありません。通常の動作・失敗ログと固定0.75秒のシーン走査間隔を維持します。

| 設定 | 既定値 | 説明 |
| --- | ---: | --- |
| `ToggleOverlayKey` | `Not Set` | 診断オーバーレイを切り替えます。 |
| `CycleTargetKey` | `Not Set` | 診断用に選択された女性対象を順に切り替えます。 |
| `ManualKissKey` | `Not Set` | 試験用にキスエンジンを手動で開始・停止します。 |
| `Overlay` | `true` | Debug Mode有効時に診断オーバーレイを表示します。 |
| `LogSamples` | `true` | 診断概要をBepInExログに出力します（AutoKissでは定期的）。 |
| `LogIntervalSeconds` | `1.0` | 診断ログ間隔。 |
| `SceneScanIntervalSeconds` | `0.75` | キャッシュしたHシーンコンテキストの検証間隔。 |
| `CameraRescanIntervalSeconds` | `0.35` | ゲームプレイカメラの再解決が必要かを確認する間隔。 |
| `ActionBridgeRescanSeconds` | `0.50` | キャッシュした `HandCtrl`/`HFlag` 動作コンテキストの検証間隔。 |
| `CompatibilityScanSeconds` | `0.75` | 任意プラグインの実行時状態を読み取る間隔。 |
| `PlayerMouthOffsetX` | `0.00` | 仮想プレイヤーの口のカメラ相対水平オフセット（メートル）。 |
| `PlayerMouthOffsetY` | `-0.10` | 仮想プレイヤーの口のカメラ相対垂直オフセット（メートル）。 |
| `PlayerMouthOffsetZ` | `0.02` | 仮想プレイヤーの口のカメラ相対前方オフセット（メートル）。 |

### Hシーン中の設定編集

BepInEx Configuration Manager とゲーム自身の `Config` シーンはAutoKissより入力優先権を持ちます。いずれかの設定UIに入ると現在AutoKissが所有するキスを解放し、新規自動開始・再開を抑止し、UIを閉じた後の短い `0.25 s` の移行猶予期間も抑止を維持します。

ゲーム内AutoKissパネルは意図的に異なる設計です。H中に開く・操作するだけでは動作中のAutoKissを解放せず、自動取得も抑止**しません**。パネルは自身のポインター入力を消費し、ゲームへのクリック貫通を減らします。AutoHSetupのパネルはFree H入場画面でのみ利用できます。H中は外部設定UIに入力優先権がある間、開始時の自動処理とカウントダウンを一時停止します。

## パネルのラベル

AutoKissは `Kiss Distance (Camera-to-Mouth)` パネルセクションに `StartDistance` と `EndDistance` を表示します。ボタンは Configuration Manager と同じ設定値を1クリックにつき0.01 mずつ、既存の設定範囲（0.01–3.00 m、0.01–5.00 m）内で調整します。EndDistanceはStartDistanceより大きくしてください。AutoKissパネルでは `AutoKissEnabled` を `AutoKiss`、`AlwaysKiss` を `Always Kiss` と表示します。両パネルは利用者向けモードラベルに Aibu (Tease)、Houshi (Serv)、Sonyu (Insert) を使用し、キー、列挙値、カタログIDは変更しません。
