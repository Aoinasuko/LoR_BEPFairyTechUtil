window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["api-en"] = [
  {
    id: "api-integration", title: "Referencing the DLLs",
    html: `<p>Compile your content DLL against the modules it uses and the game’s managed assemblies. Device Of Hermes initializes Util’s Base module. Base registers the selected modules with Ruina, so load content mods after Util.</p>
<table><thead><tr><th>Reference in the installed Util package</th><th>Use</th></tr></thead><tbody>
<tr><td><code>Assemblies/HermesAssemblies/BEPFTU.Base.dll</code></td><td>Feature selection, save paths and the shared Resonance context types.</td></tr>
<tr><td><code>Features/&lt;id&gt;/BEPFTU.&lt;id&gt;.dll</code></td><td>The implementation for an optional feature or for ExtraMenu. Preserve case, for example <code>Features/ExtraHand/BEPFTU.ExtraHand.dll</code>.</td></tr>
</tbody></table>
<p>Set reference copy-local to false. Ship your own assembly with your mod and list the required Util features in its description so players can enable them. A type’s namespace and the name of the assembly that declares it can differ. For instance, <code>BEPKeywordSet.DiceUtilities</code> lives in <code>BEPFTU.ExtraDice.dll</code>.</p>
<p><code>LorId</code>, <code>BattleUnitModel</code>, <code>DiceCardAbilityBase</code> and the invitation panel belong to the game. Battle event dispatch and mod initialization through Device Of Hermes belong to Hermes. The contracts below are declared by Util. Static XML declarations can be used without compiling a content DLL unless they name a custom script or button callback.</p>`
  },
  {
    id: "api-base", title: "Active features and save paths",
    html: `<p><code>BEPFTU.Base.Features</code> exposes the module catalog after Base initializes. <code>IsActive(id)</code> reports a successful registration in the current session. <code>IsEnabled(id)</code> reads the selection for the next launch. The two values can differ after the player changes settings, or if registration failed.</p>
<pre><code>bool diceAvailable = BEPFTU.Base.Features.IsActive("ExtraDice");</code></pre>
<p><code>All</code> lists every <code>Feature</code> in the <a href="#xml-features">manifest</a>. <code>Visible</code> includes only the entries shown in Feature settings. Use <code>Id</code>, <code>Dll</code>, <code>Japanese</code> and <code>English</code> to identify each entry. <code>Required</code> marks mandatory features, <code>DefaultEnabled</code> gives the initial selection, <code>Hidden</code> excludes the entry from settings and <code>RequiresMod</code> identifies a required external mod.</p>
<p><code>Active</code> enumerates the IDs registered this session. <code>SetEnabled(string id, bool enabled)</code> saves the next launch’s selection for a visible optional feature and updates dependencies. Base and ExtraMenu are required. Keep optional DLL types out of methods and classes that must load when the DLL is absent.</p>
<p>Use <code>BEPFTU.Base.ExplorationServices.Active</code> to detect when the player is exploring. <code>Features.IsActive("PageExplorationBattle")</code> checks whether the feature loaded. For example, <a href="#play-favorite-folder">Favorite folders</a> uses the former to separate campaign and exploration assignments.</p>
<p><code>BEPFTU.Base.ModPaths.PackageId</code> is <code>bep.fairytechutil</code>. <code>ModRoot</code> is the installed Util directory. <code>SaveFolder(string feature)</code> accepts one directory name and creates that directory under the game profile’s <code>B.E.P Fairy Tech Util</code> folder. <code>LegacyCopy(sourceFile, feature, destinationFileName)</code> copies an existing file only when the destination is missing. A mod adding its own data should choose a distinct folder name.</p>`
  },
  {
    id: "api-menu", title: "Extra menu callbacks",
    html: `<p>In <code>BEPFTU.ExtraMenu/Buttons.xml</code>, the <code>Action</code> element names the declaring assembly (simple name), fully qualified type and method. Put a public static parameterless method returning <code>void</code> on a public type in the providing mod. An optional <code>visibleWhen</code> on the same type must return <code>bool</code>. The menu calls the visibility check while building its choices, so keep that check free of side effects.</p>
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
<p>Built-in menu actions provide <code>IsAvailable()</code> along with <code>BEPSaveBattleFormation.ExMenuActions.Open()</code>, <code>BEPPageAppend.ExMenuActions.OpenInscription()</code> and <code>OpenCoreFusion()</code>, <code>BEPRaidBattle.ExMenuActions.OpenRaids()</code> or <code>BEPLibraryShop.ExMenuActions.OpenShop()</code>. Each requires its owning module and the corresponding game screen. ExtraManual registers its content through XML.</p>
<p><code>BEPFTU.SimulationBattle.MenuActions.Open()</code> opens the floor picker for <a href="#play-sparring">Floor Sparring</a>. <code>BEPFTU.PageExplorationBattle.MenuActions.Toggle()</code> switches between <a href="#play-exploration">exploration</a> and the campaign. Check the corresponding class’s <code>IsAvailable()</code> first.</p>
<p>Other Library screens include <code>BEPFTU.BattlePageDescSize.Entry.Open()</code> for <a href="#play-page-size">description size</a>, <code>BEPFTU.Record.Gallery.Open()</code> for <a href="#play-record">recordings</a> and <code>BEPFTU.DevAnimationEditer.AnimationEditorInitializer.Open()</code> for the <a href="#play-animation">animation editor</a>. Call these when the feature is active and other popups are closed.</p>`
  },
  {
    id: "api-hands", title: "Extra hand scripts and page movement",
    html: `<p><code>BEPFTU.ExtraHand.dll</code> owns the <code>BEPKeywordSet.ExtendedHand_*</code> types. A hand declared with local ID <code>reserve</code> by package <code>example.mod</code> has runtime ID <code>example.mod:reserve</code>. <code>ExtendedHand_Catalog.Find(id)</code> returns its definition or null. <code>GetDefaultHand(LorId)</code> returns a registered routing ID or null.</p>
<p><code>ExtendedHand_Runtime.MoveTo</code> moves a physical page while preserving its state. <code>AddNew</code> creates a battle copy from a printed ID and returns null on failure. <code>GetPages</code> snapshots unassigned pages, and <code>GetHandId</code> returns null for a page outside an unassigned extra-hand slot. <code>ReturnToHand</code> moves an eligible copy back to the ordinary hand. Subscribe to <code>Changed</code> to refresh your view for the affected unit and unsubscribe when the view closes.</p>
<pre><code>public static bool Store(BattleUnitModel unit, BattleDiceCardModel page)
{
    return BEPKeywordSet.ExtendedHand_Runtime.MoveTo(unit, page, "example.mod:reserve");
}</code></pre>
<h3>Customize an individual hand</h3>
<p>Set <code>&lt;Script&gt;Reserve&lt;/Script&gt;</code> on the hand and declare a public concrete <code>BEPExtraHand_Reserve</code> with a public parameterless constructor. Util creates an instance for each owner/hand pair. A transfer calls <code>OnPageMoved</code> on departure and <code>OnPageAdded</code> on arrival. Other hooks include <code>OnPageUsed</code>, <code>OnStartBattle</code>, <code>OnRoundStart</code> and <code>OnRoundEnd</code>. <code>OnDrawPage</code> can set the displayed <code>Tint</code> and optional <code>Number</code> for that draw.</p>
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
    id: "api-dice", title: "Coins, special dice and Resonance",
    html: `<p>Use <code>BEPKeywordSet.DiceUtilities</code> from <code>BEPFTU.ExtraDice.dll</code>. <code>TryConvertToCoin(page, diceIndex, coinPower, resonance)</code> operates on a single playing page and takes a zero-based printed die index. <code>SetBasePower</code> sets the signed base for its first coin. <code>TryGetCoinResult</code> returns the last recorded flip for the die. Check its boolean return before using the two outputs. A heads result can have a delta of zero.</p>
<pre><code>public static bool DidRollHeads(BattleDiceBehavior die)
{
    return BEPKeywordSet.DiceUtilities.TryGetCoinResult(die, out bool heads, out _)
        &amp;&amp; heads;
}</code></pre>
<p><code>MarkNonStandardDie(LOR_DiceSystem.DiceBehaviour definition)</code> marks a custom definition and its future native copies. <code>IsNonStandardDie(BattleDiceBehavior die)</code> checks a live die, including counter dice and the special types recognized by Util.</p>
<h3>Add a special die effect</h3>
<p>Add a public subclass of <code>BEPExtraDice_Base</code> with a public parameterless constructor to your mod’s DLL. This example adds the specified Power before the die rolls.</p>
<pre><code>public sealed class BEPExtraDice_MyBoost : BEPKeywordSet.BEPExtraDice_Base
{
    public override void BeforeRollDice(BattleDiceBehavior die, int power)
    {
        die.ApplyDiceStatBonus(new DiceStatBonus { power = power });
    }
}</code></pre>
<p>Omit the <code>BEPExtraDice_</code> prefix from the class name in the <a href="#xml-dice">die definition XML</a>. With this definition, setting <code>BEPExtraDice="MyAmber"</code> on a Combat Page adds 2 Power.</p>
<pre><code>&lt;Die Id="MyAmber" Color="#FFAA44" Effect="MyBoost" Power="2"/&gt;</code></pre>
<p>Override <code>AfterRollDice(BattleDiceBehavior die, int power)</code> to act after the roll. For both methods, <code>BEPExtraDicePower</code> on the page overrides the default <code>power</code>. All dice using the same definition share one instance, so keep per-die state separate.</p>
<h3>Change die types during a reception</h3>
<p><code>DiceUtilities.TryChangeDieType</code> changes the dice on one copy of a page for the rest of the reception. The change persists when you draw that copy again. Other pages with the same ID are unaffected. Pass <code>0</code> for the first printed die or <code>-1</code> for all dice.</p>
<pre><code>public static bool MakeAllDiceVoid(BattlePlayingCardDataInUnitModel page)
{
    return BEPKeywordSet.DiceUtilities.TryChangeDieType(page, -1, BEPKeywordSet.ExtraDieType.Void);
}</code></pre>
<p><code>BEPKeywordSet.ExtraDieType</code> accepts <code>Normal</code>, <code>Retained</code>, <code>Linked</code>, <code>Guaranteed</code>, <code>Subtractive</code>, <code>Coin</code> and <code>Void</code>. For <code>Coin</code>, set <code>coinPower</code> to the modifier on heads (default 0) and pass <code>resonance: true</code> for a Resonance Coin.</p>
<p><code>DiceUtilities.IsVoidDie(die)</code> identifies a live Void die. It always rolls 1 and cannot carry die abilities. See the <a href="#xml-dice">Void Claw XML example</a> to change the opposing page on hit.</p>
<h3>Choose the timing for a Resonance effect</h3>
<p><code>GetResonance(Faction)</code> and the owner overload read that side’s heads in the current Scene. <code>TryGetResonanceAtRoll</code> returns the value immediately after this coin’s roll. <code>TryGetResonanceAtEvent</code> reads the current value for a live coin at hit/clash time. <code>TryGetResonanceOnUse</code> reads the value when a page is used. <code>HasResonance*</code> tests an inclusive threshold.</p>
<p>Implement <code>BEPKeywordSet.IResonanceListener.OnResonanceEvent(Resonance_Context context)</code> on an equipped passive, a playing page’s ability, or a coin die’s ability. Reference Base as well as ExtraDice for <code>Resonance_Context</code> and <code>Resonance_Timing</code>. The context exposes <code>Page</code>, <code>Owner</code>, <code>Target</code>, <code>Die</code>, <code>Timing</code> and <code>Resonance</code>. A page-use event can have no die. Its timings are <code>OnRoll</code>, <code>OnUse</code>, <code>OnHit</code>, <code>OnClashWin</code> and <code>OnClashLose</code>.</p>`
  },
  {
    id: "api-keywords", title: "Keywords and physical page state",
    html: `<p><code>BEPKeywordSet.Keyword_Utilities</code> in <code>BEPFTU.ExtraKeyword.dll</code> works with a specific unit or battle copy. <code>BEPKeywordSet.Page_Keywords</code> reads the configuration for a printed <code>LorId</code>. Choose the former for changes made during battle and the latter to inspect a page definition.</p>
<table><thead><tr><th>Mechanic</th><th>Methods and usage</th></tr></thead><tbody>
<tr><td>Reminiscence</td><td><code>ReturnCard(owner, page, turn)</code> starts a wait. <code>AddTurnReturnCard</code> adjusts it by a signed number of Scenes. <code>TryGetRecollectionRemaining</code> checks one physical page. <code>GetRecollectionPages</code> snapshots the waiting copies.</td></tr>
<tr><td>Evolution</td><td><code>IsEvolutionPage</code> checks the current face. <code>IsEvolvedPage</code> checks the history of that particular copy. <code>AdvanceEvolutionInHand</code> advances it by one use.</td></tr>
<tr><td>Incineration</td><td><code>CanIncinerate(owner, page)</code> also checks ownership/hand and available Light. For Evolution and Incineration counts, choose <code>Scene</code>, <code>Wave</code> or <code>Reception</code> and a scope of <code>Self</code> or <code>All</code>.</td></tr>
<tr><td>Poison</td><td><code>AddPoison(unit, 5)</code> immediately adds 5 stacks of Poison. <code>GetPoison(unit)</code> returns the current stack count or 0 if absent. <code>HasPoison(unit)</code> checks for any Poison. <code>HasPoisonAtLeast(unit, 3)</code> checks for 3 or more stacks.</td></tr>
<tr><td>Other queries</td><td><code>IsBannedPage</code> checks restrictions. <code>AddInstantNextScene</code> schedules Instant for the next Scene. <code>Page_Keywords</code> also queries Choice targets, Incineration cost, base power and Group Combat count.</td></tr></tbody></table>
<h3>Add a hand shortcut</h3>
<p>Add a public subclass of <code>BEPExtraKeyword_Base</code> to your mod. Give it a unique name and a public parameterless constructor. In this example, hovering over an Evolution page in hand and pressing <kbd>A</kbd> advances that copy by one use.</p>
<pre><code>using BEPKeywordSet;

public sealed class BEPExtraKeyword_Advance : BEPExtraKeyword_Base
{
    public override bool OnA(ExtraKeywordContext context)
    {
        if (context.IsSelected) return false;
        return Keyword_Utilities.AdvanceEvolutionInHand(context.Owner, context.Card);
    }
}</code></pre>
<p>In the <a href="#xml-keywords">keyword definition XML</a>, add <code>&lt;Keyword Id="MyAdvance" Effect="Advance"/&gt;</code> under <code>ExtraKeywords</code>. Add <code>&lt;li&gt;MyAdvance&lt;/li&gt;</code> alongside <code>Evolution</code> in the page’s <code>BEPExtraKeyword</code> list.</p>
<p>The battle hand calls <code>OnTab</code>, <code>OnShift</code> or <code>OnA</code> for the pressed key in <code>li</code> order. The first handler to return <code>true</code> consumes the input, skipping later handlers and the normal action. Return <code>false</code> to pass the input along.</p>
<p>Pages sharing a keyword ID share one instance. <code>ExtraKeywordContext</code> exposes the keyword <code>Id</code>, <code>Card</code>, <code>Owner</code>, <code>IsSelected</code> and <code>ShiftHeld</code>. <code>GetArgument(name)</code> returns the argument as a string or <code>null</code> if absent.</p>
<h3>Ability hooks</h3>
<p>A <code>Recollection_Ability</code> subclass can override <code>UnconfiguredWait</code> as a fallback for a page without an XML wait. Call the base use hook at the point where a conditional ability should start its wait. Active passives can implement <code>Recollection_IWaitModifier.AdditionalRecollectionWait(page)</code> to adjust the scripted countdown. Subclass <code>Incineration_Ability</code> and implement <code>OnIncinerate(owner, page)</code> to run an XML-selected burn effect.</p>
<p>For a generated page, <code>Page_Keywords.SetGeneratedPageKeywords(id, wait, nextFace)</code> records its wait and Choice target. Clear this registration with <code>(id, 0, null)</code> when the generated definition is removed. The <code>Keyword_Utilities</code> extra-hand and dice forwarding methods need ExtraHand or ExtraDice active for those features to work.</p>`
  },
  {
    id: "api-sparring", title: "Add a hand action for sparring opponents",
    html: `<p>To let a <a href="#play-sparring">Floor Sparring</a> opponent consider your mod’s hand action, reference <code>BEPFTU.SimulationBattle.dll</code>. In the <code>BEPFTU.SimulationBattle</code> namespace, call <code>SimulationHandActions.Register(id, preview, execute)</code> with the two callbacks below. Include your mod ID in the action ID because registering an existing ID replaces its callbacks.</p>
<ol>
<li><code>preview(HandActionState state, int index)</code> can run repeatedly during evaluation. Read the page ID at the zero-based position <code>state.Hand[index]</code>. Account for <code>ReservedLight</code> if the action spends Light. Return <code>null</code> when unavailable or a predicted <code>HandActionEffect</code> when available. Leave the battle state unchanged.</li>
<li><code>execute(BattleUnitModel owner, BattleDiceCardModel page)</code> receives the physical page only if the opponent chooses the action. Perform the action here and return <code>true</code> on success.</li>
</ol>
<p>For an action that discards the selected page, restores 1 Light and draws one page, the preview can return this result.</p>
<pre><code>return new HandActionEffect { Discard = true, Light = 1, Draw = 1 };</code></pre>
<p>If you know the exact pages gained, <code>GainedPages</code> takes precedence over <code>Draw</code>. List additional pages lost in <code>LostPages</code>, excluding the selected page. <code>CostAfter</code> is the resulting cost. <code>Light</code> and <code>Stagger</code> are signed changes.</p>`
  },
  {
    id: "api-pages", title: "Inscribed pages and fusions",
    html: `<p><code>BEPPageAppend.PageInscriptionApi</code> in <code>BEPFTU.PageAppend.dll</code> exposes API version <code>1</code>. <code>GetCreatedPages()</code> includes equipped player inscriptions. Treat these definitions and the material books returned by <code>GetReservedKeyPageMaterials()</code> as read-only. <code>GetKeyPageFusionId(book)</code> returns the persistent identity of a fused key-page instance or null for an ordinary book.</p>
<p>Use <code>CopyTemporary(owner, source)</code> to borrow an active player inscription for a battle. <code>CreateTemporary(owner, basis, material, baseDie, materialDie, effectOnly)</code> builds a battle-only page from ordinary source pages. The material must satisfy the ordinary inscription rules. Die indices start at zero. Passing -1 for both keeps the base dice. To copy just a die ability, specify both indices and a material die that has an ability.</p>
<pre><code>var apiOwner = "example.mod";
var pages = BEPPageAppend.PageInscriptionApi.GetCreatedPages();
if (pages.Count &gt; 0)
{
    var copy = BEPPageAppend.PageInscriptionApi.CopyTemporary(apiOwner, pages[0]);
    // Use copy.id in the battle deck. Keep the copy until that deck has finished.
}</code></pre>
<p>When the wave or battle is finished using the copies, call <code>ReleaseTemporary(owner, pages)</code> or <code>ClearTemporary(owner)</code> with your package ID. Temporary pages are excluded from player inventory; keep their IDs out of persistent decks. <code>GetDeploymentLibrarians(controller)</code> enumerates the selected participants checked by reception equipment restrictions.</p>`
  },
  {
    id: "api-routes", title: "Selecting a custom reception",
    html: `<p><code>BEPFTU.CustomReceptionLine.ReceptionRoutes</code> exposes the route selection used by the reception list. Pass the live <code>UI.UIInvitationPanel</code> while its map is available. <code>AvailableStages(panel)</code> enumerates playable stages on visible, unlocked routes. <code>CanSelect(panel, stage)</code> checks eligibility. <code>Select(panel, stage)</code> attempts to open the route and select the stage, and returns whether the operation succeeded.</p>
<pre><code>public static bool SelectNext(UI.UIInvitationPanel panel, StageClassInfo stage)
{
    return BEPFTU.CustomReceptionLine.ReceptionRoutes.Select(panel, stage);
}</code></pre>
<p>Selection opens the relevant game UI. Let the game start the reception and process the result. The module records a victory launched on that route and associates its <code>Story</code> snapshot with the current save slot. Stage order, entry conditions and layout are declared in <code>BEPFTU.CustomReceptionLine/StoryLines.xml</code>.</p>`
  },
  {
    id: "api-symbols", title: "Granting battle symbols, checking ownership and scripting effects",
    html: `<p>Reference <code>Features/CustomBattleSymbol/BEPFTU.CustomBattleSymbol.dll</code>. In <a href="#xml-symbols">Symbols.xml</a>, use <code>grantscript</code> to check how librarians earn a symbol and <code>script</code> to apply its effects while equipped.</p>
<h2>Queue a reward after three hits</h2>
<p>Add <code>&lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;</code> to the <code>Symbol</code> for Stargazer’s Eye and compile this class into the provider’s DLL.</p>
<pre><code>using BEPFTU.CustomBattleSymbol;

public sealed class BEPCustomBattleSymbol_ObserveStars : BattleSymbolGrantScript
{
    private int hits;

    public override void OnSucceedAttack(BattleDiceBehavior behavior)
    {
        if (++hits == 3) TryQueueReward();
    }
}</code></pre>
<p><code>BattleSymbolGrantScript</code> derives from <code>PassiveAbilityBase</code>. Its <code>id</code> is the symbol’s <code>LorId</code>. The helper <code>protected bool TryQueueReward(bool requireVictory = false)</code> queues the symbol for the current librarian and returns <code>true</code> on success. Use <code>TryQueueReward(requireVictory: true)</code> to require a win. A class deriving directly from <code>PassiveAbilityBase</code> can call <code>BattleSymbols.TryQueueReward(owner, id)</code>.</p>
<ul>
<li>Only participants in regular receptions who have yet to earn the symbol receive these events. Unequipped symbols count as owned. Once the reward is queued, checks for that librarian and symbol stop for the rest of the reception.</li>
<li>Each reception uses one instance per librarian, symbol and grant class. When a new Act begins, <code>owner</code> updates and <code>hits</code> carries over. The next reception starts at zero. If you override <code>Init(BattleUnitModel self)</code>, call <code>base.Init(self)</code> each time and preserve any counters that should carry over between Acts.</li>
<li>Callbacks such as <code>OnRoundStart</code>, <code>OnStartBattle</code>, <code>OnRollDice</code>, <code>OnSucceedAttack</code> and <code>OnBattleEnd</code> run after all regular passives and equipped symbols have handled the same event. The game does not equip grant scripts as passives and ignores callback return values.</li>
<li>Use <code>OnUnitCreated</code> when a librarian enters battle and <code>OnBattleEnd</code> at the end of each Act. Grant checks skip passive list maintenance events (<code>OnCreated</code> and <code>OnDestroyed</code>) and stat queries. <code>ChangeDiceResult</code> sees the roll after passive effects. Changing the result argument in a grant check leaves the actual roll unchanged.</li>
</ul>
<h2>Grant a symbol by ID from another event</h2>
<p>To award a symbol from a separate event in your mod, build a <code>LorId</code> from the symbol provider’s package ID and the symbol’s numeric ID. Replace <code>example.mod</code> with the provider’s package ID.</p>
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
<h2>Award a symbol when a reception ends</h2>
<p>Call <code>FlagInBattle(owner)</code> for each librarian who meets your condition in battle. <code>TryQueueReward</code> accepts a participant’s <code>BattleUnitModel</code> or <code>UnitBattleDataModel</code>. Omit the third argument to allow defeat, or pass <code>requireVictory: true</code> to require victory in the entire reception.</p>
<p>A return value of true means the call queued a reward or relaxed a previous victory requirement. The method returns false for an unregistered symbol, an ineligible librarian, an existing owner or a redundant request. Requests survive Act and floor changes, including the librarian’s death. Abandoned receptions, sparring and exploration do not pay out.</p>
<p>At the end of the reception, a qualifying request or XML <a href="#xml-symbols"><code>Reward</code></a> adds the symbol unequipped and displays it on the results screen. Each librarian earns it once. For participation or victory at a specific reception, XML alone is sufficient. <code>Condition</code> supplies display text.</p>
<h2>Grant immediately</h2>
<p><code>IsRegistered(id)</code> checks whether the definition loaded. <code>TryGrant</code> adds the symbol unequipped and returns true only on first acquisition. For a permanent reward, pass the <code>UnitDataModel</code> of a librarian in the campaign roster. The game stores the new symbol at the next campaign save. Grants to guests or a temporary exploration roster do not persist in the campaign.</p>
<p><code>TryEquip(librarian, eye)</code> and <code>TryUnequip(librarian, eye)</code> return true when the equipment changes. Both return false if the librarian lacks the symbol or the change would exceed either the regular or extended attribution budget. Change equipment before battle unit initialization. See <a href="#play-symbols">equipping and saving symbols</a>.</p>
<h2>Check ownership and equipment</h2>
<p>These static methods on <code>BattleSymbols</code> include unequipped symbols by default. Pass <code>equippedOnly: true</code> as the last argument to check equipped symbols, including those with their appearance hidden.</p>
<table><thead><tr><th>Call</th><th>Units checked</th></tr></thead><tbody>
<tr><td><code>AnyInLibrary(eye)</code></td><td>Any librarian on an unlocked floor outside battle.</td></tr>
<tr><td><code>AnyInTeam(owner.faction, eye, equippedOnly: true)</code></td><td>Any unit registered to that faction in the current battle. Defeated units count while still registered.</td></tr>
<tr><td><code>HasSymbol(unit, eye)</code></td><td>One specific <code>UnitDataModel</code> or <code>BattleUnitModel</code>.</td></tr>
</tbody></table>
<h2>Run effects on the game’s battle symbol events</h2>
<p>For <code>&lt;script&gt;Stargazer&lt;/script&gt;</code>, put the following public class in a DLL under the provider’s <code>Assemblies</code> folder. Derive from <code>PassiveAbilityBase</code> and keep a public parameterless constructor. This effect gives the wearer 1 Haste at the start of each Scene.</p>
<pre><code>public sealed class BEPCustomBattleSymbol_Stargazer : PassiveAbilityBase
{
    public override void OnRoundStart()
    {
        owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Quickness, 1, owner);
    }
}</code></pre>
<p>When a battle unit initializes, the game creates separate script instances for its equipped symbols. The game calls <code>OnRoundStart()</code> at the start of a Scene, <code>OnStartBattle()</code> at combat start and <code>OnRollDice(BattleDiceBehavior behavior)</code> on a die roll, alongside native battle symbol effects. Register each script in XML only. Adding it manually to the passive list would trigger it twice. The package includes both examples under <code>Examples/CustomBattleSymbol</code>.</p>`
  },
  {
    id: "api-accessories", title: "Shop accessory effects",
    html: `<p>Reference <code>BEPFTU.Shop.dll</code> and derive from <code>BEPLibraryShop.AccessoryEffect</code>. For <code>&lt;Script&gt;Lens&lt;/Script&gt;</code>, define one public concrete <code>BEPAccessories_Lens</code> with a public parameterless constructor in a DLL under the declaring mod’s <code>Assemblies</code> directory. The simple class name must be unique within that provider.</p>
<pre><code>public sealed class BEPAccessories_Lens : BEPLibraryShop.AccessoryEffect
{
    public override int GetMaxHpBonus(UnitDataModel wearer) =&gt; 3;
}</code></pre>
<p>Each participating unit/accessory pair gets a battle script instance for the reception. <code>OnReceptionStart</code> runs at its first appearance. <code>OnWaveStart</code> and <code>OnRoundStart</code> provide the wave and Scene hooks. The page, die, hit, clash and discard hooks receive the native game model for that event.</p>
<p><code>ModifyIncomingAttack(attacker, damage)</code> returns the adjusted base attack damage before the native calculation. <code>OnTakeDamage</code> receives actual HP lost when the wearer survives, including status damage where the attacker can be null. <code>GetMaxHpBonus(wearer)</code> can run on a separate instance before a battle owner exists. Read its argument and return the bonus without changing state.</p>`
  },
  {
    id: "api-index", title: "DLL, type and member index",
    html: `<p>Expand an assembly, then a type, to see the signatures from the distributed DLLs. The index includes 183 exported types across 25 assemblies, their declared public members, and protected members for subclass authors. Accessors are grouped into properties or events. Inherited game and framework members are documented by their declaring libraries.</p>
<p><code>Bootstrap</code>, <code>Entry</code> and the initializer classes run through the loader. Formation presets and <code>LibraryShopXml</code> are serialization models. <code>ReceptionListView</code> is a Unity component. Built-in accessory classes implement the shop’s effects. The <code>PackageId</code> constants on some feature entry classes identify content IDs; use <code>BEPFTU.Base.ModPaths.PackageId</code> to identify the Util mod.</p>` +
      window.BEPApiIndex("en")
  }
];
