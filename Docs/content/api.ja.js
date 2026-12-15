window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["api-ja"] = [
  {
    id: "api-integration", title: "DLLの参照方法",
    html: `<p>コンテンツMODをビルドするときは、使う機能のDLLとゲーム本体のマネージドDLLを参照します。Device Of HermesがUtilのBaseを初期化し、Baseが選択された機能をゲームに登録します。コンテンツMODの読み込み順はUtilの後にします。</p>
<table><thead><tr><th>Utilの配布フォルダからの参照先</th><th>用途</th></tr></thead><tbody>
<tr><td><code>Assemblies/HermesAssemblies/BEPFTU.Base.dll</code></td><td>機能の使用状態、保存先、共鳴イベントの共通型。</td></tr>
<tr><td><code>Features/&lt;機能ID&gt;/BEPFTU.&lt;機能ID&gt;.dll</code></td><td>各機能とExtraMenuの実装。例として追加手札なら <code>Features/ExtraHand/BEPFTU.ExtraHand.dll</code> を参照します。</td></tr>
</tbody></table>
<p>参照の「ローカルにコピー」を無効にし、自作MODには自身のDLLを同梱します。必要なUtilの機能名をMODの導入説明に記載してください。名前空間とDLL名は異なることがあります。たとえば <code>BEPKeywordSet.DiceUtilities</code> の宣言元は <code>BEPFTU.ExtraDice.dll</code> です。</p>
<p><code>LorId</code>、<code>BattleUnitModel</code>、<code>DiceCardAbilityBase</code>、接待パネルはゲーム本体の型です。Device Of HermesによるMOD初期化や戦闘イベントの配信はHermesが担当します。以下はUtil側で宣言しているAPIです。データをXMLに記述するだけなら、自作DLLのビルドは不要です。独自スクリプトやメニューボタンのコールバックを追加する際にDLLを用意します。</p>`
  },
  {
    id: "api-base", title: "機能の使用状態と保存先",
    html: `<p>Baseの初期化後に <code>BEPFTU.Base.Features</code> から機能の状態を取得できます。<code>IsActive(id)</code> は今回の起動で登録できたか、<code>IsEnabled(id)</code> は次回の起動に向けて選択されているかを返します。設定変更後や読み込み失敗時には、両者が異なることがあります。</p>
<pre><code>bool diceAvailable = BEPFTU.Base.Features.IsActive("ExtraDice");</code></pre>
<p><code>All</code> は<a href="#xml-features">全機能</a>の <code>Feature</code> を、<code>Visible</code> は使用機能設定に表示する項目だけを返します。各項目の <code>Id</code>、<code>Dll</code>、<code>Japanese</code>、<code>English</code> で機能を識別できます。<code>Required</code> は必須、<code>DefaultEnabled</code> は初期設定、<code>Hidden</code> は設定画面での非表示、<code>RequiresMod</code> は起動に必要な外部MODのIDを表します。</p>
<p><code>Active</code> は今回登録できた機能IDの一覧です。<code>SetEnabled(string id, bool enabled)</code> は表示されている任意機能の次回用の選択を依存関係と一緒に保存します。BaseとExtraMenuは必須です。任意のDLLがない場合にも読み込むコードでは、そのDLL固有の型を別のメソッドやクラスに分けてください。</p>
<p>ページ探索中かどうかは <code>BEPFTU.Base.ExplorationServices.Active</code> で判定します。探索機能自体の有効・無効は <code>Features.IsActive("PageExplorationBattle")</code> で調べます。たとえば<a href="#play-favorite-folder">お気に入りフォルダ</a>は、前者を使って本編と探索の登録先を分けています。</p>
<p><code>BEPFTU.Base.ModPaths.PackageId</code> は <code>bep.fairytechutil</code>、<code>ModRoot</code> はインストール済みUtilのルートです。<code>SaveFolder(string feature)</code> にフォルダ名を1つ渡すと、ゲームプロファイルの <code>B.E.P Fairy Tech Util</code> 配下にフォルダを作成して絶対パスを返します。<code>LegacyCopy(sourceFile, feature, destinationFileName)</code> はコピー元が存在し、コピー先が未作成の場合にファイルを移行します。外部MOD独自のデータには固有のフォルダ名を使います。</p>`
  },
  {
    id: "api-menu", title: "エクストラメニューのコールバック",
    html: `<p><code>BEPFTU.ExtraMenu/Buttons.xml</code> の <code>Action</code> に、提供MODのアセンブリ名（拡張子なし）、名前空間を含む型名、メソッド名を指定します。公開型に <code>public static void</code> の引数なしメソッドを定義してください。任意の <code>visibleWhen</code> は同じ型の <code>public static bool</code> の引数なしメソッドです。表示判定はメニューの項目を組み立てるときに評価されるため、状態を変更せず結果を返します。</p>
<pre><code>namespace ExampleMod
{
    public static class MenuActions
    {
        public static bool CanShow() =&gt; BEPFTU.Base.Features.IsActive("PageAppend");
        public static void Show() =&gt; UnityEngine.Debug.Log("Example button selected");
    }
}</code></pre>
<pre><code>&lt;Action assembly="ExampleMod" type="ExampleMod.MenuActions"
        method="Show" visibleWhen="CanShow" /&gt;</code></pre>
<p>内蔵画面を開く公開メソッドには <code>BEPSaveBattleFormation.ExMenuActions.Open()</code>、<code>BEPPageAppend.ExMenuActions.OpenInscription()</code> と <code>OpenCoreFusion()</code>、<code>BEPRaidBattle.ExMenuActions.OpenRaids()</code>、<code>BEPLibraryShop.ExMenuActions.OpenShop()</code> があります。対象機能が有効な状態で、各クラスの <code>IsAvailable()</code> から現在のゲーム画面で開けるかを確認できます。追加マニュアルの内容はXMLで登録します。</p>
<p><a href="#play-sparring">模擬戦</a>は <code>BEPFTU.SimulationBattle.MenuActions.Open()</code> で階の選択画面を開きます。<code>BEPFTU.PageExplorationBattle.MenuActions.Toggle()</code> は<a href="#play-exploration">探索</a>の開始と本編への復帰を切り替えます。両クラスとも <code>IsAvailable()</code> を呼び出してから利用してください。</p>
<p>図書館で使えるほかの画面は <code>BEPFTU.BattlePageDescSize.Entry.Open()</code>（<a href="#play-page-size">説明サイズ</a>）、<code>BEPFTU.Record.Gallery.Open()</code>（<a href="#play-record">録画一覧</a>）、<code>BEPFTU.DevAnimationEditer.AnimationEditorInitializer.Open()</code>（<a href="#play-animation">アニメーション編集</a>）です。各機能が起動済みでほかのポップアップが閉じているときに呼び出します。</p>`
  },
  {
    id: "api-hands", title: "追加手札のスクリプトとページ移動",
    html: `<p><code>BEPKeywordSet.ExtendedHand_*</code> は <code>BEPFTU.ExtraHand.dll</code> にあります。MOD ID <code>example.mod</code> が <code>reserve</code> と定義した手札の実行時IDは <code>example.mod:reserve</code> です。<code>ExtendedHand_Catalog.Find(id)</code> は手札の定義、<code>GetDefaultHand(LorId)</code> はページに割り当てた手札IDを返します。登録がなければどちらもnullです。</p>
<p><code>ExtendedHand_Runtime.MoveTo</code> は実体のページとその状態を保ったまま移動します。<code>AddNew</code> はページIDから戦闘用の実体を生成し、失敗時はnullを返します。<code>GetPages</code> は速度ダイスに割り当てていないページを抽出した時点の一覧です。<code>GetHandId</code> も未割り当ての追加手札にある実体を対象とし、それ以外はnullを返します。<code>ReturnToHand</code> で移動可能なページを通常手札に戻せます。表示更新には <code>Changed</code> イベントを購読し、画面を閉じるときに購読を解除します。</p>
<pre><code>public static bool Store(BattleUnitModel unit, BattleDiceCardModel page)
{
    return BEPKeywordSet.ExtendedHand_Runtime.MoveTo(unit, page, "example.mod:reserve");
}</code></pre>
<h3>手札ごとの処理を追加する</h3>
<p>手札に <code>&lt;Script&gt;Reserve&lt;/Script&gt;</code> を指定し、公開された引数なしコンストラクターを持つ具象クラス <code>BEPExtraHand_Reserve</code> を定義します。ユニットと手札ごとにインスタンスが作成されます。移動時は、移動元の <code>OnPageMoved</code>、移動先の <code>OnPageAdded</code> の順に呼ばれます。ほかに <code>OnPageUsed</code>、<code>OnStartBattle</code>、<code>OnRoundStart</code>、<code>OnRoundEnd</code> があります。<code>OnDrawPage</code> ではその描画に使う色 <code>Tint</code> と任意の表示数値 <code>Number</code> を変更できます。</p>
<pre><code>public sealed class BEPExtraHand_Reserve : BEPKeywordSet.BEPExtraHand_Base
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
<p><a href="#xml-dice">特殊ダイスの定義XML</a>ではクラス名の先頭の <code>BEPExtraDice_</code> を省きます。次の定義をバトルページで <code>BEPExtraDice="MyAmber"</code> と指定すると威力が2増えます。</p>
<pre><code>&lt;Die Id="MyAmber" Color="#FFAA44" Effect="MyBoost" Power="2"/&gt;</code></pre>
<p>振った後の処理には <code>AfterRollDice(BattleDiceBehavior die, int power)</code> をオーバーライドします。どちらの処理でも <code>power</code> はページ上の <code>BEPExtraDicePower</code> が優先されます。同じ定義を使うダイスは1つのインスタンスを共有するため、ダイス固有の状態は分けて管理してください。</p>
<h3>接待中にダイスの種類を変える</h3>
<p><code>DiceUtilities.TryChangeDieType</code> は指定したページ1枚のダイスの種類を変更します。接待が終わるまでは引き直しても変更が残り、同じIDの別のページには影響しません。<code>diceIndex</code> は印刷順で最初が <code>0</code>、すべてのダイスを選ぶときは <code>-1</code> です。</p>
<pre><code>public static bool MakeAllDiceVoid(BattlePlayingCardDataInUnitModel page)
{
    return BEPKeywordSet.DiceUtilities.TryChangeDieType(page, -1, BEPKeywordSet.ExtraDieType.Void);
}</code></pre>
<p><code>BEPKeywordSet.ExtraDieType</code> には <code>Normal</code>、<code>Retained</code>、<code>Linked</code>、<code>Guaranteed</code>、<code>Subtractive</code>、<code>Coin</code>、<code>Void</code> があります。<code>Coin</code> では <code>coinPower</code>（既定0）で表の補正値を指定し、<code>resonance: true</code> で共鳴コインにできます。</p>
<p><code>DiceUtilities.IsVoidDie(die)</code> は戦闘中の虚無ダイスを判定します。虚無ダイスは出目が1に固定され、ダイス効果を持てません。的中時に相手のページを変更する例は<a href="#xml-dice">「虚無の爪」のXML</a>を参照してください。</p>
<h3>共鳴を参照するタイミング</h3>
<p><code>GetResonance(Faction)</code> とユニットを受け取るオーバーロードは、対象陣営が現在の幕に出した表の回数を返します。<code>TryGetResonanceAtRoll</code> はそのコインを振った直後、<code>TryGetResonanceAtEvent</code> は命中・マッチ時点、<code>TryGetResonanceOnUse</code> はページ使用時の値です。<code>HasResonance*</code> は指定値以上かを判定します。</p>
<p>装着中のパッシブ、使用中のページ能力、コインのダイス能力に <code>BEPKeywordSet.IResonanceListener.OnResonanceEvent(Resonance_Context context)</code> を実装できます。<code>Resonance_Context</code> と <code>Resonance_Timing</code> はBaseにあるため、ExtraDiceとBaseを参照します。<code>context</code> から <code>Page</code>、<code>Owner</code>、<code>Target</code>、<code>Die</code>、<code>Timing</code>、<code>Resonance</code> を取得できます。ページ使用時はダイスがnullの場合があります。タイミングは <code>OnRoll</code>、<code>OnUse</code>、<code>OnHit</code>、<code>OnClashWin</code>、<code>OnClashLose</code> です。</p>`
  },
  {
    id: "api-keywords", title: "キーワードと戦闘中のページ状態",
    html: `<p><code>BEPFTU.ExtraKeyword.dll</code> の <code>BEPKeywordSet.Keyword_Utilities</code> は、ユニットや戦闘中のページの実体を扱います。<code>BEPKeywordSet.Page_Keywords</code> は、ページID <code>LorId</code> に登録された定義を参照します。たとえば同じIDのページが2枚あっても、それぞれの追憶の残り幕数は前者から個別に取得できます。</p>
<table><thead><tr><th>機能</th><th>主なメソッド</th></tr></thead><tbody>
<tr><td>追憶</td><td><code>ReturnCard(owner, page, turn)</code> で待機を開始し、<code>AddTurnReturnCard</code> で待ち時間を符号付きの幕数だけ調整します。<code>TryGetRecollectionRemaining</code> は1枚の残り幕数、<code>GetRecollectionPages</code> はその時点で待機中の実体一覧を返します。</td></tr>
<tr><td>進化</td><td><code>IsEvolutionPage</code> は現在のページ面が進化の定義を持つか、<code>IsEvolvedPage</code> はその実体が進化で手札に加わったかを調べます。<code>AdvanceEvolutionInHand</code> は使用せずに進行を1回分進めます。</td></tr>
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
<p><a href="#xml-keywords">キーワード定義XML</a>の <code>ExtraKeywords</code> に <code>&lt;Keyword Id="MyAdvance" Effect="Advance"/&gt;</code> を追加し、ページの <code>BEPExtraKeyword</code> に <code>Evolution</code> と一緒に <code>&lt;li&gt;MyAdvance&lt;/li&gt;</code> を指定します。</p>
<p>戦闘中の手札では、押したキーに応じて <code>OnTab</code>、<code>OnShift</code>、<code>OnA</code> が <code>li</code> の順に呼ばれます。最初に <code>true</code> を返した処理が入力を受け取り、後続の処理と通常の操作を止めます。処理しない場合は <code>false</code> を返します。</p>
<p>同じキーワードIDのページは1つのインスタンスを共有します。<code>ExtraKeywordContext</code> からキーワードID（<code>Id</code>）、ページ（<code>Card</code>）、所有者（<code>Owner</code>）、選択中かどうか（<code>IsSelected</code>）、Shiftキーの状態（<code>ShiftHeld</code>）を取得できます。<code>GetArgument(name)</code> は引数を文字列で返し、未指定なら <code>null</code> を返します。</p>
<h3>能力スクリプトの拡張</h3>
<p><code>Recollection_Ability</code> の派生クラスは、XMLに待ち時間の指定がない場合の <code>UnconfiguredWait</code> を上書きできます。条件付きで追憶に入る能力では、待機を開始したい時点で基底クラスの使用時処理を呼びます。有効なパッシブに <code>Recollection_IWaitModifier.AdditionalRecollectionWait(page)</code> を実装すると、この処理で設定する待ち時間を加減できます。焼却時の独自処理は <code>Incineration_Ability</code> の <code>OnIncinerate(owner, page)</code> に実装し、XMLでスクリプトを指定します。</p>
<p>動的に生成したページには <code>Page_Keywords.SetGeneratedPageKeywords(id, wait, nextFace)</code> で待ち時間と選択先の面を登録できます。ページ定義を取り除く際は <code>(id, 0, null)</code> で登録を解除します。<code>Keyword_Utilities</code> 経由で追加手札やダイスを操作するときは、対応するExtraHandまたはExtraDiceも有効にします。</p>`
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
    html: `<p><code>BEPFTU.PageAppend.dll</code> の <code>BEPPageAppend.PageInscriptionApi</code> で、現在のAPIバージョン <code>1</code> を利用できます。<code>GetCreatedPages()</code> には装備中のものを含むプレイヤーの合成ページが入ります。取得した定義や、<code>GetReservedKeyPageMaterials()</code> が返す素材のコアページは読み取り専用として扱います。<code>GetKeyPageFusionId(book)</code> は合成したコアページの実体をロード後も識別するIDを返し、通常の本ならnullです。</p>
<p>プレイヤーの合成ページを戦闘で借りる場合は <code>CopyTemporary(owner, source)</code> を使用します。<code>CreateTemporary(owner, basis, material, baseDie, materialDie, effectOnly)</code> は通常のページ2枚から戦闘専用の合成ページを作ります。素材には通常の追記条件を満たすページを渡します。ダイス番号は0始まりで、両方を-1にするとベースのダイスを維持します。ダイス能力のみをコピーする場合は両方の番号を指定し、能力を持つ素材ダイスを選びます。</p>
<pre><code>var apiOwner = "example.mod";
var pages = BEPPageAppend.PageInscriptionApi.GetCreatedPages();
if (pages.Count &gt; 0)
{
    var copy = BEPPageAppend.PageInscriptionApi.CopyTemporary(apiOwner, pages[0]);
    // 戦闘デッキに copy.id を渡し、そのデッキを使い終えるまでコピーを保持します。
}</code></pre>
<p>舞台や戦闘が終わり一時ページが不要になったら、自作MODのパッケージIDで <code>ReleaseTemporary(owner, pages)</code> または <code>ClearTemporary(owner)</code> を呼びます。一時ページは所持品に入らないため、保存するデッキには永続IDのページを使います。<code>GetDeploymentLibrarians(controller)</code> は接待の装備制限で検査する出撃司書の一覧を取得します。</p>`
  },
  {
    id: "api-routes", title: "独自接待の選択",
    html: `<p><code>BEPFTU.CustomReceptionLine.ReceptionRoutes</code> から、接待一覧でも使っている独自ラインの選択処理を呼べます。マップが使える状態で、ゲーム上の <code>UI.UIInvitationPanel</code> を渡します。<code>AvailableStages(panel)</code> は表示中で解放済みの入口から選択可能な接待を列挙します。<code>CanSelect(panel, stage)</code> で条件を確認し、<code>Select(panel, stage)</code> でラインを開いて接待を選択します。選択できた場合はtrueです。</p>
<pre><code>public static bool SelectNext(UI.UIInvitationPanel panel, StageClassInfo stage)
{
    return BEPFTU.CustomReceptionLine.ReceptionRoutes.Select(panel, stage);
}</code></pre>
<p>選択後の接待開始と勝敗の反映はゲーム本体の処理に任せます。独自ラインから出撃して勝利すると、モジュールがその進行を現在のスロットに対応する <code>Story</code> に保存します。接待の順番、入口の解放条件、配置は <code>BEPFTU.CustomReceptionLine/StoryLines.xml</code> で設定します。</p>`
  },
  {
    id: "api-symbols", title: "戦闘表象の付与・所持判定とスクリプト",
    html: `<p><code>Features/CustomBattleSymbol/BEPFTU.CustomBattleSymbol.dll</code> を参照します。<a href="#xml-symbols">Symbols.xml</a> の <code>grantscript</code> で未所持の司書の取得条件を判定し、<code>script</code> で装着中の効果を実装できます。</p>
<h2>攻撃が3回的中したら取得を予約する</h2>
<p>「星読みの瞳」の <code>Symbol</code> に <code>&lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;</code> を追加し、提供MODのDLLに次のクラスを入れます。</p>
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
<p>取得判定クラスの外から付与する場合は、表象の提供MODのパッケージIDと表象番号から <code>LorId</code> を作ります。<code>example.mod</code> を提供MODのIDに置き換えてください。</p>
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
<p>戦闘中に独自の条件を満たした時点で、対象の司書ごとに <code>FlagInBattle(owner)</code> を呼びます。<code>TryQueueReward</code> には出撃中の <code>BattleUnitModel</code> または <code>UnitBattleDataModel</code> を渡せます。第3引数を省略すると敗北時にも獲得でき、<code>requireVictory: true</code> なら接待全体に勝利したときだけ獲得できます。</p>
<p>戻り値が true なら予約を追加したか、勝利限定の予約を敗北時も含む条件に広げました。所持済み・同一の予約・未登録・対象外の場合は false です。予約は舞台や階の変更後も残り、戦闘不能でも有効です。途中放棄、模擬戦、探索は対象外です。</p>
<p>勝敗の確定時に、予約とXMLの <a href="#xml-symbols"><code>Reward</code></a> のいずれかを満たす表象を未装備で付与し、獲得画面に表示します。同じ表象は1人につき1回です。接待IDと勝敗だけで指定できる場合はXMLだけで設定できます。<code>Condition</code> は説明文です。</p>
<h2>すぐに付与する</h2>
<p><code>IsRegistered(id)</code> で定義の読み込みを確認できます。<code>TryGrant</code> は新たに取得した場合だけ true を返し、未装備の状態で追加します。次の本編セーブで所持状況が保存されるため、永続的な報酬には図書館の司書の <code>UnitDataModel</code> を渡します。探索中の一時編成やゲストへの付与は本編に残りません。</p>
<p><code>TryEquip(librarian, eye)</code> と <code>TryUnequip(librarian, eye)</code> は装備状態が変わったときに true を返します。未所持の場合や、変更により通常帰属または拡張帰属の上限を超える場合は false です。装備の変更は戦闘ユニットの初期化前に行います。<a href="#play-symbols">装備と保存の仕組み</a>も参照してください。</p>
<h2>所持と装備を調べる</h2>
<p>以下はすべて <code>BattleSymbols</code> の静的メソッドです。既定では未装備を含みます。最後の引数に <code>equippedOnly: true</code> を指定すると、見た目を非表示にしているものを含め、装備中だけを調べます。</p>
<table><thead><tr><th>呼び出し例</th><th>対象</th></tr></thead><tbody>
<tr><td><code>AnyInLibrary(eye)</code></td><td>非戦闘時に、図書館の開放済みの階にいるいずれかの司書。</td></tr>
<tr><td><code>AnyInTeam(owner.faction, eye, equippedOnly: true)</code></td><td>戦闘中に、指定陣営に登録されているいずれかのユニット。死亡したユニットも登録中は対象です。</td></tr>
<tr><td><code>HasSymbol(unit, eye)</code></td><td>指定した1人。<code>UnitDataModel</code> と <code>BattleUnitModel</code> の両方に対応します。</td></tr>
</tbody></table>
<h2>通常の戦闘表象と同じタイミングで効果を発動する</h2>
<p><code>&lt;script&gt;Stargazer&lt;/script&gt;</code> に対応する公開クラスを提供MODの <code>Assemblies</code> 配下のDLLに入れます。<code>PassiveAbilityBase</code> を継承し、引数なしで生成できるようにします。この例では、幕の開始時に装備者がクイックを1得ます。</p>
<pre><code>public sealed class BEPCustomBattleSymbol_Stargazer : PassiveAbilityBase
{
    public override void OnRoundStart()
    {
        owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Quickness, 1, owner);
    }
}</code></pre>
<p>戦闘ユニットの初期化時に、装備中の表象のスクリプトが装備者ごとに作られます。ゲーム本体が通常の戦闘表象とともに <code>OnRoundStart()</code>、戦闘開始時の <code>OnStartBattle()</code>、ダイスを振るときの <code>OnRollDice(BattleDiceBehavior behavior)</code> などを呼びます。手動でパッシブに追加すると二重に発動するため、XMLへの登録だけで利用します。配布物の <code>Examples/CustomBattleSymbol</code> にXMLとC#の例があります。</p>`
  },
  {
    id: "api-accessories", title: "ショップ装備品の効果",
    html: `<p><code>BEPFTU.Shop.dll</code> を参照し、<code>BEPLibraryShop.AccessoryEffect</code> から派生します。<code>&lt;Script&gt;Lens&lt;/Script&gt;</code> を指定した場合、提供MODの <code>Assemblies</code> 配下のDLLに公開具象クラス <code>BEPAccessories_Lens</code> と公開の引数なしコンストラクターを用意します。同じ提供MOD内でこのクラス名が一意になるようにします。</p>
<pre><code>public sealed class BEPAccessories_Lens : BEPLibraryShop.AccessoryEffect
{
    public override int GetMaxHpBonus(UnitDataModel wearer) =&gt; 3;
}</code></pre>
<p>参加ユニットと装備品の組み合わせごとに、接待を通して使う戦闘用インスタンスが作られます。初登場時の処理は <code>OnReceptionStart</code>、舞台・幕の開始時の処理は <code>OnWaveStart</code> と <code>OnRoundStart</code> に実装します。ページ使用、ダイス、命中、マッチ、捨てる処理では、それぞれのイベントのゲームモデルを受け取ります。</p>
<p><code>ModifyIncomingAttack(attacker, damage)</code> はゲーム本体で計算する前の攻撃ダメージを受け取り、調整後の値を返します。<code>OnTakeDamage</code> は装備者が生存したときの実際のHP減少量を受け取ります。状態異常によるダメージなど、攻撃者がnullの場合もあります。<code>GetMaxHpBonus(wearer)</code> は戦闘用の <code>Owner</code> が確定する前に、別インスタンスで呼ばれることがあります。引数を参照し、状態を変更せず補正値を返してください。</p>`
  },
  {
    id: "api-index", title: "DLL別の型・メンバー一覧",
    html: `<p>DLL名、型名の順に開くと、配布DLLにあるシグネチャを確認できます。25 DLLの公開型183件について、その型が宣言する公開メンバーと、派生クラスから利用できるprotectedメンバーを収録しています。アクセサーはプロパティ・イベントにまとめています。ゲーム本体や.NETから継承するメンバーは宣言元のライブラリを参照してください。</p>
<p><code>Bootstrap</code>、<code>Entry</code>、各Initializerはローダーが呼び出します。編成プリセットと <code>LibraryShopXml</code> はシリアライズ用の型、<code>ReceptionListView</code> はUnityコンポーネントです。同梱の装備品クラスには各効果の実装が入っています。一部の機能の <code>Entry.PackageId</code> はコンテンツIDの識別に使われます。Util全体のMOD IDを取得する場合は <code>BEPFTU.Base.ModPaths.PackageId</code> を使います。</p>` +
      window.BEPApiIndex("ja")
  }
];
