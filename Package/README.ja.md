# B.E.P Fairy Tech Util

Library of Ruina の図書館・接待・戦闘を拡張するMODです。modid は `bep.fairytechutil`、前提MODは Device Of Hermes（Workshop ID `3689874580`）です。

## 導入と旧MODからの切り替え

1. ゲームを終了して `B.E.P Fairy Tech Util.zip` をゲームの `LibraryOfRuina_Data/Mods` に展開します。`Mods/B.E.P Fairy Tech Util/StageModInfo.xml` が見える配置です。
2. MOD使用モードで起動し、Device Of Hermes と B.E.P Fairy Tech Util を有効にし、読み込み順の先頭を Device Of Hermes にします。統合版を参照するコンテンツMODはその後ろに置きます。旧版の Ex Menu、戦闘構成保存、Keyword Set、Library Shop、ページ追記、Inscribed Receptions、Raid Battle、Reception List、模擬戦 / Floor Sparring はMOD一覧で無効にします。各機能にコンテンツを提供するMODは引き続き有効にできます。
3. 既存の図書館をロードします。初回は全機能が有効です。図書館で **N** または書庫の下の **…** を選び、**使用機能設定** を開きます。チェックの変更は保存され、次にゲームを起動したときに適用されます。Base と ExtraMenu は常時有効です。

ページ合成連戦を有効にするとページ追記も有効になります。ページ追記を無効にすると連戦も無効になります。利用中のコンテンツMODが必要とする追加キーワード・ダイス・手札などは有効にしてください。

## 模擬戦

図書館で **N → 模擬戦** を開き、対戦相手の階を選びます。接待準備で自分が使う階と司書を選び、**開幕** を押します。同じ階同士でも対戦できます。相手は階を選んだ時点の編成を使います。招待用の本を消費せず、報酬や接待のクリア回数も増えません。

- **ページ追記・合成** が有効なら、合成バトルページ、合成コアページ、拡張帰属を反映します。
- **ショップ** が有効なら、敵味方ともに装備中のアクセサリページが機能します。装備は図書館で変更してください。模擬戦の準備中は閲覧専用です。
- **エクスポート** で階を選ぶと、必要なMODと機能が表示されます。ファイル（`*.lorformation.xml`）と、保存時にクリップボードへコピーされた一覧を共有してください。受け取った側は必要なMODと機能を有効にして再起動し、**インポート** でファイルを開きます。相手のレシピと装備は模擬戦専用で、所持品には追加されません。

相手AIは手札操作の効果を確認するため、ローカルのゲームから試行用のUnityプレイヤーを作成します。キャッシュは `%LOCALAPPDATA%\BEPFTU.SimulationBattle\Runtime`、ログは `%TEMP%\BEPFTU.SimulationBattle\Sessions` に置きます。試行が時間内に完了しない場合は通常のページ評価で対戦を続けます。

## 保存先と移行

Windows の標準保存先は `%USERPROFILE%/AppData/LocalLow/Project Moon/LibraryOfRuina/B.E.P Fairy Tech Util/` です。ゲーム本体のセーブには図書館・スロットと機能データを結び付ける識別子が残ります。

| フォルダ | 内容と移行元 |
| --- | --- |
| `Base` | 次回起動時の機能選択 `Features.xml` と旧フォルダの移行完了記録 |
| `BattleFormation` | 旧版がゲームセーブに埋め込んだ戦闘構成を、ロード時にスロット・図書館ごとのXMLへ移行 |
| `PageAppend` | 旧 `PageAppend` の合成ページ、コアページ、リビジョン、バックアップ。連戦の最高記録は従来の PlayerPrefs から移行 |
| `Raid` | 旧 `BEPRaidBattle` の図書館別進行記録 |
| `Shop` | 旧 `BEPLibraryShop` のショップ状態とリビジョン |
| `Story` | 独自ストーリーラインのクリア回数と入口の解放状態。ゲームのセーブ時に `slot-<番号>/<リビジョン>.xml` を作成 |

旧フォルダの移行は該当機能の初回有効化時に行います。元ファイルを保持し、移行先に同名のファイルがあればそちらを優先します。既存の合成ページ・ショップ装備品・接待のIDを維持しています。

## 機能DLLとXML

配布フォルダの `BEPFTU.Base/Features.xml` が設定画面の一覧です。`id`、`dll`、日本語・英語の表示名、`required`、`requires` を設定できます。ユーザーごとの選択はセーブ側の `Base/Features.xml` に記録します。配布時の一覧と独立しているため、MODを更新しても選択が引き継がれます。

