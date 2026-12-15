window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["api-ja"] = [
  {
    id: "api-integration", title: "DLLの参照方法",
    html: `<p>自作MODでC#スクリプトを使う場合は、ゲームのインストール先にある <code>LibraryOfRuina_Data/Managed/Assembly-CSharp.dll</code> と、利用する機能のDLLをプロジェクトの参照に追加します。Unityの型を使う場合は、同じ <code>Managed</code> フォルダから <code>UnityEngine.CoreModule.dll</code> など必要なDLLも参照します。</p>
<table><thead><tr><th>Utilの配布フォルダからの参照先</th><th>用途</th></tr></thead><tbody>
<tr><td><code>Assemblies/HermesAssemblies/BEPFTU.Base.dll</code></td><td>機能の有効状態、保存先、保存用の代替ページの判定、共鳴イベントの共通型。</td></tr>
<tr><td><code>Features/&lt;機能ID&gt;/BEPFTU.&lt;機能ID&gt;.dll</code></td><td>ExtraMenuと各任意機能。<code>&lt;機能ID&gt;</code> の2か所に<a href="#xml-features">機能一覧</a>のIDをそのまま入れます。追加手札なら <code>Features/ExtraHand/BEPFTU.ExtraHand.dll</code> です。</td></tr>
</tbody></table>
<p>参照の「ローカルにコピー」を無効にし、自作MODの <code>Assemblies</code> に自分のDLLを入れます。Device Of HermesがBaseを初期化し、Baseが選択された機能を登録します。導入説明には必要な機能と、Utilの後に自作MODを読み込むことを記載してください。</p>
<p><code>LorId</code>、<code>BattleUnitModel</code>、<code>DiceCardAbilityBase</code> などはゲーム本体の型です。Utilの型は名前空間とDLL名が異なることがあります。例えば <code>BEPKeywordSet.DiceUtilities</code> の参照先は <code>BEPFTU.ExtraDice.dll</code> です。</p>
<p>以下の例の <code>example.mod</code> は提供MODのパッケージIDに置き換えます。XMLのパスは、配布版の例と明記したものを除き、自作MODのルートからの相対パスです。組み込みの効果をXMLから使うだけなら自作DLLは不要です。C#のメソッドだけを示した例は、自作MODのクラス内に追加してください。</p>`
  },
  {
    id: "api-base", title: "機能の使用状態と保存先",
    html: `<p>Baseの初期化後に <code>BEPFTU.Base.Features</code> から機能の状態を取得できます。<code>IsActive(id)</code> は今回の起動で登録できたか、<code>IsEnabled(id)</code> は次回の起動に向けて選択されているかを返します。設定変更後や読み込み失敗時には、両者が異なることがあります。</p>
<pre><code>bool diceAvailable = BEPFTU.Base.Features.IsActive("ExtraDice");</code></pre>
<p><code>All</code> は<a href="#xml-features">全機能</a>の <code>Feature</code> を、<code>Visible</code> は使用機能設定に表示する項目だけを返します。各項目の <code>Id</code>、<code>Dll</code>、<code>Japanese</code>、<code>English</code> で機能を識別できます。<code>Required</code> は必須、<code>DefaultEnabled</code> は初期設定、<code>Hidden</code> は設定画面での非表示、<code>RequiresMod</code> は起動に必要な外部MODのIDを表します。</p>
<p><code>Active</code> は今回登録できた機能IDの一覧です。<code>SetEnabled(string id, bool enabled)</code> は表示されている任意機能の次回用の選択を依存関係と一緒に保存します。BaseとExtraMenuは必須です。任意のDLLがない場合にも読み込むコードでは、そのDLL固有の型を別のメソッドやクラスに分けてください。</p>
<p>ページ探索中かどうかは <code>BEPFTU.Base.ExplorationServices.Active</code> で判定します。探索機能自体の有効・無効は <code>Features.IsActive("PageExplorationBattle")</code> で調べます。たとえば<a href="#play-favorite-folder">お気に入りフォルダ</a>は、前者を使って本編と探索の登録先を分けています。</p>
<p><code>BEPFTU.Base.ModPaths.PackageId</code> は <code>bep.fairytechutil</code>、<code>ModRoot</code> はインストール済みUtilのルートです。<code>SaveFolder(string feature)</code> にフォルダ名を1つ渡すと、ゲームプロファイルの <code>B.E.P Fairy Tech Util</code> 配下にフォルダを作成して絶対パスを返します。<code>LegacyCopy(sourceFile, feature, destinationFileName)</code> はコピー元が存在し、コピー先が未作成の場合にファイルを移行します。外部MOD独自のデータには固有のフォルダ名を使います。</p>
<h3>保存用の代替ページを見分ける</h3>
<p>素材や提供機能を利用できないとき、元のIDを保持した代替ページが返ることがあります。素材を選ぶ処理では、取得したバトルページの定義を <code>BEPFTU.Base.PageProtection.IsBlank(card)</code> に、コアページの定義を <code>BEPFTU.Base.PageProtection.IsBroken(book.ClassInfo)</code> に渡します。<code>true</code> の場合は候補から除外し、元のページを復元できるよう保存済みのIDを残してください。</p>`
  },
  {
    id: "api-menu", title: "拡張メニューのコールバック",
    html: `<p><a href="#xml-menu">拡張メニューのXML例</a>にある「記録帳」ボタンで、プレイヤーが作った合成バトルページの種類数を表示します。<code>BEPFTU.Base.dll</code> と <code>BEPFTU.PageAppend.dll</code> を参照し、自作MODのDLLに次のクラスを追加します。</p>
<pre><code>namespace ExampleMod
{
    public static class LibraryActions
    {
        public static bool CanOpenLedger() =&gt;
            BEPFTU.Base.Features.IsActive("PageAppend") &amp;&amp; UI.UIAlarmPopup.instance != null;

        public static void OpenLedger()
        {
            int count = BEPPageAppend.PageInscriptionApi.GetCreatedPages().Count;
            UI.UIAlarmPopup.instance.SetAlarmText("合成バトルページの種類数 " + count);
        }
    }
}</code></pre>
<pre><code>&lt;Action assembly="ExampleMod" type="ExampleMod.LibraryActions"
        method="OpenLedger" visibleWhen="CanOpenLedger" /&gt;</code></pre>
<p><code>BEPFTU.ExtraMenu/Buttons.xml</code> の <code>Button</code> 内に、この <code>Action</code> を置きます。<code>assembly</code> の <code>ExampleMod</code> はボタンを提供するMODのアセンブリ名（拡張子なし）、<code>type</code> は名前空間を含む公開型名に置き換えます。クラス名やメソッド名を変更するときはXMLの指定も揃えてください。</p>
<p><code>method</code> はその型に宣言した引数なしの <code>public static void</code>、任意の <code>visibleWhen</code> は同じ型に宣言した引数なしの <code>public static bool</code> です。表示判定はメニューを開くときとボタンを押すときに呼ばれるため、状態を変更せず結果だけを返します。</p>
<p>内蔵画面を開く公開メソッドには <code>BEPSaveBattleFormation.ExMenuActions.Open()</code>、<code>BEPPageAppend.ExMenuActions.OpenInscription()</code> と <code>OpenCoreFusion()</code>、<code>BEPRaidBattle.ExMenuActions.OpenRaids()</code>、<code>BEPLibraryShop.ExMenuActions.OpenShop()</code> があります。対象機能が有効な状態で、各クラスの <code>IsAvailable()</code> から現在のゲーム画面で開けるかを確認できます。追加マニュアルの内容はXMLで登録します。</p>
<p><a href="#play-sparring">模擬戦</a>は <code>BEPFTU.SimulationBattle.MenuActions.Open()</code> で階の選択画面を開きます。<code>BEPFTU.PageExplorationBattle.MenuActions.Toggle()</code> は<a href="#play-exploration">探索</a>の開始と本編への復帰を切り替えます。両クラスとも <code>IsAvailable()</code> を呼び出してから利用してください。</p>
<p>図書館で使えるほかの画面は <code>BEPFTU.BattlePageDescSize.Entry.Open()</code>（<a href="#play-page-size">説明サイズ</a>）、<code>BEPFTU.Record.Gallery.Open()</code>（<a href="#play-record">録画一覧</a>）、<code>BEPFTU.DevAnimationEditer.AnimationEditorInitializer.Open()</code>（<a href="#play-animation">アニメーション編集</a>）です。各機能が起動済みでほかのポップアップが閉じているときに呼び出します。</p>`
  },
  {
    id: "api-hands", title: "追加手札のスクリプトとページ移動",
    html: `<p><code>BEPFTU.ExtraHand.dll</code> を参照します。<a href="#xml-hands">追加手札のXML例</a>では、手札「記録」の <code>Hand Id</code> が <code>archive</code> です。APIで使う <code>example.mod:archive</code> のコロンの前を手札の提供MODのパッケージIDに、後ろを手札の <code>Id</code> に置き換えます。</p>
<p><code>BEPKeywordSet.ExtendedHand_Catalog.Find(id)</code> は手札の定義、<code>GetDefaultHand(LorId)</code> はページに割り当てた手札IDを返します。登録がなければどちらも <code>null</code> です。</p>
<p><code>ExtendedHand_Runtime.MoveTo</code> は実体のページとその状態を保ったまま移動します。<code>AddNew</code> はページIDから戦闘用の実体を生成し、失敗時はnullを返します。<code>GetPages</code> は速度ダイスに割り当てていないページを抽出した時点の一覧です。<code>GetHandId</code> も未割り当ての追加手札にある実体を対象とし、それ以外はnullを返します。<code>ReturnToHand</code> で移動可能なページを通常手札に戻せます。表示更新には <code>Changed</code> イベントを購読し、画面を閉じるときに購読を解除します。</p>
<pre><code>public static bool Store(BattleUnitModel unit, BattleDiceCardModel page)
{
    return BEPKeywordSet.ExtendedHand_Runtime.MoveTo(unit, page, "example.mod:archive");
}</code></pre>
<h3>手札ごとの処理を追加する</h3>
<p><code>Hand</code> に <code>&lt;Script&gt;Archive&lt;/Script&gt;</code> を追加し、引数なしで生成できる公開クラス <code>BEPExtraHand_Archive</code> を定義します。<code>Archive</code> を変更するときは <code>Script</code> とクラス名の <code>BEPExtraHand_</code> に続く部分を揃えます。この例では、手札内で速度ダイスに割り当てていないページの枚数を表示します。</p>
<p>ユニットと手札ごとにインスタンスが作成されます。移動時は、移動元の <code>OnPageMoved</code>、移動先の <code>OnPageAdded</code> の順に呼ばれます。ほかに <code>OnPageUsed</code>、<code>OnStartBattle</code>、<code>OnRoundStart</code>、<code>OnRoundEnd</code> があります。<code>OnDrawPage</code> では表示色 <code>Tint</code> と表示する数値 <code>Number</code> を変更できます。</p>
<pre><code>public sealed class BEPExtraHand_Archive : BEPKeywordSet.BEPExtraHand_Base
{
    public override void OnDrawPage(BattleDiceCardModel page,
        BEPKeywordSet.ExtendedHand_PageVisual visual)
    {
        visual.Number = BEPKeywordSet.ExtendedHand_Runtime.GetPages(Owner, HandId).Count;
    }
}</code></pre>`
  },
  {
    id: "api-dice", title: "コイン・特殊ダイス・共鳴",
    html: `<p><code>BEPFTU.ExtraDice.dll</code> の <code>BEPKeywordSet.DiceUtilities</code> を使用します。<code>TryConvertToCoin(page, diceIndex, coinPower, resonance)</code> は使用中のページ上で、指定した印刷順のダイスをコインに変換します。番号は0始まりです。<code>SetBasePower</code> はそのページで最初に振るコインの基礎値を符号付きで設定します。<code>TryGetCoinResult</code> がtrueを返したとき、直近のコイントスの表裏と増減値を取得できます。増減値が0でも表になる場合があります。</p>
<pre><code>public static bool DidRollHeads(BattleDiceBehavior die)
{
    return BEPKeywordSet.DiceUtilities.TryGetCoinResult(die, out bool heads, out _)
        &amp;&amp; heads;
}</code></pre>
<p><code>MarkNonStandardDie(LOR_DiceSystem.DiceBehaviour definition)</code> は独自ダイスの定義を特殊ダイスとして登録します。以降、ゲームがこの定義をコピーしても引き継がれます。<code>IsNonStandardDie(BattleDiceBehavior die)</code> は反撃ダイスやUtilが認識する特殊ダイスを含め、戦闘中のダイスを判定します。</p>
<h3>特殊ダイスの効果を追加する</h3>
<p>自作MODのDLLに <code>BEPExtraDice_Base</code> を継承するクラスを追加します。クラスと引数なしコンストラクターは両方とも <code>public</code> にします。次の例では、ダイスを振る前に指定の威力を加えます。</p>
<pre><code>public sealed class BEPExtraDice_MyBoost : BEPKeywordSet.BEPExtraDice_Base
{
    public override void BeforeRollDice(BattleDiceBehavior die, int power)
    {
        die.ApplyDiceStatBonus(new DiceStatBonus { power = power });
    }
}</code></pre>
<p>自作MODの <a href="#xml-dice"><code>BEPFTU.ExtraDice/ExtraDice.xml</code></a> に次の定義を追加します。<code>MyBoost</code> はクラス名の <code>BEPExtraDice_</code> に続く部分です。クラス名を変更したら <code>Effect</code> も揃えます。</p>
<pre><code>&lt;ExtraDice&gt;
  &lt;Die Id="MyAmber" Color="#FFAA44" Effect="MyBoost" Power="2"/&gt;
&lt;/ExtraDice&gt;</code></pre>
<p>バトルページの <code>Behaviour</code> に <code>BEPExtraDice="MyAmber"</code> を付けると、そのダイスの威力が2増えます。<code>MyAmber</code> は他のMODと重複しないダイスIDに置き換え、<code>Die</code> の <code>Id</code> と <code>Behaviour</code> の <code>BEPExtraDice</code> に同じ値を指定してください。</p>
<p>振った後の処理には <code>AfterRollDice(BattleDiceBehavior die, int power)</code> をオーバーライドします。どちらの処理でも <code>power</code> はページ上の <code>BEPExtraDicePower</code> が優先されます。同じ定義を使うダイスは1つのインスタンスを共有するため、ダイス固有の状態は分けて管理してください。</p>
<h3>接待中にダイスの種類を変える</h3>
<p><code>DiceUtilities.TryChangeDieType</code> は指定したページ1枚のダイスの種類を変更します。接待が終わるまでは引き直しても変更が残り、同じIDの別のページには影響しません。<code>diceIndex</code> は印刷順で最初が <code>0</code>、すべてのダイスを選ぶときは <code>-1</code> です。</p>
<pre><code>public static bool MakeAllDiceVoid(BattlePlayingCardDataInUnitModel page)
{
    return BEPKeywordSet.DiceUtilities.TryChangeDieType(page, -1, BEPKeywordSet.ExtraDieType.Void);
}</code></pre>
<p><code>BEPKeywordSet.ExtraDieType</code> には <code>Normal</code>、<code>Retained</code>、<code>Linked</code>、<code>Guaranteed</code>、<code>Subtractive</code>、<code>Coin</code>、<code>Void</code> があります。<code>Coin</code> では <code>coinPower</code>（既定0）で表の補正値を指定し、<code>resonance: true</code> で共鳴コインにできます。</p>
<p><code>DiceUtilities.IsVoidDie(die)</code> は戦闘中の虚無ダイスを判定します。虚無ダイスは出目が1に固定され、ダイス効果を持てません。</p>
<p>自作ページの攻撃が的中したときに相手のページの全ダイスを虚無ダイスに変えるには、攻撃ダイスの <code>Behaviour</code> に <code>Script="BEPVoidClaw"</code> を指定します。これはExtraDiceに含まれるダイス能力です。攻撃ダイス自体に <code>BEPExtraDice="BEPVoid"</code> を付けると、この能力も発動しません。<a href="#xml-dice">バトルページのXML例</a>も参照してください。</p>
<h3>共鳴を参照するタイミング</h3>
<p><code>GetResonance(Faction)</code> とユニットを受け取るオーバーロードは、対象陣営が現在の幕に出した表の回数を返します。<code>TryGetResonanceAtRoll</code> はそのコインを振った直後、<code>TryGetResonanceAtEvent</code> は命中・マッチ時点、<code>TryGetResonanceOnUse</code> はページ使用時の値です。<code>HasResonance*</code> は指定値以上かを判定します。</p>
<p>装着中のパッシブ、使用中のページ能力、コインのダイス能力に <code>BEPKeywordSet.IResonanceListener.OnResonanceEvent(Resonance_Context context)</code> を実装できます。<code>Resonance_Context</code> と <code>Resonance_Timing</code> はBaseにあるため、ExtraDiceとBaseを参照します。<code>context</code> から <code>Page</code>、<code>Owner</code>、<code>Target</code>、<code>Die</code>、<code>Timing</code>、<code>Resonance</code> を取得できます。ページ使用時はダイスがnullの場合があります。タイミングは <code>OnRoll</code>、<code>OnUse</code>、<code>OnHit</code>、<code>OnClashWin</code>、<code>OnClashLose</code> です。</p>`
  },
  {
    id: "api-keywords", title: "キーワードと戦闘中のページ状態",
    html: `<p><code>BEPFTU.ExtraKeyword.dll</code> の <code>BEPKeywordSet.Keyword_Utilities</code> は、ユニットや戦闘中のページの実体を扱います。<code>BEPKeywordSet.Page_Keywords</code> は、ページID <code>LorId</code> に登録された定義を参照します。たとえば同じIDのページが2枚あっても、それぞれの追憶の残り幕数は前者から個別に取得できます。</p>
<table><thead><tr><th>機能</th><th>主なメソッド</th></tr></thead><tbody>
<tr><td>追憶</td><td><code>ReturnCard(owner, page, turn)</code> で待機を開始し、<code>AddTurnReturnCard</code> で待ち時間を符号付きの幕数だけ調整します。<code>TryGetRecollectionRemaining</code> は1枚の残り幕数、<code>GetRecollectionPages</code> はその時点で待機中の実体一覧を返します。</td></tr>
<tr><td>進化</td><td><code>IsEvolutionPage</code> は現在のページ面が進化の定義を持つか、<code>IsEvolvedPage</code> はその実体が進化で手札に加わったかを調べます。<code>AdvanceEvolutionInHand</code> は通常手札のページを使わずに進化の使用回数を1回分進めます。</td></tr>
<tr><td>焼却</td><td><code>CanIncinerate(owner, page)</code> は手札と使用可能な光を含めて判定します。進化・焼却回数は <code>Scene</code>（幕）、<code>Wave</code>（舞台）、<code>Reception</code>（接待）から期間を選び、<code>Self</code> または <code>All</code> で対象を指定します。</td></tr>
<tr><td>毒</td><td><code>AddPoison(unit, 5)</code> で直ちに毒を5加えます。<code>GetPoison(unit)</code> は現在の数値（毒がなければ0）を返します。<code>HasPoison(unit)</code> は毒の有無、<code>HasPoisonAtLeast(unit, 3)</code> は毒が3以上かを判定します。</td></tr>
<tr><td>その他</td><td><code>IsBannedPage</code> は禁書を判定し、<code>AddInstantNextScene</code> は次の幕の瞬発を付与します。<code>Page_Keywords</code> では択一の切り替え先、焼却コスト、基礎値、対群の追加対象数なども参照できます。</td></tr></tbody></table>
<h3>手札のキー操作を追加する</h3>
<p>公開の引数なしコンストラクターを持つ <code>BEPExtraKeyword_Base</code> の派生クラスを自作MODに追加します。クラスは <code>public</code> にし、他のMODと重複しない名前を使います。次の例では、手札の進化ページにカーソルを合わせて <kbd>A</kbd> を押すと、使用回数が1回分進みます。</p>
<pre><code>using BEPKeywordSet;

public sealed class BEPExtraKeyword_Advance : BEPExtraKeyword_Base
{
    public override bool OnA(ExtraKeywordContext context)
    {
        if (context.IsSelected) return false;
        return Keyword_Utilities.AdvanceEvolutionInHand(context.Owner, context.Card);
    }
}</code></pre>
<p>自作MODの <a href="#xml-keywords"><code>BEPFTU.ExtraKeyword/ExtraKeywords.xml</code></a> の <code>ExtraKeywords</code> に <code>&lt;Keyword Id="MyAdvance" Effect="Advance"/&gt;</code> を追加します。<code>Effect</code> はクラス名の <code>BEPExtraKeyword_</code> に続く部分です。<code>MyAdvance</code> は他のMODと重複しないキーワードIDに置き換え、ページ側の <code>li</code> にも同じIDを指定します。</p>
<p>対象ページの <code>Card</code> 直下に次の要素を置きます。<code>103</code> は同じMODに登録した別の進化先ページのIDに、<code>3</code> は進化に必要な使用回数に置き換えます。</p>
<pre><code>&lt;BEPExtraKeyword&gt;
  &lt;li Uses="3" ID="103"&gt;Evolution&lt;/li&gt;
  &lt;li&gt;MyAdvance&lt;/li&gt;
&lt;/BEPExtraKeyword&gt;</code></pre>
<p>戦闘中の手札では、押したキーに応じて独自処理の <code>OnTab</code>、<code>OnShift</code>、<code>OnA</code> が <code>li</code> の順に呼ばれます。最初に <code>true</code> を返した処理が入力を受け取り、後続の処理と通常の操作を止めます。処理しない場合は <code>false</code> を返します。</p>
<p>同じキーワードIDのページは1つのインスタンスを共有します。<code>ExtraKeywordContext</code> からキーワードID（<code>Id</code>）、ページ（<code>Card</code>）、所有者（<code>Owner</code>）、選択中かどうか（<code>IsSelected</code>）、Shiftキーの状態（<code>ShiftHeld</code>）を取得できます。<code>GetArgument(name)</code> は <code>li</code> の引数、定義側の既定値の順に探して文字列で返します。どちらにもなければ <code>null</code> です。</p>
<h3>能力スクリプトの拡張</h3>
<p><code>Recollection_Ability</code> の派生クラスでは、XMLに待ち時間がない場合の <code>UnconfiguredWait(page)</code> を上書きできます。例えば通常使用時に条件を満たしたときだけ追憶に入れるなら、<code>OnUseCard()</code> で条件を判定してから <code>base.OnUseCard()</code> を呼びます。有効なパッシブに <code>Recollection_IWaitModifier.AdditionalRecollectionWait(page)</code> を実装すると、待ち時間を加減できます。</p>
<p><a href="#xml-keywords">焼却のXML例</a>では本編の <code>Script="drawCard"</code> で1枚引きます。2枚引く独自処理にするには、<code>&lt;li Cost="1" Script="MyBurn"&gt;Incineration&lt;/li&gt;</code> と指定し、次のクラスを自作MODのDLLに追加します。<code>MyBurn</code> を変更するときは <code>Script</code> とクラス名の <code>DiceCardSelfAbility_</code> に続く部分を揃えます。焼却時には攻撃対象やダイスはありません。</p>
<pre><code>public sealed class DiceCardSelfAbility_MyBurn : BEPKeywordSet.Incineration_Ability
{
    public override void OnIncinerate(BattleUnitModel owner, BattleDiceCardModel page)
    {
        owner.allyCardDetail.DrawCards(2);
    }
}</code></pre>
<p>動的に生成したページには <code>Page_Keywords.SetGeneratedPageKeywords(id, wait, nextFace)</code> で追憶の待ち時間と択一の切り替え先を登録できます。ページ定義を取り除くときは <code>Page_Keywords.SetGeneratedPageKeywords(id, 0, null)</code> で登録を解除します。<code>Keyword_Utilities</code> 経由で追加手札やダイスを操作するときは、対応するExtraHandまたはExtraDiceも有効にします。</p>`
  },
  {
    id: "api-sparring", title: "模擬戦の相手に手札操作を追加する",
    html: `<p><a href="#play-sparring">模擬戦</a>で、独自の手札操作を相手の選択肢に加えられます。<code>BEPFTU.SimulationBattle.dll</code> を参照し、<code>BEPFTU.SimulationBattle</code> 名前空間の <code>SimulationHandActions.Register(id, preview, execute)</code> に次の2つの処理を渡します。同じIDを再登録すると前の処理を置き換えるため、IDには自分のMOD名を含めます。</p>
<ol>
<li><code>preview(HandActionState state, int index)</code> は候補を評価するたびに呼び出されます。<code>state.Hand[index]</code> は0始まりの手札位置にあるページIDです。光を使う場合は予約済みの <code>ReservedLight</code> も考慮します。使えない場合は <code>null</code>、使える場合は予測結果を <code>HandActionEffect</code> で返します。ここでは戦闘状態を変更しません。</li>
<li><code>execute(BattleUnitModel owner, BattleDiceCardModel page)</code> には、相手が選んだときだけ実際のページが渡されます。ここで操作を実行し、成功したら <code>true</code> を返します。</li>
</ol>
<p>例えば「このページを捨てて光を1回復し、1枚引く」場合の予測は次のとおりです。</p>
<pre><code>return new HandActionEffect { Discard = true, Light = 1, Draw = 1 };</code></pre>
<p>入手ページが確定している場合は <code>GainedPages</code> が <code>Draw</code> より優先されます。<code>LostPages</code> には選択したページ以外で失うページを指定します。<code>CostAfter</code> は操作後のコスト、<code>Light</code> と <code>Stagger</code> は増減量です。</p>`
  },
  {
    id: "api-pages", title: "合成ページとコアページ",
    html: `<p><code>BEPFTU.PageAppend.dll</code> を参照します。<code>BEPPageAppend.PageInscriptionApi.Version</code> はAPIのバージョン（現在 <code>1</code>）です。<code>GetCreatedPages()</code> は装着中のページも含め、プレイヤーが作った合成バトルページのうち現在利用できる定義を返します。取得した定義と <code>GetReservedKeyPageMaterials()</code> が返す素材のコアページは読み取り専用として扱います。<code>GetKeyPageFusionId(book)</code> はセーブとロードをまたいで同じ合成コアページを識別するIDを返します。通常のコアページなら <code>null</code> です。</p>
<h3>プレイヤーのページを戦闘で使う</h3>
<p><code>CopyTemporary(owner, source)</code> で戦闘用のコピーを作ります。次の例では <code>Owner</code> の <code>example.mod</code> をコピーを作成する自作MODのパッケージIDに置き換えます。</p>
<pre><code>using BEPPageAppend;
using LOR_DiceSystem;

public static class BorrowedPages
{
    private const string Owner = "example.mod";

    public static DiceCardXmlInfo BorrowFirst()
    {
        var pages = PageInscriptionApi.GetCreatedPages();
        return pages.Count == 0 ? null : PageInscriptionApi.CopyTemporary(Owner, pages[0]);
    }

    public static void Release(DiceCardXmlInfo copy)
    {
        if (copy != null) PageInscriptionApi.ReleaseTemporary(Owner, new[] { copy });
    }
}</code></pre>
<p><code>BorrowedPages.BorrowFirst()</code> の戻り値を <code>copy</code> に保持します。<code>null</code> でなければ戦闘用デッキに <code>copy.id</code> を渡し、使い終えた舞台や戦闘の終了時に <code>BorrowedPages.Release(copy)</code> を呼びます。自作MODが作った一時ページをすべて解放する場合は <code>PageInscriptionApi.ClearTemporary(owner)</code> を使います。一時ページは所持品に追加されないため、保存するデッキには永続IDのページを使ってください。</p>
<h3>通常のバトルページ2枚から一時ページを作る</h3>
<p><code>CreateTemporary(owner, basis, material, baseDie, materialDie, effectOnly)</code> には通常の追記条件を満たすページを渡します。ダイス番号は0始まりで、両方を <code>-1</code> にするとベースのダイスを維持します。ダイス能力だけをコピーする場合は <code>effectOnly</code> を <code>true</code> にし、ベースと能力を持つ素材ダイスの番号を指定します。解放方法は上のコピーと同じです。</p>
<p>接待の装備制限を確認する場合は <code>GetDeploymentLibrarians(controller)</code> で検査対象の出撃司書を取得できます。</p>`
  },
  {
    id: "api-routes", title: "独自接待の選択",
    html: `<p><code>BEPFTU.CustomReceptionLine.ReceptionRoutes</code> から、接待一覧でも使っている独自ラインの選択処理を呼べます。マップが使える状態で、ゲーム上の <code>UI.UIInvitationPanel</code> を渡します。<code>AvailableStages(panel)</code> は表示中で解放済みの入口から選択可能な接待を列挙します。<code>CanSelect(panel, stage)</code> で条件を確認し、<code>Select(panel, stage)</code> でラインを開いて接待を選択します。選択できた場合はtrueです。</p>
<pre><code>public static bool SelectReception(UI.UIInvitationPanel panel, StageClassInfo stage)
{
    return BEPFTU.CustomReceptionLine.ReceptionRoutes.Select(panel, stage);
}</code></pre>
<p>接待の開始と勝敗の反映はゲーム本体の処理に任せます。独自ラインから出撃して勝利すると、Utilが進行状況を現在のセーブスロットに紐づけて <code>Story</code> フォルダに保存します。接待の順番、入口の解放条件、配置は <code>BEPFTU.CustomReceptionLine/StoryLines.xml</code> で設定します。</p>`
  },
  {
    id: "api-symbols", title: "戦闘表象の付与・所持判定とスクリプト",
    html: `<p><code>Features/CustomBattleSymbol/BEPFTU.CustomBattleSymbol.dll</code> を参照します。<a href="#xml-symbols">Symbols.xml</a> の <code>grantscript</code> には取得条件を判定するクラスを、<code>script</code> には装着中の効果を実装するクラスを指定します。</p>
<p>配布版の <code>Examples/CustomBattleSymbol/</code> に「星読みの瞳」の作例があります。<code>BEPFTU.CustomBattleSymbol/</code> を画像ごと自作MODにコピーし、<code>Stargazer.cs.txt</code> を <code>Stargazer.cs</code> として自作MODのプロジェクトに追加します。既に <code>Symbols.xml</code> がある場合は必要な <code>Symbol</code> を追記し、画像の相対パスと表象番号を確認します。以下のコードは同梱ファイルの各クラスの使い方を示しています。各クラスは一度だけプロジェクトに含めてください。</p>
<h2>攻撃が3回的中したら取得を予約する</h2>
<p>作例の <code>&lt;Symbol id="1" position="Eye"&gt;</code> は <code>&lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;</code> で次の処理を指定しています。自作の判定に置き換えるときは、クラス名の <code>BEPCustomBattleSymbol_</code> に続く部分を <code>grantscript</code> に書きます。</p>
<pre><code>using BEPFTU.CustomBattleSymbol;

public sealed class BEPCustomBattleSymbol_ObserveStars : BattleSymbolGrantScript
{
    private int hits;

    public override void OnSucceedAttack(BattleDiceBehavior behavior)
    {
        if (++hits == 3) TryQueueReward();
    }
}</code></pre>
<p><code>BattleSymbolGrantScript</code> は <code>PassiveAbilityBase</code> を継承しています。<code>id</code> にはこの表象の <code>LorId</code> が入ります。<code>protected bool TryQueueReward(bool requireVictory = false)</code> は現在の司書への付与を予約し、成功すると <code>true</code> を返します。勝利も条件にするには <code>TryQueueReward(requireVictory: true)</code> とします。<code>PassiveAbilityBase</code> を直接継承したクラスでは <code>BattleSymbols.TryQueueReward(owner, id)</code> が使えます。</p>
<ul>
<li>通常の接待に出撃し、その表象をまだ所持していない司書が対象です。未装備でも所持済みなら呼ばれません。その司書への付与を予約すると、その接待中は同じ表象の取得判定が止まります。</li>
<li>1回の接待で司書・表象・取得判定クラスの組み合わせごとに1つのインスタンスを使います。舞台が変わると <code>owner</code> が更新され、<code>hits</code> は引き継がれます。次の接待では0から始まります。<code>Init(BattleUnitModel self)</code> を上書きするときは、毎回 <code>base.Init(self)</code> を呼び、接待中に引き継ぐ変数をリセットしないでください。</li>
<li><code>OnRoundStart</code>、<code>OnStartBattle</code>、<code>OnRollDice</code>、<code>OnSucceedAttack</code>、<code>OnBattleEnd</code> などは、同じイベントの通常パッシブと装着中の表象の処理がすべて終わってから呼ばれます。取得判定クラスはパッシブ一覧に加わらず、イベントの戻り値は使われません。</li>
<li>出撃時には <code>OnUnitCreated</code>、各舞台の終了時には <code>OnBattleEnd</code> が使えます。パッシブを追加・破棄したときの <code>OnCreated</code> と <code>OnDestroyed</code>、能力値を問い合わせるメソッドは取得判定の対象外です。<code>ChangeDiceResult</code> ではパッシブ処理後の出目を確認できます。引数の出目を書き換えても戦闘には反映されません。</li>
</ul>
<h2>別のイベントから表象を指定して付与する</h2>
<p>取得判定クラスの外から付与する場合は、表象を提供するMODのパッケージIDと表象番号から <code>LorId</code> を作ります。次の <code>ObservationRewards</code> は自作MODのイベントから呼ぶための例です。両方のメソッドで <code>example.mod</code> を提供MODのパッケージIDに、<code>1</code> を対象の <code>Symbol</code> の <code>id</code> に置き換えます。</p>
<pre><code>using BEPFTU.CustomBattleSymbol;

public static class ObservationRewards
{
    public static bool FlagInBattle(BattleUnitModel librarian)
    {
        return BattleSymbols.TryQueueReward(librarian, new LorId("example.mod", 1), requireVictory: true);
    }

    public static bool Grant(UnitDataModel librarian)
    {
        var eye = new LorId("example.mod", 1);
        return BattleSymbols.TryGrant(librarian, eye);
    }
}</code></pre>
<h2>接待終了時に報酬を渡す</h2>
<p>戦闘中に独自の条件を満たした時点で、対象の司書ごとに <code>ObservationRewards.FlagInBattle(owner)</code> を呼びます。<code>TryQueueReward</code> には出撃中の <code>BattleUnitModel</code> または <code>UnitBattleDataModel</code> を渡せます。第3引数を省略すると敗北時にも獲得でき、<code>requireVictory: true</code> なら接待全体に勝利したときだけ獲得できます。</p>
<p>戻り値が true なら予約を追加したか、勝利限定の予約を敗北時も含む条件に広げました。所持済み・同一の予約・未登録・対象外の場合は false です。予約は舞台や階の変更後も残り、戦闘不能でも有効です。途中放棄、模擬戦、探索は対象外です。</p>
<p>勝敗の確定時に、予約とXMLの <a href="#xml-symbols"><code>Reward</code></a> のいずれかを満たす表象を未装備で付与し、獲得画面に表示します。同じ表象は1人につき1回です。接待IDと勝敗だけで指定できる場合はXMLだけで設定できます。<code>Condition</code> は説明文です。</p>
<h2>すぐに付与する</h2>
<p>戦闘外で即時に付与するには、作例の <code>ObservationRewards.Grant(librarian)</code> を呼びます。<code>IsRegistered(id)</code> で定義の読み込みを確認できます。<code>TryGrant</code> は新たに取得した場合だけ true を返し、未装備の状態で追加します。次の本編セーブで所持状況が保存されるため、永続的な報酬には図書館の司書の <code>UnitDataModel</code> を渡します。探索中の一時編成やゲストへの付与は本編に残りません。</p>
<p><code>TryEquip(librarian, eye)</code> と <code>TryUnequip(librarian, eye)</code> は装備状態が変わったときに true を返します。未所持の場合や、変更により通常帰属または拡張帰属の上限を超える場合は false です。装備の変更は戦闘ユニットの初期化前に行います。<a href="#play-symbols">装備と保存の仕組み</a>も参照してください。</p>
<h2>所持と装備を調べる</h2>
<p>以下はすべて <code>BattleSymbols</code> の静的メソッドです。既定では未装備を含みます。最後の引数に <code>equippedOnly: true</code> を指定すると、見た目を非表示にしているものを含め、装備中だけを調べます。</p>
<table><thead><tr><th>呼び出し例</th><th>対象</th></tr></thead><tbody>
<tr><td><code>AnyInLibrary(eye)</code></td><td>非戦闘時に、図書館の開放済みの階にいるいずれかの司書。</td></tr>
<tr><td><code>AnyInTeam(owner.faction, eye, equippedOnly: true)</code></td><td>戦闘中に、指定陣営に登録されているいずれかのユニット。死亡したユニットも登録中は対象です。</td></tr>
<tr><td><code>HasSymbol(unit, eye)</code></td><td>指定した1人。<code>UnitDataModel</code> と <code>BattleUnitModel</code> の両方に対応します。</td></tr>
</tbody></table>
<h2>通常の戦闘表象と同じタイミングで効果を発動する</h2>
<p>作例の <code>&lt;script&gt;Stargazer&lt;/script&gt;</code> は、幕の開始時に装備者にクイックを1付与します。自作の効果に変更する場合は <code>PassiveAbilityBase</code> を継承する公開クラスを作り、引数なしで生成できるようにします。クラス名の <code>BEPCustomBattleSymbol_</code> に続く部分を <code>script</code> に書き、コンパイルしたDLLを自作MODの <code>Assemblies</code> に入れます。</p>
<pre><code>public sealed class BEPCustomBattleSymbol_Stargazer : PassiveAbilityBase
{
    public override void OnRoundStart()
    {
        owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Quickness, 1, owner);
    }
}</code></pre>
<p>戦闘ユニットの初期化時に、装備中の表象のスクリプトが装備者ごとに作られます。ゲーム本体が通常の戦闘表象とともに <code>OnRoundStart()</code>、戦闘開始時の <code>OnStartBattle()</code>、ダイスを振るときの <code>OnRollDice(BattleDiceBehavior behavior)</code> などを呼びます。手動でパッシブに追加すると二重に発動するため、XMLへの登録だけで利用します。</p>`
  },
  {
    id: "api-accessories", title: "ショップ装備品の効果",
    html: `<p><code>BEPFTU.Shop.dll</code> を参照し、<code>BEPLibraryShop.AccessoryEffect</code> を継承します。<a href="#xml-accessories">装備品のXML例</a>の <code>&lt;Script&gt;Lens&lt;/Script&gt;</code> には次のクラスが対応します。「工房のレンズ」（装備品701）を装着すると、最大体力が3増えます。</p>
<p><code>Lens</code> を変更するときは <code>Script</code> とクラス名の <code>BEPAccessories_</code> に続く部分を揃えます。提供MODの <code>Assemblies</code> 配下のDLLに同名のクラスを1つだけ置き、公開の引数なしコンストラクターで生成できるようにしてください。</p>
<pre><code>public sealed class BEPAccessories_Lens : BEPLibraryShop.AccessoryEffect
{
    public override int GetMaxHpBonus(UnitDataModel wearer) =&gt; 3;
}</code></pre>
<p>参加ユニットと装備品の組み合わせごとに、接待を通して使う戦闘用インスタンスが作られます。初登場時の処理は <code>OnReceptionStart</code>、舞台・幕の開始時の処理は <code>OnWaveStart</code> と <code>OnRoundStart</code> に実装します。ページ使用、ダイス、命中、マッチ、捨てる処理では、それぞれのイベントのゲームモデルを受け取ります。</p>
<p><code>ModifyIncomingAttack(attacker, damage)</code> はゲーム本体で計算する前の攻撃ダメージを受け取り、調整後の値を返します。<code>OnTakeDamage</code> は装備者が生存したときの実際のHP減少量を受け取ります。状態異常によるダメージなど、攻撃者がnullの場合もあります。<code>GetMaxHpBonus(wearer)</code> は戦闘用の <code>Owner</code> が確定する前に、別インスタンスで呼ばれることがあります。引数を参照し、状態を変更せず補正値を返してください。</p>`
  },
  {
    id: "api-index", title: "DLL別の型・メンバー一覧",
    html: `<p>参照するDLLの名前を開き、使いたい型を選ぶと、メソッドの引数・戻り値やプロパティを確認できます。例えば、コインの出目を調べるメソッドは <code>BEPFTU.ExtraDice.dll</code> の <code>BEPKeywordSet.DiceUtilities</code> にあります。</p>
<p>各型が宣言する公開メンバーと、派生クラスで使える <code>protected</code> メンバーを掲載しています。アクセサーはプロパティ・イベントにまとめています。ゲーム本体や.NETから継承するメンバーは宣言元の型を参照してください。</p>
<p><code>Bootstrap</code>、<code>Entry</code>、各Initializerはローダーが呼び出します。編成プリセットと <code>LibraryShopXml</code> はシリアライズ用の型、<code>ReceptionListView</code> はUnityコンポーネントです。同梱の装備品クラスには各効果の実装が入っています。一部の機能の <code>Entry.PackageId</code> はコンテンツIDの識別に使われます。Util全体のMOD IDを取得する場合は <code>BEPFTU.Base.ModPaths.PackageId</code> を使います。</p>` +
      window.BEPApiIndex("ja")
  }
];
