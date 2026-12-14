// Public XML authoring reference. Keep section IDs in sync across languages.
window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["xml-ja"] = [
  {
    id: "xml-layout",
    title: "設定ファイルの配置",
    html: `
<p>設定を追加するMODの <code>StageModInfo.xml</code> と同じ階層に、使う機能のフォルダを作成します。たとえばショップの商品だけを追加するMODなら、用意するファイルは <code>BEPFTU.Shop/Products.xml</code> です。</p>
<table>
<thead><tr><th scope="col">ファイル（MOD直下から）</th><th scope="col">追加するもの</th></tr></thead>
<tbody>
<tr><td><code>BEPFTU.ExtraMenu/Buttons.xml</code></td><td>拡張メニューのボタン</td></tr>
<tr><td><code>BEPFTU.ExtraManual/Manual.xml</code></td><td>F1マニュアルのカテゴリとページ</td></tr>
<tr><td><code>BEPFTU.ExtraHand/ExtendedHands.xml</code></td><td>追加手札の種類</td></tr>
<tr><td><code>BEPFTU.CustomReceptionLine/StoryLines.xml</code></td><td>章の切り替えボタンと独自接待マップ</td></tr>
<tr><td>接待定義XML（例 <code>Data/StageInfo.xml</code>）</td><td><a href="#xml-reception-list">「招待一覧」から接待を隠す</a></td></tr>
<tr><td><code>BEPFTU.PageAppend/Pages.xml</code></td><td>敵用の追記ページ</td></tr>
<tr><td><code>BEPFTU.PageAppend/EnemyAttributions.xml</code></td><td>敵ユニットへのパッシブ帰属</td></tr>
<tr><td><code>BEPFTU.PageAppend/StageRules.xml</code></td><td>接待ごとの出撃制限</td></tr>
<tr><td><code>BEPFTU.Raid/Raids.xml</code></td><td>レイド一覧の接待と報酬ルール</td></tr>
<tr><td><code>BEPFTU.Shop/Products.xml</code></td><td>商品・価格・購入条件</td></tr>
<tr><td><code>BEPFTU.Shop/Accessories.xml</code></td><td>装備品と効果スクリプト</td></tr>
</tbody>
</table>
<p>ページのキーワードとダイス属性、<a href="#xml-animation">攻撃ダイスの演出を指定するActionScript</a> は、ゲームに登録するバトルページXMLに記入します。敵デッキの装備品もデッキXMLに記入します。旧MOD専用の設定フォルダを使っている場合は上記の配置に移してください。</p>
<h3>ゲームで読み込む</h3>
<p>Device Of Hermes、B.E.P Fairy Tech Util（<code>bep.fairytechutil</code>）、コンテンツMODの順に有効化します。図書館で <kbd>N</kbd> →「使用機能設定」を開き、利用する機能を選んでゲームを再起動します。綴りと大文字小文字を保ち、例のID・画像・スクリプトは自分のMODに実在するものに置き換えてください。</p>
`
  },
  {
    id: "xml-features",
    title: "機能一覧と保存先",
    html: `
<p>統合MODの <code>BEPFTU.Base/Features.xml</code> が機能IDとDLLを結び付けます。Baseはこの一覧から選択済みの機能を依存順に起動します。コンテンツMODには利用する機能の設定XMLを同梱します。</p>
<h3>同梱一覧の抜粋</h3>
<pre><code>&lt;Feature id="PageAppendReception" dll="BEPFTU.PageAppendReception.dll"
         requires="PageAppend" jp="ページ合成連戦" en="Inscribed receptions"/&gt;</code></pre>
<p>ルートは <code>&lt;Features version="1"&gt;</code>。各 <code>Feature</code> の <code>id</code> と <code>dll</code> は一意で、<code>jp</code> と <code>en</code> は設定画面の表示名です。<code>required</code> は既定で <code>false</code>。<code>requires</code> は空白またはカンマ区切りの機能IDです。Base・ExtraMenuは必須で、ExtraManualはExtraMenuに、PageAppendReceptionはPageAppendに依存します。</p>
<p><code>RuinaDuelPatch</code> は2つの任意属性を使います。<code>hidden="true"</code> は設定画面に項目を表示せず、ユーザーごとの選択も保存しません。<code>requiresMod="RuinaDuel"</code> は、Workshopの固有IDが <code>RuinaDuel</code> と大文字・小文字まで一致するMODが有効な場合に限り、この機能を読み込みます。</p>
<p>SimulationBattleはExtraMenuに依存します。<a href="#play-exploration">ページ探索バトル</a>（PageExplorationBattle）にはExtraMenu、ExtraDice、ExtraKeywordが必要です。プレイ中の操作は<a href="#play-start">機能説明</a>を参照してください。</p>
<h3>探索用の生成設定</h3>
<p>統合MOD内の <code>BEPFTU.PageExplorationBattle/</code> にある <code>Dice.xml</code>、<code>PageEffects.xml</code>、<code>DiceEffects.xml</code> は、それぞれダイス、ページ効果、ダイス効果の候補です。<code>MinRarity="Rare"</code> は限定以上、<code>MinRarity="Unique"</code> は芸術限定です。設定を変更して再起動すると、新しく生成するページに反映されます。<a href="https://github.com/Aoinasuko/LoR_BEPFairyTechUtil/blob/main/Modules/PageExplorationBattle/Assets/BEPFTU.PageExplorationBattle/README.ja.md">生成ポイントと効果の設定例を見る ↗</a></p>
<p>3ファイルの各 <code>&lt;Die&gt;</code> と <code>&lt;Effect&gt;</code> に <code>Weight</code> を指定できます。同じ抽選に参加する候補同士の相対的な重みです。省略時は1、<code>0.5</code> ならその半分、<code>0</code> なら抽選対象外です。</p>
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
<h3>ユーザー設定と進行記録</h3>
<p>全22モジュールのうち、設定画面には21項目が並びます。<a href="#play-record"><code>Record</code></a> と <code>DevAnimationEditer</code> は <code>defaultEnabled="false"</code> で初期状態はオフです。この属性を省くと既定はオンです。旧版の設定に項目がない場合も既定値を使います。</p>
<p>プレイヤーが変更した次回起動時の選択はゲームの保存先 <code>B.E.P Fairy Tech Util/Base/Features.xml</code> に記録されます。機能別のセーブは <code>BattleFormation</code>、<code>PageAppend</code>、<code>PageExplorationBattle</code>、<code>Raid</code>、<code>Shop</code>、<code>Story</code> に保存されます。Windowsの標準の親フォルダは <code>%USERPROFILE%/AppData/LocalLow/Project Moon/LibraryOfRuina/</code> です。</p>
`
  },
  {
    id: "xml-menu",
    title: "拡張メニューボタン",
    html: `
<p><code>BEPFTU.ExtraMenu/Buttons.xml</code> に、押したときに実行するメソッドを登録します。次の例では提供MODの <code>ExampleMod.dll</code> に <code>ExampleMod.LibraryActions</code> を実装します。</p>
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
<pre><code>&lt;ExtendedHand Type="archive" Pid="example.mod"/&gt;</code></pre>
<p><code>Id</code> はコロンを含まないローカル名です。APIで参照するIDは <code>example.mod:archive</code>。ページと手札が同じMODなら <code>Pid</code> は省略できます。<code>Tint</code> は <code>#RRGGBB</code> / <code>#RRGGBBAA</code>（既定は白）、<code>Icon</code> は任意の画像パスです。<code>Name</code> を省くとローカル名を表示します。</p>
<p><code>CanPlay</code>（使用）は既定で真。<code>CanChoose</code>（択一）と <code>CanIncinerate</code>（焼却）は省略時に <code>CanPlay</code> を継承します。<code>&lt;Script&gt;Archive&lt;/Script&gt;</code> を追加すると、<code>BEPKeywordSet.BEPExtraHand_Base</code> を継承する公開具象型 <code>BEPExtraHand_Archive</code>（引数なしの公開コンストラクター）を解決します。追憶の待機には次項の <code>Recollection</code> を使います。</p>
`
  },
  {
    id: "xml-keywords",
    title: "バトルページのキーワード",
    html: `
<p>ExtraKeywordは、ゲームに登録したバトルページXML（例 <code>Data/CardInfo.xml</code>）の <code>/DiceCardXmlRoot/Card</code> を読みます。以下を既存の <code>Card ID="…"</code> の直下に追加します。</p>
<table>
<thead><tr><th scope="col">指定例</th><th scope="col">動作</th></tr></thead>
<tbody>
<tr><td><code>&lt;Recollection Wait="2"/&gt;</code></td><td>使用した1枚が2幕後の幕開始時に戻ります。Waitは正の整数。追加手札を有効にすると追憶手札で待機を確認できます。</td></tr>
<tr><td><code>&lt;Choice ID="102"/&gt;</code></td><td>択一。Tabで指定したページ面へ切り替えます。双方向にするには相手側にも元ページへのChoiceを指定します。</td></tr>
<tr><td><code>&lt;Incineration Cost="1" Script="Burn"/&gt;</code></td><td>焼却時に光を支払って捨て、指定した自己能力を実行します。Costは0以上（既定0）、Scriptは任意の自己能力名。</td></tr>
<tr><td><code>&lt;Evolution Uses="3" ID="103"/&gt;</code></td><td>同じ1枚を指定回数使うと、次の幕の開始時に指定した進化先が手札に入ります。Usesは正の整数。</td></tr>
<tr><td><code>&lt;GroupCombat Count="1"/&gt;</code></td><td>メイン対象に加えて最大Count体の相手と交戦します。Countは正の整数。</td></tr>
<tr><td><code>&lt;Banned/&gt;</code></td><td>禁書属性。各デッキに装着できる禁書バトルページは合計1枚です。ゲームのKeyword要素にBEPBannedを指定する方法もあります。</td></tr>
</tbody>
</table>
<p><code>Choice</code> と <code>Evolution</code> の <code>ID</code> は0以上で、元のページと異なる登録済みのページを指定します。任意の <code>Pid</code> は省略時に提供MOD、本編なら <code>@origin</code> です。焼却で独自処理を行う場合は <code>Incineration_Ability.OnIncinerate</code> で実装できます。</p>
<p>瞬発は <code>Keyword_Utilities.AddInstantNextScene</code>、毒は <code>Keyword_Utilities.AddPoison</code> で付与します。ページに毒の説明を表示するには <code>&lt;Keyword&gt;BEPPoison&lt;/Keyword&gt;</code> を追加します。</p>
<h3>キーワード説明が5件以上あるページ</h3>
<p>「使用機能設定」の「キーワード説明修正」（<code>FixKeywordDesc</code>）を有効にすると、バトルページのキーワード説明を1列に4件ずつ表示します。5件目は2列目、9件目は3列目の先頭に並びます。「追加キーワード」とは独立して切り替えられ、専用のXML設定は不要です。</p>
`
  },
  {
    id: "xml-dice",
    title: "追加ダイスとコイン",
    html: `
<p>ExtraDiceでは、登録済みのバトルページの <code>BehaviourList/Behaviour</code> に属性を付けます。次は <code>Card</code> の子要素の例です。最初のコインは基礎威力5から始まり、表なら補正前8、裏なら5です。</p>
<pre><code>&lt;BasePower Value="5"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="1" Dice="6" Type="Atk" Detail="Slash" Motion="J" Coin="+3"/&gt;
  &lt;Behaviour Min="2" Dice="5" Type="Def" Detail="Guard" Motion="G" Retain="true"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<table>
<thead><tr><th scope="col">属性</th><th scope="col">適用と意味</th></tr></thead>
<tbody>
<tr><td><code>Retain="true"</code></td><td>攻撃・防御ダイス。マッチ勝利または攻撃的中後に保持され、同じ幕の後続のマッチ・被一方攻撃で使います。</td></tr>
<tr><td><code>Linked="true"</code></td><td>同じ幕に後から振る味方の連結ダイスが、それまでに振った味方の連結ダイスの効果を引き継ぎます。</td></tr>
<tr><td><code>Guaranteed="true"</code></td><td>通常の相手とのマッチに出目に関わらず勝利します。必勝同士や広域攻撃では通常の判定です。</td></tr>
<tr><td><code>Subtract="true"</code></td><td>攻撃ダイス。マッチに勝つと相手の出目を引いた値（最低1）で的中します。</td></tr>
<tr><td><code>Void="true"</code></td><td>虚無ダイス。他の特殊ダイス属性より優先されます。出目は補正後も1で、ダイス効果は付与できません。ページや使用者自身の効果は有効です。</td></tr>
<tr><td><code>Coin="-2"</code></td><td>符号付き整数。表は指定値を加算、裏は0を加算。基準は直前の補正前の出目で、前のダイスがなければ0です。</td></tr>
<tr><td><code>Coin="+2" Resonance="true"</code></td><td>共鳴コイン。通常コインの表で同じ幕に自陣営が蓄積した威力を利用します。</td></tr>
</tbody>
</table>
<p>真偽属性は小文字の <code>true</code> で指定します。<code>BasePower Value</code> は整数で、ページで最初に振るコインの基準値を上書きします。</p>
<h3>的中時に相手のダイスを虚無ダイスに変える</h3>
<p>テスト用ページ「虚無の爪」は、斬撃ダイスに <code>Script="BEPVoidClaw"</code> を指定します。的中すると、相手のページのダイスがすべて、この接待の間だけ虚無ダイスになります。斬撃自体に <code>Void="true"</code> を付けると的中時の効果も失われます。</p>
<pre><code>&lt;Spec Range="Near" Cost="0"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="3" Dice="5" Type="Atk" Detail="Slash" Motion="J" Script="BEPVoidClaw"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<p>ほかの種類への変更や、ダイスを1個だけ変更する方法は<a href="#api-dice">ダイスのC# API</a>を参照してください。</p>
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
<p>例えば「蒼の連斬」を <code>AzureFlurry.cs</code> として出力した場合は、近距離ページの攻撃ダイス1個に <code>ActionScript="AzureFlurry"</code> を指定します。5回の斬撃はこのダイス1個の演出です。</p>
<h2>遠距離ページをC#で新規作成する</h2>
<p>「遠距離攻撃」で出力したクラスには <code>CreatePage</code> も含まれます。「蒼の光条」を <code>AzureRay.cs</code> として出力した例です。パッケージID、未使用のページ番号、ページ名、アートワーク名を自分のMODに合わせます。</p>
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
<p><code>BEPFTU.CustomReceptionLine/StoryLines.xml</code> で既存の接待を独自マップに並べます。次の例は第2章のタイトル左に入口を置き、MODの本1を入手すると開きます。接待101をこのラインでクリアすると102が遊べます。</p>
<pre><code>&lt;StoryLines version="1"&gt;
  &lt;Line id="archive" title="@example.Archive" description="@example.ArchiveIntro"&gt;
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
<h3>セーブと実例</h3>
<p>ゲーム保存時に <code>B.E.P Fairy Tech Util/Story/slot-&lt;番号&gt;/&lt;リビジョン&gt;.xml</code> に勝利回数と本による解放状態を保存します。提供MODのIDと <code>Line id</code> は更新後も維持してください。別PCにはゲームセーブと <code>Story</code> を一緒にコピーします。旧ストーリーの進行は新規に始まります。配布版の <code>Examples/CustomReceptionLine/StoryLines.xml</code> にはFairy Techの7接待の設定を収録しています。</p>
`
  },
  {
    id: "xml-pages",
    title: "敵の追記ページ",
    html: `
<p><code>BEPFTU.PageAppend/Pages.xml</code> に素材の組み合わせを登録すると、敵デッキから専用のIDで参照できます。この例では本編の2枚を使い、素材の1番目のダイス効果を土台の1番目のダイスに追記します。</p>
<pre><code>&lt;PageAppend version="1"&gt;
  &lt;Page id="1" mode="append" baseDie="1" materialDie="1"&gt;
    &lt;Name textId="example.InscribedSlash"&gt;Inscribed Slash&lt;/Name&gt;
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
<p><code>Page id</code> は正の整数で提供MOD内で一意。<code>append</code> と <code>replace</code> のダイス番号は1始まりです。土台・素材とも既存の未追記ページを指定し、素材のコストは土台以下にします。<code>Name</code> を省略すると土台と素材の名前が使われます。<code>Pid</code> の既定は提供MODです。</p>
<h3>敵デッキから参照する</h3>
<pre><code>&lt;Card Pid="@example.mod.pageappend"&gt;1&lt;/Card&gt;</code></pre>
<p>提供MODが <code>example.mod</code> の場合の、ゲームの敵デッキ <code>Deck</code> 内の書式です。任意依存の素材には <code>Page</code> 内に <code>&lt;Requires&gt;&lt;Mod&gt;other.mod&lt;/Mod&gt;&lt;/Requires&gt;</code> を加えると、列挙したMODがすべて有効な場合だけレシピを登録します。</p>
`
  },
  {
    id: "xml-attributions",
    title: "敵のパッシブ帰属",
    html: `
<p><code>BEPFTU.PageAppend/EnemyAttributions.xml</code> は敵ユニットのIDに帰属を設定します。例では提供MODの敵1に、本編の小夜のコアページからパッシブを1件付与します。</p>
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
`
  },
  {
    id: "xml-stage-rules",
    title: "接待のページ使用制限",
    html: `
<p><code>BEPFTU.PageAppend/StageRules.xml</code> で、特定の接待に出撃できる司書の装備を制限します。強化赤い霧と同じ例では、提供MODのステージ1で通常の合成コアページ・禁書の合成コアページの両方を制限します。</p>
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
<p>上記は後続の <code>Raid</code>（例 <code>stageId="2"</code>）の直下に追加します。<code>Clear</code> はすべてのレイドでの勝利が必要で、<code>packageId</code> の既定はこのレイドの提供MODです。自分自身は条件にできません。通常の接待解放条件は <code>requireStageOpen</code> で扱います。</p>
`
  },
  {
    id: "xml-products",
    title: "ショップの商品・解放条件",
    html: `
<p><code>BEPFTU.Shop/Products.xml</code> は「何を、いくらで、何回買えるか」を設定します。この例は第3章以降、本編の指定バトルページを一度売却すると、提供MODのバトルページ101を500で2回まで購入できます。</p>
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
<tr><td><code>kind</code></td><td>BattlePage（バトルページ）、KeyPage（コアページ）、Accessory（装備品）のいずれか。販売対象は該当カタログに登録します。</td></tr>
<tr><td><code>price / purchaseLimit</code></td><td>priceは1以上の整数。任意のpurchaseLimitは1以上で、省略すると回数無制限です。</td></tr>
<tr><td><code>Unlock</code></td><td>任意で1件。chapter（1～7）とgameClear="true"（本編クリア）で表示条件を設定。SoldBattlePageを複数記述すると、すべてのページを売却した後で購入できます。</td></tr>
</tbody>
</table>
`
  },
  {
    id: "xml-accessories",
    title: "装備品と敵デッキ",
    html: `
<p><code>BEPFTU.Shop/Accessories.xml</code> で装備品を定義し、提供MODのDLLで効果を実装します。次の例では本編バトルページ101004のアートを使い、<code>BEPAccessories_ArchivePin</code> の効果を装備品701に結び付けます。</p>
<pre><code>&lt;LibraryShop version="1"&gt;
  &lt;Accessory id="701" rarity="Rare"&gt;
    &lt;Chapter&gt;3&lt;/Chapter&gt;
    &lt;Name&gt;&lt;jp&gt;記録のピン&lt;/jp&gt;&lt;en&gt;Archive Pin&lt;/en&gt;&lt;/Name&gt;
    &lt;Description&gt;&lt;jp&gt;工房製の徽章。&lt;/jp&gt;&lt;en&gt;A pin from the workshop.&lt;/en&gt;&lt;/Description&gt;
    &lt;Artwork packageId="@origin" cardId="101004"/&gt;
    &lt;Script&gt;ArchivePin&lt;/Script&gt;
  &lt;/Accessory&gt;
&lt;/LibraryShop&gt;</code></pre>
<p><code>rarity</code> は <code>Common</code>、<code>Uncommon</code>、<code>Rare</code>、<code>Unique</code> などゲームのレア度です。<code>Chapter</code> は1～7、既定1。<code>Name</code> と <code>Description</code> は必須で、文字列、言語別子要素、<code>textId</code> に対応します。必須の <code>Artwork</code> は <code>cardId</code> と任意の <code>packageId</code> で既存ページを参照します。</p>
<p><code>Script</code> には <code>BEPAccessories_</code> に続くクラス名部分を記入します。省略時は装備品ID。提供MODの <code>Assemblies/</code> 以下で読み込まれる公開具象型が <code>BEPLibraryShop.AccessoryEffect</code> を継承し、引数なしの公開コンストラクターを持つ必要があります。ショップで販売するときは別途 <code>Products.xml</code> に <code>kind="Accessory" itemId="701"</code> の商品を登録します。</p>
<h3>敵デッキへの装着</h3>
<pre><code>&lt;Accessory Pid="example.mod"&gt;701&lt;/Accessory&gt;</code></pre>
<p>敵デッキXMLの <code>/DeckXmlRoot/Deck</code> に1つだけ追加します。<code>Pid</code> を省くとデッキを提供するMODを参照します。対象の装備品が登録済みで、効果クラスを読み込めることを確認してください。</p>
`
  }
];