| DLL（先頭は `BEPFTU.`） | 担当 |
| --- | --- |
| `Base` / `ExtraMenu` | Hermesによる起動、機能登録・設定・保存先の管理 / 拡張メニュー |
| `ExtraManual` / `ExtraHand` | F1 のMODマニュアル / XMLで定義する追加手札 |
| `BattleFormation` / `UI` | 戦闘構成の保存・復元 / 共通のページ表示補助 |
| `CustomReceptionLine` / `ReceptionList` | ストーリーラインの切り替え / 接待一覧 |
| `ExtraDice` / `ExtraKeyword` | 追加ダイス / 追憶・進化などの追加キーワード |
| `FixKeywordDesc` | キーワード説明修正。バトルページのキーワード説明を1列4件ずつ表示し、5件目から2列目、9件目から3列目に並べます。 |
| `PageAppend` / `PageAppendReception` | ページ追記・コアページ合成 / 合成ページを使う敵との連戦 |
| `Raid` / `Shop` | レイド接待 / ショップ・装備品 |
| `SimulationBattle` | 司書同士の模擬戦と編成の共有 |

Base は `Assemblies/HermesAssemblies`、各機能は `Features/<id>/<dll>` に配置します。Hermes が Base を起動すると、Base が有効な機能をゲームのスクリプト登録処理へ渡します。外部MODの開発時は使用する機能の `BEPFTU.*.dll` を直接参照し、ゲーム側でもその機能を有効にしてください。例えば `BEPKeywordSet.Keyword_Utilities` の宣言元は `BEPFTU.ExtraKeyword.dll` です。旧MODを参照していた外部DLLは、参照先を更新して再ビルドします。

B.E.P Fairy Tech は次の2本を直接参照します。実行時は「追加キーワード」「追加手札」「カスタム接待ストーリーライン」を有効にしてください。

- `Features/ExtraKeyword/BEPFTU.ExtraKeyword.dll`
- `Features/ExtraHand/BEPFTU.ExtraHand.dll`

### コンテンツMODのXML配置

各ファイルをコンテンツMODのルートから次の位置に置きます。

| 内容 | 相対パス |
| --- | --- |
| メニューボタン | `BEPFTU.ExtraMenu/Buttons.xml` |
| 追加マニュアル | `BEPFTU.ExtraManual/Manual.xml` |
| 追加手札の定義 | `BEPFTU.ExtraHand/ExtendedHands.xml` |
| 敵の合成ページ・帰属 | `BEPFTU.PageAppend/Pages.xml`、`BEPFTU.PageAppend/EnemyAttributions.xml` |
| 接待ごとの合成ページの使用制限 | `BEPFTU.PageAppend/StageRules.xml` |
| レイド | `BEPFTU.Raid/Raids.xml` |
| 商品・装備品 | `BEPFTU.Shop/Products.xml`、`BEPFTU.Shop/Accessories.xml` |
| 独自接待 | `BEPFTU.CustomReceptionLine/StoryLines.xml` |

統合版に同梱するメニュー・マニュアルは、それぞれ `BEPFTU.ExtraMenu/<機能ID>/Buttons.xml` と `BEPFTU.ExtraManual/<機能ID>/Manual.xml` に分けて、有効な機能の分だけ読み込みます。画像は提供MODのルートからの相対パスで指定します。ゲーム本体のステージ・カード定義と、Hermesが読む設定はそれぞれの標準位置を使います。

例えば、強化赤い霧のように指定接待で合成・禁書コアページの出撃を制限するには、`BEPFTU.PageAppend/StageRules.xml` に次のように記述します。`id` は提供MOD内の接待番号です。

```xml
<StageRules version="1">
  <Stage id="1" allowFusedKey="false" allowForbiddenKey="false" />
</StageRules>
```

## XMLで独自接待ストーリーラインを作る

接待を提供するMODに `BEPFTU.CustomReceptionLine/StoryLines.xml` を置きます。`Button` で入口を置く章・座標・大きさを、`Node` と `Stage` で接待の並びを指定できます。入口から独自マップへ切り替え、同じ位置の戻るボタンで本編マップへ戻れます。XMLでは既存の接待IDを参照します。

B.E.P Fairy Tech の7接待を記述した [XML例](Examples/CustomReceptionLine/StoryLines.xml) と [書式ガイド](Examples/CustomReceptionLine/README.ja.md) を同梱しています。配布版ではどちらも `Examples/CustomReceptionLine/` にあります。移行済みのFairy Tech本体もこのXMLを使用します。独自ラインのクリア記録はこの版から新規に始まります。通常接待を条件に指定した場合は、その接待のゲーム内クリア記録を参照します。
