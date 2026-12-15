// Public XML authoring reference. Keep section IDs in sync across languages.
window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["xml-ja"] = [
  {
    id: "xml-layout",
    title: "設定ファイルの配置",
    html: `
<p>自作MODの <code>StageModInfo.xml</code> と同じ階層に、使う機能のフォルダを作ります。例えば既存のページをショップに並べる場合は、<code>BEPFTU.Shop/Products.xml</code> を追加します。Util本体の設定はそのままで使えます。</p>
<p>このガイドの <code>example.mod</code> は自作MODの <code>StageModInfo.xml</code> にある <code>Workshop/ID</code> に、<code>other.mod</code> は参照先のMODのIDに置き換えます。<code>@origin</code> はゲーム本編を指す固定の値です。配布版の <code>Examples/</code> 以下のファイルは自動登録されません。使う例だけを下記の配置に合わせて自作MODに取り込んでください。</p>
<table>
<thead><tr><th scope="col">ファイル（MOD直下から）</th><th scope="col">追加するもの</th></tr></thead>
<tbody>
<tr><td><code>BEPFTU.ExtraMenu/Buttons.xml</code></td><td>拡張メニューのボタン</td></tr>
<tr><td><code>BEPFTU.ExtraManual/Manual.xml</code></td><td>F1マニュアルのカテゴリとページ</td></tr>
<tr><td><code>BEPFTU.ExtraHand/ExtendedHands.xml</code></td><td>追加手札の種類</td></tr>
<tr><td><code>BEPFTU.ExtraKeyword/ExtraKeywords.xml</code></td><td><a href="#xml-keywords">バトルページのキーワード定義と操作キー</a></td></tr>
<tr><td><code>BEPFTU.ExtraDice/ExtraDice.xml</code></td><td><a href="#xml-dice">特殊ダイスの種類・色・演出・効果</a></td></tr>
<tr><td>バトルページXML（例 <code>Data/CardInfo.xml</code>）</td><td><a href="#xml-hands">手札の指定</a>、<a href="#xml-keywords">追加キーワードと対群</a>、<a href="#xml-dice">ダイス属性とコイン</a>、<a href="#xml-animation">攻撃演出</a></td></tr>
<tr><td>敵デッキXML（例 <code>Data/Deck.xml</code>）</td><td><a href="#xml-pages">追記ページの採用</a>、<a href="#xml-accessories">装備品の指定</a></td></tr>
<tr><td><code>BEPFTU.CustomReceptionLine/StoryLines.xml</code></td><td>章の切り替えボタンと独自接待マップ</td></tr>
<tr><td>接待定義XML（例 <code>Data/StageInfo.xml</code>）</td><td><a href="#xml-reception-list">「招待一覧」から接待を隠す</a></td></tr>
<tr><td><code>BEPFTU.PageAppend/Pages.xml</code></td><td>敵用の追記ページ</td></tr>
<tr><td><code>BEPFTU.PageAppend/EnemyAttributions.xml</code></td><td>敵ユニットへのパッシブ帰属</td></tr>
<tr><td><code>BEPFTU.PageAppend/StageRules.xml</code></td><td>接待ごとの出撃制限</td></tr>
<tr><td><code>BEPFTU.Raid/Raids.xml</code></td><td>レイド一覧の接待と報酬ルール</td></tr>
<tr><td><code>BEPFTU.Shop/Products.xml</code></td><td><a href="#xml-products">商品・価格・購入条件・戦闘表象の販売</a></td></tr>
<tr><td><code>BEPFTU.CustomBattleSymbol/Symbols.xml</code></td><td><a href="#xml-symbols">カスタム戦闘表象の外見・能力値・効果・接待報酬</a></td></tr>
<tr><td><code>BEPFTU.Shop/Accessories.xml</code></td><td>装備品と効果スクリプト</td></tr>
</tbody>
</table>
<h3>ゲームの既存ファイルを拡張する</h3>
<p>バトルページ、敵デッキ、接待のファイル名はMODによって異なります。自作MODの <code>StageModInfo.xml</code> で <code>InvitationFile</code> を開き、バトルページは <code>CardInfo/Path</code>、敵デッキは <code>Deck/Path</code>、接待は <code>Stage/Path</code> が指すファイルを編集してください。旧版の単体MOD用の設定は表の場所に移します。</p>
<p>バトルページは <code>/DiceCardXmlRoot/Card</code> の <code>ID</code> で照合します。追加手札・追加キーワード・追加ダイスは同じファイルに同じIDが複数あると先頭の定義を読みます。新しい設定は元の <code>Card</code> にまとめ、<code>BehaviourList</code> のダイスは登録時の順番を保ってください。</p>
<h3>ゲームで読み込む</h3>
<p>Device Of Hermes、B.E.P Fairy Tech Util（<code>bep.fairytechutil</code>）、コンテンツMODの順に有効化します。図書館で <kbd>N</kbd> →「使用機能設定」を開き、利用する機能を選んでゲームを再起動します。綴りと大文字小文字を保ち、例のID・画像・スクリプトは自分のMODに実在するものに置き換えてください。</p>
`
  },
  {
    id: "xml-features",
    title: "機能一覧と保存先",
    html: `
<p>自作MODを配布するときは、使う機能のXMLを同梱し、プレイヤーに有効化してほしい機能名を案内します。例えばコインを使うページには「追加ダイス」（<code>ExtraDice</code>）が必要です。必要な機能と依存関係は、Utilに同梱の <code>BEPFTU.Base/Features.xml</code> で確認できます。</p>
<h2>機能IDから操作を調べる</h2>
<table><thead><tr><th>機能ID</th><th>説明へのリンク</th><th>できること</th></tr></thead><tbody>
<tr><th scope="row"><code>Base</code></th><td><a href="#play-start">基礎機能</a></td><td>機能の起動と設定を管理する</td></tr>
<tr><th scope="row"><code>ExtraMenu</code></th><td><a href="#play-start">拡張メニュー</a></td><td>N キーで各機能を開く</td></tr>
<tr><th scope="row"><code>ExtraManual</code></th><td><a href="#play-manual">追加マニュアル</a></td><td>F1 でMODの解説を読む</td></tr>
<tr><th scope="row"><code>ExtraHand</code></th><td><a href="#play-hands">追加手札</a></td><td>手札を切り替えてページを使う</td></tr>
<tr><th scope="row"><code>BattleFormation</code></th><td><a href="#play-formations">戦闘構成保存</a></td><td>司書の装備やデッキを保存・復元する</td></tr>
<tr><th scope="row"><code>UI</code></th><td><a href="#play-ui">UI拡張</a></td><td>ページ固有の効果のキーワードを表示する</td></tr>
<tr><th scope="row"><code>CustomReceptionLine</code></th><td><a href="#play-receptions">カスタム接待ストーリーライン</a></td><td>独自の接待を順に解放する</td></tr>
<tr><th scope="row"><code>ReceptionList</code></th><td><a href="#play-receptions">接待一覧</a></td><td>Tab で接待を検索し、危険度で絞り込む</td></tr>
<tr><th scope="row"><code>ExtraDice</code></th><td><a href="#play-dice">追加ダイス</a></td><td>特殊なダイスやコインを使う</td></tr>
<tr><th scope="row"><code>ExtraKeyword</code></th><td><a href="#play-keywords">追加キーワード</a></td><td>進化・追憶・焼却・対群などを使う</td></tr>
<tr><th scope="row"><code>FixKeywordDesc</code></th><td><a href="#play-ui">キーワード説明修正</a></td><td>重複するキーワード説明をまとめる</td></tr>
<tr><th scope="row"><code>SubTargetSelect</code></th><td><a href="#play-targets">サブターゲット選択</a></td><td>Shift で広域・対群の追加対象のダイスを選ぶ</td></tr>
<tr><th scope="row"><code>PageAppend</code></th><td><a href="#play-inscription">ページ追記・合成</a></td><td>バトルページを追記し、<a href="#play-fusion">コアページを合成</a>する。<a href="#play-key-inspector">P キーで詳細を表示</a></td></tr>
<tr><th scope="row"><code>PageAppendReception</code></th><td><a href="#play-chain">ページ合成連戦</a></td><td>追記ページを使うゲストに連続で挑む</td></tr>
<tr><th scope="row"><code>Raid</code></th><td><a href="#play-raid">レイドバトル</a></td><td>複数の階でレイドに挑む</td></tr>
<tr><th scope="row"><code>Shop</code></th><td><a href="#play-shop">ショップ</a></td><td>商品を購入し、アクセサリを装備する</td></tr>
<tr><th scope="row"><code>SimulationBattle</code></th><td><a href="#play-sparring">模擬戦</a></td><td>階同士で戦い、編成を共有する</td></tr>
<tr><th scope="row"><code>PageExplorationBattle</code></th><td><a href="#play-exploration">ページ探索バトル</a></td><td>探索でページを集め、<a href="#play-loot">本編へ持ち帰る</a></td></tr>
<tr><th scope="row"><code>DevAnimationEditer</code></th><td><a href="#play-animation">ダイス攻撃アニメーション編集</a></td><td>攻撃モーションを作り、C# で出力する</td></tr>
<tr><th scope="row"><code>Record</code></th><td><a href="#play-record">戦闘録画</a></td><td>戦闘の録画やスクリーンショットを保存する</td></tr>
<tr><th scope="row"><code>BattlePageDescSize</code></th><td><a href="#play-page-size">バトルページ説明サイズ</a></td><td>ページの効果とダイスの表示欄を広げる</td></tr>
<tr><th scope="row"><code>SwapLibrarian</code></th><td><a href="#play-swap-librarian">司書補の入れ替え</a></td><td>右ボタンの長押しで階をまたいで入れ替える</td></tr>
<tr><th scope="row"><code>FavoriteFolder</code></th><td><a href="#play-favorite-folder">お気に入りフォルダ</a></td><td>F キーでページを名前付きフォルダに整理する</td></tr>
<tr><th scope="row"><code>CustomBattleSymbol</code></th><td><a href="#play-symbols">カスタム戦闘表象</a></td><td>MODで追加された戦闘表象を取得・装備する</td></tr>
<tr><th scope="row"><code>RuinaDuelPatch</code></th><td><a href="#play-duel">RuinaDuel 連携</a></td><td>RuinaDuel 有効時に対戦用の処理を読み込む</td></tr>
</tbody></table>
<h3>同梱一覧の抜粋</h3>
<pre><code>&lt;Feature id="PageAppendReception" dll="BEPFTU.PageAppendReception.dll"
         requires="PageAppend" jp="ページ合成連戦" en="Inscribed receptions"/&gt;</code></pre>
<p>ルートは <code>&lt;Features version="1"&gt;</code>。各 <code>Feature</code> の <code>id</code> と <code>dll</code> は一意で、<code>jp</code> と <code>en</code> は設定画面の表示名です。<code>required</code> は既定で <code>false</code>。<code>requires</code> は空白またはカンマ区切りの機能IDです。Base・ExtraMenuは必須で、PageAppendReceptionはPageAppendに依存します。</p>
<p><code>RuinaDuelPatch</code> は2つの任意属性を使います。<code>hidden="true"</code> は設定画面に項目を表示せず、ユーザーごとの選択も保存しません。<code>requiresMod="RuinaDuel"</code> は、Workshopの固有IDが <code>RuinaDuel</code> と大文字・小文字まで一致するMODが有効な場合に限り、この機能を読み込みます。</p>
<p><code>ExtraManual</code>、<code>SimulationBattle</code>、<code>DevAnimationEditer</code>、<code>Record</code>、<code>BattlePageDescSize</code> は <code>ExtraMenu</code> に依存します。<a href="#play-exploration">ページ探索バトル</a>（<code>PageExplorationBattle</code>）には <code>ExtraMenu</code>、<code>ExtraDice</code>、<code>ExtraKeyword</code> が必要です。抽選内容の変更は<a href="#xml-exploration">探索用の生成設定</a>を参照してください。</p>
<h3>ユーザー設定と進行記録</h3>
<p>「戦闘録画」（<code>Record</code>）と「ダイス攻撃アニメーション編集」（<code>DevAnimationEditer</code>）は初期状態でオフです。使うときは「使用機能設定」で有効にして再起動します。旧版の設定にない機能は同梱一覧の <code>defaultEnabled</code> に従い、この属性がなければオンになります。</p>
<p>プレイヤーが変更した次回起動時の選択はゲームの保存先 <code>B.E.P Fairy Tech Util/Base/Features.xml</code> に記録されます。機能別のセーブは <code>BattleFormation</code>、<code>CustomBattleSymbol</code>、<code>FavoriteFolder</code>、<code>PageAppend</code>、<code>PageExplorationBattle</code>、<code>Raid</code>、<code>Shop</code>、<code>Story</code> に保存されます。Windowsの標準の親フォルダは <code>%USERPROFILE%/AppData/LocalLow/Project Moon/LibraryOfRuina/</code> です。</p>
<p>別のPCへ移すときは本編セーブと <code>B.E.P Fairy Tech Util/</code> を一緒にバックアップしてください。本編セーブから参照するデータや個人設定がこのフォルダに保存されます。</p>
<ul>
<li><a href="#play-favorite-folder">お気に入り</a>の名前と登録ページは <code>FavoriteFolder/Slot1.xml</code>（本編スロット1）と <code>FavoriteFolder/Slot1.Exploration.xml</code>（同じスロットの探索）に分かれます。</li>
<li><a href="#xml-symbols">カスタム戦闘表象</a>の取得・装備・表示状態と、ショップでの全司書向けの解放記録は、本編の保存時に <code>CustomBattleSymbol/&lt;ハッシュ値&gt;.xml</code> に記録されます。</li>
<li><a href="#play-page-size">説明欄の倍率</a>は <code>BattlePageDescSize/Scale.txt</code> に10倍した整数で保存されます。例えば <code>15</code> は1.5倍です。</li>
<li><a href="#xml-animation">攻撃アニメーション</a>のC#出力先を選ぶとき、最初に開くフォルダは <code>DevAnimationEditer/</code> です。</li>
</ul>
`
  },
  {
    id: "xml-exploration",
    title: "ページ探索バトルの生成設定",
    html: `
<p>ページ探索バトルは、Utilのインストール先にある <code>BEPFTU.PageExplorationBattle/</code> から生成設定を読み込みます。自作MODに同名のフォルダを追加しても候補は増えません。設定を変更する前に、元のファイルのバックアップを取ってください。ゲームを再起動すると、新しく生成するページに反映されます。</p>
<p><code>Dice.xml</code> はダイス、<code>PageEffects.xml</code> はページ効果、<code>DiceEffects.xml</code> はダイス効果の候補です。<code>MinRarity="Rare"</code> は限定以上、<code>MinRarity="Unique"</code> は芸術限定です。生成ポイントと効果の一覧は、同じフォルダにある <code>README.ja.md</code> に掲載しています。</p>
<p>3ファイルの各 <code>&lt;Die&gt;</code> と <code>&lt;Effect&gt;</code> に <code>Weight</code> を指定できます。同じ抽選に参加する候補同士の相対的な重みです。省略時は1、<code>0.5</code> ならその半分、<code>0</code> なら抽選対象外です。</p>
<h3>ダイスと効果の候補を追加する</h3>
<p>次の例は上から <code>Dice.xml</code> の <code>Dice</code>、<code>DiceEffects.xml</code> の <code>Effects</code>、<code>PageEffects.xml</code> の <code>Effects</code> に1行ずつ追加します。最後の例では、「唯一」状態で使用時に2枚引きます。</p>
<pre><code>&lt;Die Detail="Slash" Trait="Normal" Min="8" Max="13" Points="17" MinRarity="Rare"/&gt;
&lt;Effect When="Hit" Action="Poison" Amount="1" Points="3" MinRarity="Uncommon"/&gt;
&lt;Effect When="Use" Condition="Singleton" Action="Draw" Amount="2" Points="9" MinRarity="Rare"/&gt;</code></pre>
<p>各候補は1以上の <code>Points</code> を消費します。通常の上限は「10 ＋ 光コスト × 5 ＋（危険度 − 1）× 3 ＋ レアリティ補正」です。危険度は1～7、補正は普及から順に0・2・4・6です。ボスでは上限を1.5倍して端数を切り捨てます。広域攻撃には8ポイントを使い、残りをダイスと効果に割り当てます。</p>
<ul>
<li><code>Dice.xml</code> の <code>Min</code> と <code>Max</code> は1～99で、<code>Min</code> を <code>Max</code> 以下にします。抽選対象に <code>Common</code> かつ10ポイント以下の <code>Normal</code> 攻撃ダイスを最低1件残してください。</li>
<li><code>Trait</code> は <code>Normal</code>、<code>Counter</code>、<code>Retained</code>、<code>Linked</code>、<code>Guaranteed</code>、<code>Subtractive</code>（攻撃のみ）、<code>Coin</code>、<code>ResonanceCoin</code> から選びます。コイン2種だけは <code>CoinPower</code> に0を除く−99～99の整数を指定します。通常・反撃以外は都市疾病から、広域には通常の攻撃ダイスだけが出ます。</li>
<li>効果の <code>Amount</code> は1～99。<code>When</code> は両方の効果で <code>Hit</code>、<code>Win</code>、<code>Lose</code> を使えます。ページ専用は <code>Use</code>、<code>Start</code>、<code>Clash</code>、<code>OneSide</code>、<code>Incinerate</code>、ダイス専用は <code>Draw</code>（マッチ引き分け）、<code>Even</code>、<code>Odd</code>（元の出目の偶奇）です。</li>
<li>ページ効果には <code>Condition</code> で発動条件、<code>Recollection="2"</code> で追憶の待機幕数（1～99）を指定できます。芸術専用の特殊効果は <code>MinRarity="Unique"</code> とし、例えば <code>When="Hit" Special="Reuse" Amount="1"</code> で最初に的中した攻撃ダイスを再使用します。<code>Special</code> は <code>Action</code>、<code>Then</code>、<code>Condition</code>、<code>Recollection</code> と併用できません。</li>
</ul>
<h3>複合効果と焼却の設定</h3>
<p><code>PageEffects.xml</code> の <code>IncinerationChance</code> は、ページ効果の抽選時に焼却を候補に加える確率です。0～1の小数で指定し、省略時は <code>0.05</code>（5%）です。<code>0</code> で焼却を無効にし、<code>1</code> で毎回候補に加えます。候補に加わっても、通常効果と一緒に各行の <code>Weight</code> で抽選するため、焼却が付くとは限りません。</p>
<pre><code>&lt;Effects IncinerationChance="0.05"&gt;
  &lt;Effect MinRarity="Rare" When="Use" Action="Draw" Amount="1" Then="Light" ThenAmount="1" Points="9" /&gt;
  &lt;Effect When="Incinerate" Incineration="0" Action="Draw" Amount="1" Points="2" /&gt;
  &lt;Effect MinRarity="Rare" When="Incinerate" Incineration="1" All="true" Action="Draw" Amount="1" Points="4" /&gt;
&lt;/Effects&gt;</code></pre>
<p>1件目は使用時に1枚引き、続けて光を1回復します。<code>Then</code> には <code>Action</code> と異なる効果、<code>ThenAmount</code> にはその量（1～99）を指定します。<code>When="Start"</code> は戦闘開始時に発動します。Device Of Hermesの <code>Shield</code> はこの幕のみ、<code>ClashPowerUp</code> は次の幕に有効です。</p>
<p><code>When="Incinerate"</code> は焼却時だけ発動します。<code>Incineration</code> は消費する光（0～99）、<code>Points</code> は生成時の必要ポイントです。2件目は光0で自分が1枚引き、3件目は光1で味方全員が1枚ずつ引きます。</p>
<p><code>All</code> を省略すると、自分に作用する効果のみ指定できます。<code>All="true"</code> なら支援は味方全員、弱体化は敵全員が対象です。焼却には <code>Then</code>、<code>Special</code>、<code>Condition</code>、<code>Recollection</code> を併記できません。</p>
<p>標準の焼却効果は通常効果より必要ポイントが低めです。自分に作用する50種は全レアリティ共通で、全体効果は限定以上に30種、芸術専用に20種あります。</p>
`
  },
  {
    id: "xml-menu",
    title: "拡張メニューボタン",
    html: `
<p>自作MODの <code>BEPFTU.ExtraMenu/Buttons.xml</code> に、ボタンを押したときに実行するメソッドを登録します。次の例は、記録帳を開く処理を自分で実装する場合の書式です。<code>Action</code> の各値を<a href="#api-menu">自作DLLのクラスとメソッド</a>に合わせ、アイコンを用意しない場合は <code>Icon</code> を省いてください。</p>
<pre><code>&lt;ExMenu version="1"&gt;
  &lt;Button id="ledger"&gt;
    &lt;Label&gt;&lt;jp&gt;記録帳&lt;/jp&gt;&lt;en&gt;Ledger&lt;/en&gt;&lt;/Label&gt;
    &lt;Icon&gt;ArtWork/Ledger.png&lt;/Icon&gt;
    &lt;Action assembly="ExampleMod" type="ExampleMod.LibraryActions"
            method="OpenLedger" visibleWhen="CanOpenLedger"/&gt;
  &lt;/Button&gt;
&lt;/ExMenu&gt;</code></pre>
<p><code>Button id</code> はファイル内で一意です。<code>Label</code> に <code>textId</code> または <code>&lt;en&gt;</code> を指定します。表示は翻訳キー、ゲームの現在言語、英語の順に探します。任意の <code>Icon</code> は提供MOD直下からの画像パスです。</p>
<p><code>assembly</code> は提供MODの読み込み済みDLLのアセンブリ名（拡張子を除く）、<code>type</code> は名前空間を含む公開型名です。型自身に <code>public static void OpenLedger()</code> を宣言します。任意の <code>visibleWhen</code> は同じ型の <code>public static bool CanOpenLedger()</code> を呼び、戻り値が真のとき表示します。</p>
<p>通常の図書館で <kbd>N</kbd> を押して表示を確認します。<a href="#api-menu">コールバック</a>はそのボタンを提供するMODのアセンブリから探します。<code>visibleWhen</code> はクリック時にも再確認されます。ページ探索中のメニューには使用機能設定と探索専用の項目だけが表示されます。</p>
`
  },
  {
    id: "xml-manual",
    title: "追加マニュアル",
    html: `
<p><code>BEPFTU.ExtraManual/Manual.xml</code> で、F1マニュアルに「カテゴリ → 項目 → ページ」を追加します。各カテゴリと項目には、それぞれ同じ親の中で一意の <code>id</code> と <code>Title</code> が必要です。</p>
<pre><code>&lt;Manual version="1"&gt;
  &lt;Category id="workshop"&gt;
    &lt;Title&gt;&lt;jp&gt;工房&lt;/jp&gt;&lt;en&gt;Workshop&lt;/en&gt;&lt;/Title&gt;
    &lt;Entry id="ledger"&gt;
      &lt;Title&gt;&lt;jp&gt;記録帳&lt;/jp&gt;&lt;en&gt;Ledger&lt;/en&gt;&lt;/Title&gt;
      &lt;Page&gt;
        &lt;Text&gt;&lt;jp&gt;記録帳を開きます。&lt;/jp&gt;&lt;en&gt;Open the ledger.&lt;/en&gt;&lt;/Text&gt;
        &lt;Image&gt;&lt;jp&gt;ArtWork/Ledger-jp.png&lt;/jp&gt;&lt;en&gt;ArtWork/Ledger-en.png&lt;/en&gt;&lt;/Image&gt;
      &lt;/Page&gt;
    &lt;/Entry&gt;
  &lt;/Category&gt;
&lt;/Manual&gt;</code></pre>
<p><code>Entry</code> には1件以上の <code>Page</code> が必要です。<code>Text</code> は必須で、<code>Title</code> と同様に文字列、<code>textId</code>、または言語別子要素（英語の代替値は <code>en</code>）を指定できます。<code>Image</code> は任意で、共有画像なら相対パスを直接書きます。上の例を使う場合は2枚の画像を提供MODの <code>ArtWork/</code> に配置します。</p>
<p>外部MODのマニュアルは上記のパスに1件置き、同じファイルに複数の <code>Category</code> を追加できます。各カテゴリに有効な項目を最低1件入れます。ゲーム再起動後、<a href="#play-manual">F1マニュアル</a>でカテゴリ名・本文・画像を確認してください。</p>
`
  },
  {
    id: "xml-hands",
    title: "追加手札",
    html: `
<p><code>BEPFTU.ExtraHand/ExtendedHands.xml</code> で手札の種類を定義し、バトルページの <code>Card</code> からその手札を参照します。定義とページ指定を組み合わせると、そのページを引いたときに指定の手札へ入ります。</p>
<pre><code>&lt;ExtendedHands&gt;
  &lt;Hand Id="archive" Tint="#A6CEDA" CanPlay="true" CanChoose="false"&gt;
    &lt;Name&gt;&lt;jp&gt;記録&lt;/jp&gt;&lt;en&gt;Archive&lt;/en&gt;&lt;/Name&gt;
  &lt;/Hand&gt;
&lt;/ExtendedHands&gt;</code></pre>
<h3>バトルページ内の指定</h3>
<pre><code>&lt;ExtendedHand Type="archive"/&gt;</code></pre>
<p>同じMODに追加した手札は <code>Type</code> だけで指定できます。別のMODの手札なら <code>Pid="other.mod"</code> にそのMODのIDを指定します。手札の <code>Id</code> にはコロンを使えません。自作MODのIDが <code>example.mod</code> なら、<a href="#api-hands">C#で使う手札ID</a>は <code>example.mod:archive</code> です。<code>Tint</code> は <code>#RRGGBB</code> / <code>#RRGGBBAA</code>（既定は白）、<code>Icon</code> は任意の画像パスです。<code>Name</code> を省くとローカル名を表示します。</p>
<p><code>CanPlay</code>（使用）は既定で真。<code>CanChoose</code>（択一）と <code>CanIncinerate</code>（焼却）は省略時に <code>CanPlay</code> を継承します。<code>&lt;Script&gt;Archive&lt;/Script&gt;</code> を追加すると、<code>BEPKeywordSet.BEPExtraHand_Base</code> を継承する公開具象型 <code>BEPExtraHand_Archive</code>（引数なしの公開コンストラクター）を解決します。追憶の待機には次項の <code>Reminiscence</code> を使います。</p>
<p>上の例では手札「記録」から通常使用と焼却ができ、択一は使えません。焼却も禁止する場合は <code>Hand</code> に <code>CanIncinerate="false"</code> を加えます。これらは操作の許可設定です。焼却や択一の能力は<a href="#xml-keywords">ページ側</a>に付けます。追憶の待機用手札は予約済みなので、<code>ExtendedHand</code> の移動先には指定できません。</p>
`
  },
  {
    id: "xml-keywords",
    title: "バトルページのキーワード",
    html: `
<p>バトルページXML（例 <code>Data/CardInfo.xml</code>）の <code>Card</code> 直下に <code>BEPExtraKeyword</code> を置き、キーワードのIDを1つずつ <code>li</code> に書きます。次の例では、禁書ページを使用すると次の幕に手札に戻ります。</p>
<pre><code>&lt;BEPExtraKeyword&gt;
  &lt;li&gt;Banned&lt;/li&gt;
  &lt;li&gt;Reminiscence&lt;/li&gt;
&lt;/BEPExtraKeyword&gt;</code></pre>
<p>引数は <code>&lt;li Wait="2"&gt;Reminiscence&lt;/li&gt;</code> のような属性でも、<code>&lt;li&gt;Reminiscence&lt;Wait&gt;2&lt;/Wait&gt;&lt;/li&gt;</code> のような子要素でも指定できます。</p>
<table>
<thead><tr><th scope="col">指定例</th><th scope="col">動作</th></tr></thead>
<tbody>
<tr><td><code>&lt;li Wait="2"&gt;Reminiscence&lt;/li&gt;</code></td><td>追憶。使用した1枚が2幕後の幕開始時に戻ります。Waitは正の整数で、既定は1です。追加手札を有効にすると追憶手札で待機を確認できます。</td></tr>
<tr><td><code>&lt;li ID="102"&gt;Choice&lt;/li&gt;</code></td><td>択一。指定したページ面へ切り替えます。双方向にするには相手側にも元ページへのChoiceを指定します。</td></tr>
<tr><td><code>&lt;li Cost="1" Script="drawCard"&gt;Incineration&lt;/li&gt;</code></td><td>焼却。光を1支払ってこのページを捨て、本編の自己能力で1枚引きます。<code>Cost</code> は0以上（既定0）、<code>Script</code> は任意の自己能力名です。</td></tr>
<tr><td><code>&lt;li Uses="3" ID="103"&gt;Evolution&lt;/li&gt;</code></td><td>同じ1枚を指定回数使うと、次の幕の開始時に指定した進化先が手札に入ります。Usesは正の整数。</td></tr>
<tr><td><code>&lt;li Count="1"&gt;GroupCombat&lt;/li&gt;</code></td><td>主対象に加えて最大Count体の相手と交戦します。Countは正の整数。</td></tr>
<tr><td><code>&lt;li&gt;Banned&lt;/li&gt;</code></td><td>禁書。各デッキに装着できる禁書バトルページは合計1枚です。ゲームのKeyword要素にBEPBannedを指定する方法もあります。</td></tr>
</tbody>
</table>
<p>旧形式の <code>&lt;Recollection Wait="2"/&gt;</code> なども引き続き使えます。追憶の新しいIDは <code>Reminiscence</code> です。同じ効果を新旧両方で指定した場合は新形式が優先されます。コインの <a href="#xml-dice"><code>BasePower</code></a> は従来どおり <code>Card</code> 直下に置きます。</p>
<h3>キーワードの定義と手札の操作キー</h3>
<p>自作MODの <code>BEPFTU.ExtraKeyword/ExtraKeywords.xml</code> にキーワードを追加できます。次の例では、バトルページに <code>&lt;li ID="102"&gt;MyChoice&lt;/li&gt;</code> を指定すると、戦闘中の手札で <kbd>A</kbd> を押してページ102に切り替えられます。</p>
<pre><code>&lt;ExtraKeywords&gt;
  &lt;Keyword Id="MyChoice" Effect="Choice" Key="A"
           Tooltip="ChangePageChoice" TooltipA="ChangePageChoiceA"/&gt;
&lt;/ExtraKeywords&gt;</code></pre>
<p><code>Id</code> は有効なMOD全体で重複しない名前にします。Util本体の定義が優先されます。<code>Tooltip</code> はゲームのキーワード説明ID、<code>Effect</code> は<a href="#api-keywords">処理クラス</a> <code>BEPExtraKeyword_○○</code> の <code>○○</code> です。少なくとも一方を指定してください。<code>TooltipA</code> と <code>TooltipShift</code> でキー別の説明IDを指定できます。その他の属性は引数の既定値です。<code>li</code> に同名の引数があれば、そちらを使います。</p>
<p><code>Choice</code> と <code>Incineration</code> では <code>Key</code> に <code>Tab</code>、<code>Shift</code>、<code>A</code> のいずれか1キーを指定できます。<code>Shift</code> は単独で押します。ページごとに設定する場合は <code>&lt;li ID="102" Key="A"&gt;Choice&lt;/li&gt;</code> のように書きます。</p>
<p>指定したキーは既定の操作より優先されます。両方の <code>Key</code> を省略した場合や両方に <code>Tab</code> を割り当てた場合は、<kbd>Tab</kbd> で焼却、<kbd>Shift</kbd>＋<kbd>Tab</kbd> で択一です。デッキ編成時のプレビュー操作は変わりません。</p>
<h3>同じページに複数のキーワードを付ける</h3>
<p>同じキーワードIDや同じ組み込み効果は、1ページに1回ずつ指定します。<code>Choice</code> と <code>Evolution</code> の <code>ID</code> には元のページと異なる登録済みのページ番号（0以上）を指定します。<code>Pid</code> は省略時に自作MOD、本編なら <code>@origin</code> です。</p>
<p>次は自作MODのページ101に追加する例です。101、102、103はそれぞれ元のページ、択一先、進化先として用意したページの番号に読み替えてください。</p>
<pre><code>&lt;BEPExtraKeyword&gt;
  &lt;li ID="102"&gt;Choice&lt;/li&gt;
  &lt;li Uses="3" ID="103"&gt;Evolution&lt;/li&gt;
  &lt;li Cost="1" Script="drawCard"&gt;Incineration&lt;/li&gt;
&lt;/BEPExtraKeyword&gt;</code></pre>
<p>デッキ編成で <kbd>Tab</kbd> を押している間は進化先の103、<kbd>Shift</kbd>＋<kbd>Tab</kbd> では択一先の102を確認できます。戦闘中に手札の101にカーソルを合わせると、<kbd>Tab</kbd> で焼却、<kbd>Shift</kbd>＋<kbd>Tab</kbd> で102に切り替えます。焼却を使うと光を1支払って101を捨て、1枚引きます。進化の使用回数は増えません。</p>
<p><code>Script="drawCard"</code> は本編の <code>DiceCardSelfAbility_drawCard</code> の <code>OnUseCard()</code> を呼びます。独自の焼却効果を付けるには、<a href="#api-keywords"><code>Incineration_Ability</code></a> を継承したクラスで <code>OnIncinerate(owner, page)</code> を実装し、<code>Script</code> にクラス名の <code>DiceCardSelfAbility_</code> より後の部分を書きます。焼却時に攻撃対象や使用中のダイスはありません。通常使用や他の効果による破棄では、この焼却スクリプトは実行されません。</p>
<h3>対群と広域のサブターゲットを選択する</h3>
<p>対群は <code>ExtraKeyword</code> の機能です。<code>Range="Near"</code> または <code>Range="Far"</code> のページで使えます。<code>TeamNear</code> と広域ページは対象外です。次の例では主対象1人と追加で最大2人に、各ダイスを1回振った結果を順に適用します。</p>
<pre><code>&lt;Spec Range="Near" Cost="2"/&gt;
&lt;BEPExtraKeyword&gt;&lt;li Count="2"&gt;GroupCombat&lt;/li&gt;&lt;/BEPExtraKeyword&gt;</code></pre>
<p><a href="#play-targets"><code>SubTargetSelect</code></a> を有効にすると、主対象を決める前に <kbd>Shift</kbd>＋クリックで相手ごとに速度ダイスを1個指定できます。対群では指定数が <code>Count</code> を超えると最も古い指定が外れ、空きは候補があれば自動で埋まります。配置後も使用者の速度ダイスにカーソルを合わせて <kbd>Tab</kbd> で組み合わせを変更できます。</p>
<p>広域・合算（<code>FarArea</code>）と広域・個別（<code>FarAreaEach</code>）では <code>SubTargetSelect</code> だけで同じ操作が使えます。追加のXML設定は不要です。ゲームが決めた対象のうち、指定した相手の速度ダイスだけを変更します。</p>
<h3>瞬発と毒の説明を表示する</h3>
<p><code>BEPExtraKeyword</code> に <code>&lt;li&gt;Instant&lt;/li&gt;</code> または <code>&lt;li&gt;Poison&lt;/li&gt;</code> を追加すると、該当する説明が表示されます。実際の付与には<a href="#api-keywords">キーワードAPI</a>を使います。<code>Keyword_Utilities.AddInstantNextScene(owner, 2)</code> は次の幕に瞬発2、<code>Keyword_Utilities.AddPoison(target, 5)</code> は対象に直ちに毒5を付与します。</p>
<h3>自作の自己能力に説明を付ける</h3>
<p><code>UI</code>（UI拡張）は、MODの自己能力が返す <code>Keywords</code> を説明欄に加えます。例として <code>Card</code> 直下に <code>&lt;Script&gt;ArchiveInstant&lt;/Script&gt;</code> を置き、提供MODのDLLに次のクラスを追加します。瞬発の付与には <a href="#api-integration"><code>BEPFTU.ExtraKeyword.dll</code> への参照</a>が必要です。</p>
<pre><code>public sealed class DiceCardSelfAbility_ArchiveInstant : DiceCardSelfAbilityBase
{
    public override string[] Keywords =&gt; new[] { "BEPInstant" };
    public override void OnUseCard() =&gt;
        BEPKeywordSet.Keyword_Utilities.AddInstantNextScene(owner, 2);
}</code></pre>
<p>ゲーム標準の自己能力やダイス能力と同じスクリプト名は避けてください。<code>FixKeywordDesc</code> はページと各ダイスで同じキーワードIDが出てきても1回だけ表示します。独自のIDを使う場合はゲームの効果テキストに名前と説明を登録します。</p>
<h3>キーワード説明が5件以上あるページ</h3>
<p>「使用機能設定」の「キーワード説明修正」（<code>FixKeywordDesc</code>）を有効にすると、バトルページのキーワード説明を1列に4件ずつ表示します。5件目は2列目、9件目は3列目の先頭に並びます。「追加キーワード」とは独立して切り替えられ、専用のXML設定は不要です。</p>
`
  },
  {
    id: "xml-dice",
    title: "追加ダイスとコイン",
    html: `
<p>バトルページの <code>BehaviourList/Behaviour</code> に <code>BEPExtraDice</code> で特殊ダイスのIDを1つ指定します。次は <code>Card</code> の子要素の例です。最初のコインは基礎威力5から始まり、表なら補正前8、裏なら5です。</p>
<pre><code>&lt;BasePower Value="5"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="1" Dice="6" Type="Atk" Detail="Slash" Motion="J" BEPExtraDice="BEPCoin" BEPExtraDicePower="+3"/&gt;
  &lt;Behaviour Min="2" Dice="5" Type="Def" Detail="Guard" Motion="G" BEPExtraDice="BEPRetained"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<p><code>BEPExtraDicePower</code> で効果に渡す符号付き整数を指定します。省略時はダイス定義の <code>Power</code> を使い、どちらもなければ0です。通常のダイス能力は従来どおり <code>Script</code> で指定します。</p>
<table>
<thead><tr><th scope="col">BEPExtraDice</th><th scope="col">効果</th><th scope="col">旧形式の例</th></tr></thead>
<tbody>
<tr><td><code>BEPRetained</code></td><td>攻撃・防御ダイス。マッチ勝利または攻撃的中後に保持され、同じ幕の後続のマッチ・被一方攻撃で使います。</td><td><code>Retain="true"</code></td></tr>
<tr><td><code>BEPLinked</code></td><td>同じ幕に後から振る味方の連結ダイスが、それまでに振った味方の連結ダイスの効果を引き継ぎます。</td><td><code>Linked="true"</code></td></tr>
<tr><td><code>BEPGuaranteed</code></td><td>通常の相手とのマッチに出目に関わらず勝利します。必勝同士や広域攻撃では通常の判定です。</td><td><code>Guaranteed="true"</code></td></tr>
<tr><td><code>BEPSubtractive</code></td><td>攻撃ダイス。マッチに勝つと相手の出目を引いた値（最低1）で的中します。</td><td><code>Subtract="true"</code></td></tr>
<tr><td><code>BEPVoid</code></td><td>虚無ダイス。出目は補正後も1で、ダイス効果は付与できません。ページや使用者自身の効果は有効です。</td><td><code>Void="true"</code></td></tr>
<tr><td><code>BEPCoin</code></td><td>表なら指定した威力を加算し、裏なら0を加算します。</td><td><code>Coin="+3"</code></td></tr>
<tr><td><code>BEPResonanceCoin</code></td><td>共鳴コイン。通常コインの表で同じ幕に自陣営が蓄積した威力を利用します。</td><td><code>Coin="+2" Resonance="true"</code></td></tr>
</tbody>
</table>
<p>旧形式も1ダイスにつき1種類まで使えます。<code>Coin</code> と <code>Resonance="true"</code> は合わせて共鳴コイン1種類です。新旧が混在する場合は <code>BEPExtraDice</code> が優先されます。</p>
<h3>特殊ダイスを定義する</h3>
<p>自作MODの <code>BEPFTU.ExtraDice/ExtraDice.xml</code> に、特殊ダイス1種類につき1つの <code>Die</code> を追加します。次は青く輝く連結ダイスの例です。バトルページでは <code>BEPExtraDice="MyBlue"</code> と指定します。</p>
<pre><code>&lt;ExtraDice&gt;
  &lt;Die Id="MyBlue" Type="Atk,Def" Color="#3388FF" Glow="#88CCFF"
       Animation="Sparkles" Effect="Linked" Keywords="BEPLinkedDie"/&gt;
&lt;/ExtraDice&gt;</code></pre>
<ul>
<li><code>Id</code> は大文字と小文字を区別します。有効なMOD全体で重複しない名前を使ってください。Util本体の定義が優先されます。</li>
<li><code>Type</code> は適用できるダイスの種類です。既定は <code>Any</code> です。制限するには <code>Atk</code>、<code>Def</code>、<code>Standby</code> から選び、複数ならカンマで区切ります。</li>
<li>色は <code>#RRGGBB</code> で指定します。<code>Color</code> の既定は白です。発光色 <code>Glow</code> とアイコン色 <code>IconColor</code> は省略すると <code>Color</code> と同色になります。コインの中央の紋章だけは <code>IconColor</code> の既定が白です。</li>
<li><code>Animation</code> は <code>None</code>（既定）、<code>Retained</code>（反撃アイコン）、<code>Subtractive</code>（減算アイコン）、<code>Sparkles</code>（星の輝き）、<code>Fade</code>（明滅）、<code>Coin</code>（コインの回転）から選びます。コインの表は <code>Color</code>、裏は <code>CoinTails</code>、縁は <code>Glow</code>、縁の影は <code>CoinDark</code> で指定します。<code>Animation="Coin"</code> だけでは出目の計算は変わりません。コイントスで出目を決めるには <code>Effect="Coin"</code> または <code>Effect="ResonanceCoin"</code> を指定します。</li>
<li><code>Effect</code> に処理クラス <code>BEPExtraDice_○○</code> の <code>○○</code> を指定します。標準の効果名は上表のIDから先頭の <code>BEP</code> を除いた部分です。省略すると外観だけを変えられます。<a href="#api-dice">独自の効果をC#で追加する例</a>も参照してください。</li>
<li><code>Keywords</code> にはページに表示したいキーワードのIDをカンマ区切りで指定できます。</li>
</ul>
<h3>コインを連続で振る例</h3>
<p><code>BasePower</code> を <code>Card</code> 直下に置くと、そのページで最初に振ったコインだけが整数の <code>Value</code> から始まります。通常ダイスを先に振った場合も同じです。それ以降のコインは直前のダイスの補正前の出目（最低0）を引き継ぎます。直前のダイスが破壊されるなどして振られなかった場合は0から始まります。</p>
<pre><code>&lt;BasePower Value="5"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="1" Dice="6" Type="Atk" Detail="Slash" Motion="J" BEPExtraDice="BEPCoin" BEPExtraDicePower="+3"/&gt;
  &lt;Behaviour Min="1" Dice="6" Type="Atk" Detail="Slash" Motion="J" BEPExtraDice="BEPResonanceCoin" BEPExtraDicePower="+2"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<p>この幕に味方がまだコインを振っていない場合、1個目が表なら出目は8、陣営の蓄積威力は3です。2個目も表なら、8に印字の2と蓄積した3を足して補正前13になり、蓄積威力を使い切ります。2個目が裏なら出目は8で、蓄積威力3は残ります。</p>
<p>蓄積するのは通常コインが表のときの正の値だけです。<a href="#api-dice">共鳴のAPI</a>で参照する「表の回数」には共鳴コインの表も含まれ、蓄積威力を消費しても減りません。どちらも陣営別に幕ごとにリセットされます。表の確率と感情コインの扱いは<a href="#play-dice">追加ダイス</a>を参照してください。</p>
<h3>的中時に相手のダイスを虚無ダイスに変える</h3>
<p>自作ページの攻撃ダイスに <code>Script="BEPVoidClaw"</code> を指定します。これは <code>ExtraDice</code> に含まれるダイス能力です。次の例では、コスト0の近距離ページに斬撃ダイスを1個設定します。既存のページに付ける場合は、対象の <code>Behaviour</code> の <code>Script</code> だけを変更します。</p>
<pre><code>&lt;Spec Range="Near" Cost="0"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="3" Dice="5" Type="Atk" Detail="Slash" Motion="J" Script="BEPVoidClaw"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<p>攻撃が的中すると、相手が使ったページ1枚の全ダイスが接待終了まで虚無ダイスになり、以降の出目が1に固定されます。一方攻撃では狙った速度ダイスにセットされたページが対象です。空きダイスなら変更はありません。攻撃側のダイスに <code>BEPExtraDice="BEPVoid"</code> を付けると、的中時の能力も失われます。</p>
<p>変更するダイスを1個に絞る場合や、別の種類に変える場合は<a href="#api-dice">ダイスのC# API</a>を使います。</p>
`
  },
  {
    id: "xml-animation",
    title: "攻撃ダイスにアニメーションを指定する",
    html: `
<h2>出力したC#をビルドする</h2>
<ol>
<li><a href="#play-animation">ダイス攻撃アニメーション編集</a>で「C#出力」を選びます。例えば広域・合算の攻撃を <code>MyMod_Wave.cs</code> として出力すると、<code>BehaviourAction_MyMod_Wave</code> クラスが生成され、<code>ActionScript="MyMod_Wave"</code> がクリップボードにコピーされます。拡張子を除くファイル名は半角英数字と <code>_</code> で1～96文字です。他のMODと重複しないようにMOD名を含めましょう。</li>
<li>生成された <code>.cs</code> を自分のMODのC#プロジェクトに追加します。画像は合計1 MiBまでBase64でソースに埋め込まれます。同じフォルダに <code>Anim_*.png</code> や <code>Anim_*.jpg</code> が出力された場合は、ファイル名を変えずにプロジェクトに追加し、ビルドアクションを「埋め込まれたリソース」（<code>EmbeddedResource</code>）にします。</li>
<li>ゲームの <code>LibraryOfRuina_Data/Managed</code> にある <code>Assembly-CSharp.dll</code>、<code>UnityEngine.CoreModule.dll</code>、<code>UnityEngine.ImageConversionModule.dll</code>、<code>UnityEngine.AudioModule.dll</code> を参照します。プロジェクトをビルドし、DLLを自分のMODの <code>Assemblies</code> に配置します。生成した演出の再生にUtilとDevice Of Hermesは不要です。</li>
</ol>
<p>画像の追従、色補正、角度、表示時間、消え方、効果音のピッチ設定はC#に含まれます。消去の方向や境界色、粒の大きさと速さも保存されます。バニラの効果音はゲーム内の音源を参照するため、音声ファイルの同梱は不要です。前の版の <code>.cs</code> を開いて保存し直した場合も、ビルド時に <code>UnityEngine.AudioModule.dll</code> を参照してください。</p>
<h2>バトルページの射程とダイスを設定する</h2>
<p>自分のバトルページXMLで、既存の <code>Spec</code> の <code>Range</code> を編集時の種類に合わせ、<code>BehaviourList</code> 内の対象ダイスにコピーした <code>ActionScript</code> を指定します。大文字・小文字をファイル名と一致させます。次の例は広域・合算のページの一部です。</p>
<pre><code>&lt;Spec Range="FarArea" Cost="3"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="8" Dice="14" Type="Atk" Detail="Slash" Motion="J"
             ActionScript="MyMod_Wave"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<table>
<thead><tr><th scope="col">種類</th><th scope="col">Specの属性</th><th scope="col">演出を設定するダイス</th></tr></thead>
<tbody>
<tr><td>単体攻撃</td><td><code>Range="Near"</code></td><td>近距離の攻撃ダイス。勝利時に再生します。</td></tr>
<tr><td>遠距離攻撃</td><td><code>Range="Far"</code></td><td>遠距離の攻撃ダイス。射撃姿勢は <code>Motion="F"</code> です。勝利時に再生します。</td></tr>
<tr><td>広域・合算</td><td><code>Range="FarArea"</code></td><td>合算判定に使う攻撃ダイス</td></tr>
<tr><td>広域・個別</td><td><code>Range="FarAreaEach"</code></td><td>個別判定する攻撃ダイスごとに設定できます。</td></tr>
</tbody>
</table>
<p>近距離の例を試すには、編集画面の「作例」→「単体攻撃　蒼の連斬」を選びます。<code>AzureFlurry.cs</code> として出力してビルドしたら、近距離ページの攻撃ダイス1個に <code>ActionScript="AzureFlurry"</code> を指定します。5回の斬撃はこのダイス1個の演出です。</p>
<h2>遠距離ページをC#で新規作成する</h2>
<p>「遠距離攻撃」で出力したクラスには <code>CreatePage</code> も含まれます。次は編集画面の「作例」→「遠距離攻撃　蒼の光条」を <code>AzureRay.cs</code> として出力した場合の呼び出し方です。<code>my.mod</code> は自作MODのID、<code>101</code> は未使用のページ番号、<code>AzureRayArt</code> は用意したアートワークの名前に置き換えます。ページ名も変更できます。</p>
<pre><code>var page = BehaviourAction_AzureRay.CreatePage(
    new LorId("my.mod", 101), "蒼の光条", "AzureRayArt");
ItemXmlDataList.instance.AddCardInfoByMod(page.workshopID,
    new System.Collections.Generic.List&lt;LOR_DiceSystem.DiceCardXmlInfo&gt; { page });</code></pre>
<p>既定はコスト1、貫通4～7の攻撃ダイス1個です。引数 <code>cost</code>、<code>min</code>、<code>max</code>、<code>detail</code> で変更できます。ゲームのページ一覧の初期化後に一度登録してください。既にMODで一括登録している場合は、その一覧に <code>page</code> を加えます。ページの入手方法は別途設定します。</p>
<p>ゲームを再起動して接待で確認します。編集し直した場合は、C#と画像を更新し、自分のMODを再ビルドしてください。</p>
`
  },
  {
    id: "xml-story",
    title: "独自接待ストーリーライン",
    html: `
<p>自作MODの <code>BEPFTU.CustomReceptionLine/StoryLines.xml</code> に、登録済みの接待を並べます。次の例では第2章のタイトル左に入口を置き、本1を入手すると開くようにします。このラインで接待101をクリアすると102が遊べます。</p>
<p><code>UnlockBook</code> の <code>1</code> と <code>Stage</code> の <code>101</code>、<code>102</code> は、自作MODの本と接待のIDに置き換えます。本を入手する条件が不要なら <code>UnlockBook</code> を省きます。</p>
<pre><code>&lt;StoryLines version="1"&gt;
  &lt;Line id="archive" title="工房" description="接待を選択してください。"&gt;
    &lt;Button chapter="2" x="-277" y="0" size="73.33"/&gt;
    &lt;UnlockBook id="1"/&gt;
    &lt;Node x="0" y="325"&gt;&lt;Stage id="101"/&gt;&lt;/Node&gt;
    &lt;Node x="0" y="650"&gt;&lt;Stage id="102"/&gt;&lt;/Node&gt;
  &lt;/Line&gt;
&lt;/StoryLines&gt;</code></pre>
<table>
<thead><tr><th scope="col">要素</th><th scope="col">設定</th></tr></thead>
<tbody>
<tr><td><code>Line</code></td><td>ファイルに複数定義可能。提供MOD内で一意のid、章名title、説明description、開始ボタンstart、章の画像emblemを指定できます。表示テキストの@キーはゲームの翻訳を参照します。</td></tr>
<tr><td><code>Button</code></td><td>必須。chapterは1～7（既定2）。章タイトル中央から右・上が正のx・y（既定−277、0）、正のsize（既定73.33）。iconとLineのemblemは提供MODからの画像パスです。</td></tr>
<tr><td><code>Node / Stage</code></td><td>各Nodeに1件以上のStage。順にクリアすると次の段が遊べ、前ノードの最終段をクリアすると次ノードが表示されます。位置の既定はx=0、y=325×ノードの通し番号（1始まり）。Stageはライン内で重複不可。1ノードの段数上限はゲームの通常ノードと同じです。</td></tr>
<tr><td><code>RequireClear</code></td><td>LineまたはNodeの直下に &lt;RequireClear id="3"/&gt; を追加します。複数指定すると全件が必要です。ライン内の接待はラインの勝利、それ以外は通常接待の勝利を参照します。Nodeのhintで条件を説明できます。</td></tr>
<tr><td><code>UnlockBook</code></td><td>任意の本による入口条件。解放後は本を燃やしても維持します。restoreAfterClear属性は、その接待をクリア済みの場合にも解放します。</td></tr>
</tbody>
</table>
<p><code>Stage</code>、<code>RequireClear</code>、<code>UnlockBook</code> の <code>Pid</code> は省略時に提供MOD、他MODならそのmodid、本編なら <code>@origin</code> です。<code>restoreAfterClear</code> は同じ <code>UnlockBook</code> の <code>Pid</code> を使います。</p>
<h3>同梱の設定例を使う</h3>
<p>配布版の <code>Examples/CustomReceptionLine/StoryLines.xml</code> は、別のMOD「B.E.P Fairy Tech」の7接待を使った設定例です。Utilだけでこの7接待が追加されることはありません。自作MODの <code>BEPFTU.CustomReceptionLine/</code> にコピーし、接待・本・解放条件のIDを変更します。<code>@</code> で始まる表示文は自作の翻訳キーか直接入力した文に置き換え、<code>icon</code> と <code>emblem</code> は自作の画像パスに変えるか省略してください。</p>
<h3>進行を引き継ぐ</h3>
<p>本編の保存時に、勝利回数と本による解放状態を <code>B.E.P Fairy Tech Util/Story/slot-&lt;番号&gt;/&lt;リビジョン&gt;.xml</code> に記録します。公開後はMODのIDと <code>Line id</code> を維持し、別のPCへ移すときは本編セーブと <code>Story</code> フォルダを一緒にコピーしてください。</p>
`
  },
  {
    id: "xml-pages",
    title: "敵の追記ページ",
    html: `
<p><code>BEPFTU.PageAppend/Pages.xml</code> に素材の組み合わせを登録すると、敵デッキから専用のIDで参照できます。この例は本編の「抜剣」（512001）を土台にし、「引換え」（614001）の1個目のダイスが持つ麻痺付与の効果を、土台の1個目のダイスに追記します。</p>
<pre><code>&lt;PageAppend version="1"&gt;
  &lt;Page id="1" mode="append" baseDie="1" materialDie="1"&gt;
    &lt;Name&gt;Inscribed Slash&lt;/Name&gt;
    &lt;Base Pid="@origin"&gt;512001&lt;/Base&gt;
    &lt;Material Pid="@origin"&gt;614001&lt;/Material&gt;
  &lt;/Page&gt;
&lt;/PageAppend&gt;</code></pre>
<table>
<thead><tr><th scope="col">mode</th><th scope="col">ダイスの扱い</th></tr></thead>
<tbody>
<tr><td><code>keep</code></td><td>既定。土台のダイスをそのまま使います。baseDieとmaterialDieは省略します。</td></tr>
<tr><td><code>append</code></td><td>指定した土台ダイスに素材ダイスの効果を追加します。素材ダイスに能力が必要です。</td></tr>
<tr><td><code>replace</code></td><td>指定した土台ダイスを素材ダイスに置換します。</td></tr>
</tbody>
</table>
<p><code>Page id</code> は正の整数で提供MOD内で一意。<code>append</code> と <code>replace</code> のダイス番号は1始まりです。土台・素材とも既存の未追記ページを指定し、素材のコストは土台以下にします。翻訳を使う場合は <code>Name</code> に <code>textId</code> で自作の翻訳キーを指定できます。<code>Name</code> を省略すると土台と素材の名前が使われます。<code>Pid</code> の既定は提供MODです。</p>
<h3>敵デッキから参照する</h3>
<pre><code>&lt;Card Pid="@example.mod.pageappend"&gt;1&lt;/Card&gt;</code></pre>
<p>敵デッキの <code>Deck</code> 内に追加してください。<code>Pid</code> の <code>example.mod</code> はレシピを登録したMODのIDに置き換え、先頭の <code>@</code> と末尾の <code>.pageappend</code> を残します。要素の値 <code>1</code> はレシピの <code>Page id</code> です。任意依存の素材には <code>Page</code> 内に <code>&lt;Requires&gt;&lt;Mod&gt;other.mod&lt;/Mod&gt;&lt;/Requires&gt;</code> を加えると、列挙したMODがすべて有効な場合だけレシピを登録します。</p>
`
  },
  {
    id: "xml-attributions",
    title: "敵のパッシブ帰属",
    html: `
<p><code>BEPFTU.PageAppend/EnemyAttributions.xml</code> で、敵ユニットにパッシブを帰属させます。次の例では本編の小夜のコアページ（230018）から「黒雲道」（230118）を付与します。<code>Enemy id="1"</code> の番号を自作MODの敵ユニットIDに置き換えてください。</p>
<pre><code>&lt;EnemyAttributions version="1"&gt;
  &lt;Enemy id="1"&gt;
    &lt;Donor Pid="@origin" id="230018"&gt;
      &lt;Passive&gt;230118&lt;/Passive&gt;
    &lt;/Donor&gt;
  &lt;/Enemy&gt;
&lt;/EnemyAttributions&gt;</code></pre>
<p><code>Enemy</code> と <code>Donor</code> の <code>Pid</code> は省略時に提供MOD、<code>Passive</code> の <code>Pid</code> は帰属元のパッケージを継承します。<code>Donor</code> にはそのコアページに存在する帰属可能なパッシブを1件以上指定します。1体あたり帰属元は最大4冊、合計コストは12までです。重複・競合する選択はエラーになります。実際の装備に同等の能力があれば二重に付与しません。</p>
<p><code>Enemy</code> 直下にも <code>&lt;Requires&gt;&lt;Mod&gt;other.mod&lt;/Mod&gt;&lt;/Requires&gt;</code> を指定できます。外部MODの敵を対象にする場合は <code>&lt;Enemy Pid="other.mod" id="1"&gt;</code> のように対象の所有元を明示します。</p>
`
  },
  {
    id: "xml-reception-list",
    title: "「招待一覧」から接待を隠す",
    html: `
<p>接待を提供するMODの <code>StageModInfo.xml</code> で <code>InvitationFile/Stage/Path</code> に指定した接待定義XMLを開きます。隠したい接待の <code>Stage</code> 直下に <code>HideFromReceptionList</code> を追加して、ゲームを再起動してください。</p>
<pre><code>&lt;StageXmlRoot&gt;
  &lt;Stage id="12"&gt;
    &lt;HideFromReceptionList&gt;true&lt;/HideFromReceptionList&gt;
    &lt;!-- 既存の接待定義はそのまま残します --&gt;
  &lt;/Stage&gt;
&lt;/StageXmlRoot&gt;</code></pre>
<p><code>true</code> または <code>1</code> で「招待一覧」の表示、検索結果、件数、同名接待の連番から除外します。省略時と <code>false</code>、<code>0</code> は通常表示です。別のMODが同じ接待番号を使っていても影響しません。</p>
<p>この設定は <code>ReceptionList</code> の表示にだけ適用されます。本の組み合わせによる招待や、本編・独自のストーリーマップでの表示、解放条件は変わりません。</p>
<p>指定は <code>Stage</code> の子要素として1件だけ追加します。<code>Stage</code> の属性にしたり、<code>StoryLines.xml</code> の <code>Stage</code> に書いたりしても読み込まれません。値は前後の空白と英字の大文字・小文字を無視します。空欄など無効な値はログに警告が出て、通常の掲載条件が適用されます。</p>
<h3>独自マップからだけ案内する場合</h3>
<p>例えば、接待12を<a href="#xml-story">独自ストーリーライン</a>の途中に置き、前の接待をクリアしてから挑めるようにします。接待12を非表示にすると、<a href="#play-receptions">招待一覧</a>の名前検索や危険度の絞り込みには出ず、マップでは解放後に選択できます。<code>12</code> は対象の接待IDに置き換えてください。</p>
`
  },
  {
    id: "xml-stage-rules",
    title: "接待のページ使用制限",
    html: `
<p><code>BEPFTU.PageAppend/StageRules.xml</code> で、特定の接待に出撃する司書の装備を制限できます。次の例では、通常と禁書の両方の合成コアページを禁止し、追記バトルページは許可します。<code>id="1"</code> の番号を自作MODの接待IDに置き換えてください。</p>
<pre><code>&lt;StageRules version="1"&gt;
  &lt;Stage id="1" allowFusedKey="false" allowForbiddenKey="false"/&gt;
&lt;/StageRules&gt;</code></pre>
<p><code>id</code> は提供MODの接待番号。4属性は独立し、省略時は許可です。<code>allowInscribedCombat</code>（通常の追記バトルページ）、<code>allowFusedKey</code>（通常の合成コアページ）、<code>allowForbiddenCombat</code>（禁書の追記バトルページ）、<code>allowForbiddenKey</code>（禁書の合成コアページ）を指定できます。値は <code>true</code> / <code>false</code> または <code>1</code> / <code>0</code> です。</p>
`
  },
  {
    id: "xml-raids",
    title: "レイド接待",
    html: `
<p><code>BEPFTU.Raid/Raids.xml</code> に登録した接待が拡張メニューのレイド一覧に加わります。<code>stageId</code> は提供MODに実在する接待の番号です。少なくとも1つのウェーブを持つ <code>Invitation</code> ステージをゲームの通常のステージXMLで定義してください。</p>
<pre><code>&lt;RaidBattles version="1"&gt;
  &lt;Raid stageId="1" requireStageOpen="true"&gt;
    &lt;Label asStageName="true"&gt;&lt;jp&gt;工房襲撃&lt;/jp&gt;&lt;en&gt;Workshop Raid&lt;/en&gt;&lt;/Label&gt;
    &lt;Tag&gt;&lt;jp&gt;工房&lt;/jp&gt;&lt;en&gt;Workshop&lt;/en&gt;&lt;/Tag&gt;
    &lt;Icon story="Shyao"/&gt;
    &lt;Rewards abnormality="PerFloor" ego="Shared"/&gt;
    &lt;EmotionCoinsPerScene&gt;2&lt;/EmotionCoinsPerScene&gt;
  &lt;/Raid&gt;
&lt;/RaidBattles&gt;</code></pre>
<table>
<thead><tr><th scope="col">指定</th><th scope="col">効果・既定値</th></tr></thead>
<tbody>
<tr><td><code>requireStageOpen</code></td><td>trueで通常接待が開くまで一覧から非表示。既定はfalse。</td></tr>
<tr><td><code>Label / Tag / Icon</code></td><td>Labelは一覧名（既定は接待名）、asStageName="true"で接待名にも使用。Tagは分類（既定は未分類）。テキストはtextId、言語子要素、直接記述に対応。Iconはstory属性で本編画像、本文でMOD直下からのPNGを指定。省略時は接待のストーリー画像です。</td></tr>
<tr><td><code>Rewards</code></td><td>幻想体ページabnormalityとE.G.Oページegoを個別にShared（共有・既定）またはPerFloor（階ごと）に設定します。</td></tr>
<tr><td><code>EmotionCoinsPerScene</code></td><td>各幕開始時に生存する司書へ与える追加感情コイン数。0～255、既定0。</td></tr>
</tbody>
</table>
<h3>指定レイドのクリアを要求する</h3>
<pre><code>&lt;Unlock&gt;
  &lt;Clear stageId="1"/&gt;
  &lt;Clear packageId="other.mod" stageId="8"/&gt;
&lt;/Unlock&gt;</code></pre>
<p>後続の <code>Raid</code>（例 <code>stageId="2"</code>）の直下に追加します。次のレイドを解放するには、ここに挙げた全レイドでの勝利が必要です。<code>packageId</code> を省くと自作MODを参照します。別のMODも条件にする場合だけ、2行目の <code>Clear</code> に実際のMOD IDとレイドの接待番号を指定します。自分自身は条件にできません。通常の接待の解放条件は <code>requireStageOpen</code> で扱います。</p>
`
  },
  {
    id: "xml-products",
    title: "ショップの商品・解放条件",
    html: `
<p><code>BEPFTU.Shop/Products.xml</code> に商品、価格、購入上限を指定します。次の例では、第3章以降に本編の「喰らいつく」（101004）を売却済みなら、自作のバトルページを500 PPで2回まで購入できます。<code>itemId="101"</code> の番号を自作MODで販売したいページのIDに置き換えます。</p>
<pre><code>&lt;LibraryShop version="1"&gt;
  &lt;Product id="9001" kind="BattlePage" itemId="101" price="500" purchaseLimit="2"&gt;
    &lt;Unlock chapter="3"&gt;
      &lt;SoldBattlePage packageId="@origin" id="101004"/&gt;
    &lt;/Unlock&gt;
  &lt;/Product&gt;
&lt;/LibraryShop&gt;</code></pre>
<table>
<thead><tr><th scope="col">指定</th><th scope="col">意味</th></tr></thead>
<tbody>
<tr><td><code>id / itemId / packageId</code></td><td>idは提供MOD内で一意の商品番号。購入回数を引き継ぐため公開後も維持します。itemIdは販売対象の番号、packageIdはその所有元です。省略時は提供MOD、本編は@originです。</td></tr>
<tr><td><code>kind</code></td><td>BattlePage（バトルページ）、KeyPage（コアページ）、Accessory（装備品）、BattleSymbol（戦闘表象）のいずれか。販売対象は該当カタログに登録します。</td></tr>
<tr><td><code>price / purchaseLimit</code></td><td>価格は1 PP以上の整数です。任意の購入回数上限は1以上で、省略すると商品ごとの制限はありません。戦闘表象はこの設定にかかわらず同じ表象を1回だけ購入できます。</td></tr>
<tr><td><code>Unlock</code></td><td>任意で1件。chapter（1～7）とgameClear="true"（本編クリア）で表示条件を設定。SoldBattlePageを複数記述すると、すべてのページを売却した後で購入できます。</td></tr>
</tbody>
</table>
<p>ショップの読み込み時に商品や販売対象の定義が見つからないと、その商品の購入回数がリセットされ、次回の保存に反映されます。売り切れや解放条件を満たしていないだけなら購入回数は残ります。別のMODの商品を扱う場合は、必要なMODと機能をプレイヤーに案内してください。</p>
<h3>戦闘表象を販売する</h3>
<p>先に <a href="#xml-symbols"><code>Symbols.xml</code></a> で表象を定義し、提供MODの <code>BEPFTU.Shop/Products.xml</code> に商品を登録します。次の例では、商品番号1で表象番号3「星のしるし」を120 PPで販売します。</p>
<pre><code>&lt;LibraryShop version="1"&gt;
  &lt;Product id="1" kind="BattleSymbol" itemId="3" price="120"/&gt;
&lt;/LibraryShop&gt;</code></pre>
<p><code>itemId</code> は <code>Symbol</code> の <code>id</code> です。別のMODの表象を販売する場合は <code>Product</code> の <code>packageId</code> にそのMODのWorkshop固有IDを指定します。ほかの商品と同じ <code>Unlock</code> 条件も使えます。</p>
<p>ショップとカスタム戦闘表象を有効にし、表示対象の商品があると、<a href="#play-shop">ショップ</a>に「戦闘表象」タブが現れます。名前・効果の検索とMOD絞り込みができます。購入後にショップを閉じると、そのセーブの全司書が表象を使えるようになります。後から加わる司書も対象です。表象は売却できず、ショップを無効にしても解放状態は残ります。</p>
`
  },
  {
    id: "xml-symbols",
    title: "カスタム戦闘表象",
    html: `
<p>自作MODの <code>BEPFTU.CustomBattleSymbol/Symbols.xml</code> に、司書が<a href="#play-symbols">装備できる戦闘表象</a>を定義します。次は配布版の <code>Examples/CustomBattleSymbol/</code> にある3種類の設定を簡略化したものです。表象は作例を自作MODに取り込むと使えるようになります。</p>
<p>XMLだけで始めるなら、<code>BattleSymbols</code> の中に表象2「夜明けの耳飾り」だけを入れます。表象1「星読みの瞳」には同梱のC#コード、表象3「星のしるし」の販売には<a href="#xml-products">ショップの商品設定</a>も必要です。</p>
<pre><code>&lt;BattleSymbols version="1"&gt;
  &lt;Symbol id="1" position="Eye"&gt;
    &lt;Name&gt;&lt;jp&gt;星読みの瞳&lt;/jp&gt;&lt;en&gt;Stargazer's Eye&lt;/en&gt;&lt;/Name&gt;
    &lt;Description&gt;体力 +8、混乱抵抗値 +5、速度 +2、斬撃耐性 +1、混乱貫通耐性 -1。幕開始時にクイック 1 を得る。&lt;/Description&gt;
    &lt;Condition&gt;1回の接待で攻撃を3回的中させる。&lt;/Condition&gt;
    &lt;Image path="Images/Stargazer.png" side="Images/StargazerSide.png"/&gt;
    &lt;Stats HP="8" Break="5" Speed="2" SResist="1" PBResist="-1"/&gt;
    &lt;script&gt;Stargazer&lt;/script&gt;
    &lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;
  &lt;/Symbol&gt;
  &lt;Symbol id="2" position="Ear"&gt;
    &lt;Name&gt;夜明けの耳飾り&lt;/Name&gt;
    &lt;Description&gt;帰属上限 +2、速度ダイス +1、初期手札 +1、初期光 +1、初期最大光 +2。&lt;/Description&gt;
    &lt;Condition&gt;本編の接待1に参加するか、接待2に参加して勝利する。&lt;/Condition&gt;
    &lt;Reward stageId="1" packageId="@origin"/&gt;
    &lt;Reward stageId="2" packageId="@origin" requireVictory="true"/&gt;
    &lt;Stats PassiveCost="2" SpeedDice="1" StartHand="1" StartLight="1" MaxLight="2"/&gt;
  &lt;/Symbol&gt;
  &lt;Symbol id="3" position="Cheek"&gt;
    &lt;Name&gt;星のしるし&lt;/Name&gt;
    &lt;Description&gt;体力 +3&lt;/Description&gt;
    &lt;Condition&gt;ショップで全司書に解放する。&lt;/Condition&gt;
    &lt;Stats HP="3"/&gt;
  &lt;/Symbol&gt;
&lt;/BattleSymbols&gt;</code></pre>
<h3>接待の参加報酬と勝利報酬</h3>
<p><code>Symbol</code> の直下に <code>Reward</code> を置くと、接待終了時に条件を満たした司書が表象を取得します。「夜明けの耳飾り」は、本編の接待1なら勝敗を問わず、接待2なら勝利時に取得できます。どちらか一方で十分です。</p>
<ul>
<li><code>Reward</code> は空要素です。<code>stageId</code> に1以上の接待IDを指定します。接待の提供元を示す <code>packageId</code> は、省略すると表象の提供MOD、本編なら <code>@origin</code>、別のMODならそのWorkshop固有IDです。</li>
<li><code>requireVictory</code> の既定値は <code>false</code> です。勝利時だけ付与するには <code>true</code> を指定します。異なる接待の <code>Reward</code> は複数並べられます。同じ表象に同じ接待を指定できるのは1回です。</li>
<li>実際に出撃した司書が対象です。途中で死亡した司書も含み、控えのままの司書は対象外です。途中放棄・模擬戦・ページ探索バトルでは付与されません。新しく取得した表象は閉幕画面の各司書の欄に表示されます。</li>
</ul>
<p><code>Condition</code> は表示用の文言です。接待IDを指定する <code>Reward</code> と、戦闘中に独自条件を判定する <code>grantscript</code> は併用できます。いずれかの条件を満たすと接待終了時に1回だけ付与されます。</p>
<h3>識別子・部位・表示名</h3>
<ul>
<li><code>&lt;BattleSymbols version="1"&gt;</code> の直下に、表象ごとに <code>Symbol</code> を置きます。必須の <code>id</code> は提供MOD内で一意の整数（1～2147483647）です。セーブの照合に使うため、公開後も提供MODのWorkshop固有IDと表象の <code>id</code> を維持してください。</li>
<li>必須の <code>position</code> は <code>Eye</code>、<code>Nose</code>、<code>Cheek</code>、<code>Mouth</code>、<code>Ear</code>、<code>HairAccessory</code>、<code>Hood</code>、<code>Mask</code>、<code>Helmet</code> のいずれかです。</li>
<li><code>appearanceId</code> で、表示位置と大きさの基準にする同じ部位の本編戦闘表象IDを指定できます。能力値やスクリプトは引き継ぎません。省略時は同じ部位で外見があり、表示可能な正のIDの表象を一覧の先頭から探します。該当する外見がない場合は登録できません。</li>
<li><code>Name</code>（必須）、<code>Description</code>（効果説明）、<code>Condition</code>（取得条件の表示文）には文字列か言語別の子要素を指定します。言語別の場合はゲームの言語、<code>en</code>、最初の子要素の順に探します。日本語は <code>jp</code> です。</li>
</ul>
<h3>表象ごとのPNG画像</h3>
<p>ブラウザーで<a href="symbol-editor/index.html?lang=ja">戦闘表象の位置調整ツール</a>を開くと、正面と横向きの配置を試せます。画像は端末内で処理され、アップロードされません。</p>
<ol>
<li><code>Symbol</code> と同じ部位（<code>position</code>）を選びます。<code>appearanceId</code> を指定している場合は、同じIDを設定します。</li>
<li>余白を切り詰めた正面用の透過PNGを読み込みます。横向きに別の絵を使う場合は、そのPNGも読み込みます。ドラッグで位置と大きさを調整し、必要に応じて <code>scale</code>、<code>x</code>、<code>y</code> で微調整します。</li>
<li>生成された <code>&lt;Image .../&gt;</code> を <code>Symbols.xml</code> の対象の <code>Symbol</code> 直下に貼り付けます。既に <code>Image</code> がある場合は置き換えます。PNGは別途、出力されたパスに合わせてMOD内に配置してください。</li>
</ol>
<p>プレビューの顔の輪郭と、通常時の目（ID 0）の中心と高さを示す黒い楕円を目安に配置します。目のアイコンで表象を一時的に隠せます。髪や表情を含めた見え方はゲーム内で確認してください。</p>
<p>装着部位が「目」のときは「目に合わせる」で、PNGの中心を正面では両目の中点、横向きでは片目の中心に移動できます。この移動量はXMLに反映されます。表示用のズームと不透明度はXMLに影響しません。</p>
<p>パスはすべて <code>Symbols.xml</code> からの相対パスです。例えば <code>&lt;Image path="Images/Stargazer.png"/&gt;</code> の正面画像は提供MODの <code>BEPFTU.CustomBattleSymbol/Images/Stargazer.png</code> に置きます。</p>
<ul>
<li><code>path</code> は正面画像（必須）です。横向きの画像は <code>side</code>、一覧などのアイコンは <code>icon</code> で指定できます。省略した場合や読み込めない場合はそれぞれ正面画像を使います。</li>
<li>初期設定では本編の表象に画像の中心と幅を合わせます。<code>scale="1"</code> はその大きさに対する倍率です。<code>x="0"</code> と <code>y="0"</code> は本編の表象の幅を1とした移動量です。正の値で右、上に動きます。例えば <code>y="0.1"</code> で幅の10%だけ上に移動します。</li>
<li>横向きだけ調整するには <code>sideScale</code>、<code>sideX</code>、<code>sideY</code> を使います。省略した属性には正面の設定が適用されます。</li>
</ul>
<p><code>Image</code> を省略した場合や正面画像を読み込めない場合は、本編の表象の外見を使います。取得や能力値には影響しません。</p>
<h3>装備中の能力値</h3>
<p>任意の <code>Stats</code> は1つの空要素にまとめます。各属性は表象1つあたりの整数の補正値で、省略時は0です。装備中の表象の補正を合計してから基礎値に適用します。</p>
<table>
<thead><tr><th scope="col">属性</th><th scope="col">指定範囲</th><th scope="col">効果</th></tr></thead>
<tbody>
<tr><td><code>HP</code>、<code>Break</code></td><td>-9999～9999</td><td>体力、混乱抵抗値。表象による減少で開始時の値が1を下回らないようにします。</td></tr>
<tr><td><code>Speed</code></td><td>-99～99</td><td>速度の最小値と最大値を同時に変更します（基礎値1～99）。</td></tr>
<tr><td><code>SpeedDice</code></td><td>-9～9</td><td>速度ダイスの基礎個数を変更します（1～10個）。パッシブや感情レベルなどの増減はその後に適用します。</td></tr>
<tr><td><code>PassiveCost</code></td><td>0～999</td><td>通常帰属と拡張帰属の上限をそれぞれ増やします。変更後にどちらかが上限を超える場合、表象やコアページの取り外し・交換はできません。</td></tr>
<tr><td><code>StartHand</code></td><td>-9～9</td><td>初期手札のドロー枚数を変更します（最小0枚）。デッキ残数や手札上限も適用されます。</td></tr>
<tr><td><code>StartLight</code>、<code>MaxLight</code></td><td>-12～12</td><td>初期光（基礎値0～13）と初期最大光（基礎値1～13）を別々に変更します。開始時の光はその時点の最大光までです。</td></tr>
<tr><td><code>Resist</code></td><td>-5～5</td><td>体力・混乱ダメージの斬撃・貫通・打撃、全6種に共通の耐性補正です。</td></tr>
<tr><td><code>SResist</code>、<code>PResist</code>、<code>HResist</code></td><td>-5～5</td><td>体力ダメージの斬撃・貫通・打撃耐性を個別に指定します。</td></tr>
<tr><td><code>SBResist</code>、<code>PBResist</code>、<code>HBResist</code></td><td>-5～5</td><td>混乱ダメージの斬撃・貫通・打撃耐性を個別に指定します。</td></tr>
</tbody>
</table>
<p>個別の耐性指定は同じ表象の <code>Resist</code> を上書きします。例えば <code>&lt;Stats Resist="1" PBResist="-1" HResist="0"/&gt;</code> は、混乱の貫通耐性を1段階下げ、体力の打撃耐性は変えず、残り4種を1段階上げます。耐性は <code>Weak</code> から <code>Immune</code> の範囲で変化し、ステータスでは上昇を青、低下を赤で表示します。</p>
<h3>取得条件と装着効果のスクリプト</h3>
<p>次の2要素はどちらも任意です。<code>Symbol</code> の直下に小文字で書き、それぞれ異なるクラス名で複数指定できます。<a href="#api-symbols">取得判定と装着効果のC#作例</a>に両方の実装があります。</p>
<ul>
<li><code>&lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;</code> は、表象をまだ所持していない司書の取得条件を <code>BEPCustomBattleSymbol_ObserveStars</code> で判定します。作例では舞台をまたいで的中回数を数え、3回目に <code>TryQueueReward()</code> で獲得を予約します。勝利も必要なら <code>TryQueueReward(requireVictory: true)</code> とします。</li>
<li><code>&lt;script&gt;Stargazer&lt;/script&gt;</code> は、装着中に <code>BEPCustomBattleSymbol_Stargazer</code> を通常の戦闘表象と同じタイミングで呼びます。作例では幕開始時にクイックを1得ます。</li>
</ul>
<p>提供MODの <code>Assemblies/</code> から読み込まれたDLLに、<code>BEPCustomBattleSymbol_</code> と指定名を連結した公開クラスを用意します。名前空間を除いたクラス名が大文字・小文字まで一致する型は1つだけにします。<code>PassiveAbilityBase</code> を継承する非ジェネリック具象クラスに、引数なしの公開コンストラクターが必要です。取得判定には <code>PassiveAbilityBase</code> の派生クラス <code>BattleSymbolGrantScript</code> を継承すると、表象IDを指定せずに予約できます。</p>
<p>別のイベントからは <code>BattleSymbols.TryQueueReward(unit, id)</code> で閉幕時の報酬を予約し、<code>BattleSymbols.TryGrant(librarian, id)</code> で即時付与できます。</p>
<h3>同梱の3種類を自作MODに追加する</h3>
<ol>
<li><code>Examples/CustomBattleSymbol/</code> から <code>BEPFTU.CustomBattleSymbol/</code> を画像ごと自作MODの直下にコピーします。既に <code>Symbols.xml</code> があれば <code>Symbol</code> を追記し、IDの重複を避けます。</li>
<li>表象1には <code>Stargazer.cs.txt</code> を <code>Stargazer.cs</code> として自作MODのプロジェクトに追加し、<a href="#api-symbols">必要なDLLを参照してビルド</a>します。生成したDLLを自作MODの <code>Assemblies/</code> に置きます。</li>
<li>表象3には同じ作例内の <code>BEPFTU.Shop/Products.xml</code> をコピーします。既存のファイルがあれば <code>Product</code> だけを追記します。表象のIDを変えた場合は商品の <code>itemId</code> も合わせます。</li>
</ol>
<p>表象が表示されないときは、ログで <code>[BEPFTU.CustomBattleSymbol]</code> と対象のIDを探します。範囲外の能力値、未知の <code>Stats</code> 属性、スクリプトの未検出や重複があると、その表象は登録されません。</p>
`
  },
  {
    id: "xml-accessories",
    title: "装備品と敵デッキ",
    html: `
<p><code>BEPFTU.Shop/Accessories.xml</code> で装備品を定義し、自作MODのDLLで効果を実装します。次の例は本編の「喰らいつく」（101004）の画像を使い、装備者の最大体力を3増やします。<a href="#api-accessories">C#の例 <code>BEPAccessories_Lens</code></a> を自作MODに組み込むと、<code>&lt;Script&gt;Lens&lt;/Script&gt;</code> で呼び出せます。</p>
<pre><code>&lt;LibraryShop version="1"&gt;
  &lt;Accessory id="701" rarity="Rare"&gt;
    &lt;Chapter&gt;3&lt;/Chapter&gt;
    &lt;Name&gt;&lt;jp&gt;工房のレンズ&lt;/jp&gt;&lt;en&gt;Workshop Lens&lt;/en&gt;&lt;/Name&gt;
    &lt;Description&gt;&lt;jp&gt;最大体力 +3&lt;/jp&gt;&lt;en&gt;Max HP +3&lt;/en&gt;&lt;/Description&gt;
    &lt;Artwork packageId="@origin" cardId="101004"/&gt;
    &lt;Script&gt;Lens&lt;/Script&gt;
  &lt;/Accessory&gt;
&lt;/LibraryShop&gt;</code></pre>
<p><code>rarity</code> は <code>Common</code>、<code>Uncommon</code>、<code>Rare</code>、<code>Unique</code> などゲームのレア度です。<code>Chapter</code> は1～7、既定1。<code>Name</code> と <code>Description</code> は必須で、文字列、言語別子要素、<code>textId</code> に対応します。必須の <code>Artwork</code> は <code>cardId</code> と任意の <code>packageId</code> で既存ページを参照します。</p>
<p><code>Script</code> には <code>BEPAccessories_</code> に続くクラス名部分を記入します。省略時は装備品ID。提供MODの <code>Assemblies/</code> 以下で読み込まれる公開具象型が <code>BEPLibraryShop.AccessoryEffect</code> を継承し、引数なしの公開コンストラクターを持つ必要があります。ショップで販売するときは別途 <code>Products.xml</code> に <code>kind="Accessory" itemId="701"</code> の商品を登録します。</p>
<h3>敵デッキへの装着</h3>
<pre><code>&lt;Accessory&gt;701&lt;/Accessory&gt;</code></pre>
<p>敵デッキXMLの <code>/DeckXmlRoot/Deck</code> に1つだけ追加します。<code>701</code> は同じMOD内の装備品IDです。別MODの装備品を使う場合は <code>&lt;Accessory Pid="other.mod"&gt;701&lt;/Accessory&gt;</code> と書き、提供元のIDと装備品番号を指定します。</p>
`
  }
];
