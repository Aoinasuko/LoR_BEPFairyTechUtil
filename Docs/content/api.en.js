window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["api-en"] = [
  {
    id: "api-integration", title: "Referencing the DLLs",
    html: `<p>To use C# scripts in your mod, reference <code>LibraryOfRuina_Data/Managed/Assembly-CSharp.dll</code> from your game installation and the Util DLLs for the features you use. For Unity types, add the relevant assemblies, such as <code>UnityEngine.CoreModule.dll</code>, from the same <code>Managed</code> folder.</p>
<table><thead><tr><th>Reference in the installed Util package</th><th>Use</th></tr></thead><tbody>
<tr><td><code>Assemblies/HermesAssemblies/BEPFTU.Base.dll</code></td><td>Feature status, save paths, checks for placeholder pages and shared Resonance types.</td></tr>
<tr><td><code>Features/&lt;id&gt;/BEPFTU.&lt;id&gt;.dll</code></td><td>ExtraMenu and the optional features. Replace both occurrences of <code>&lt;id&gt;</code> with the exact ID from the <a href="#xml-features">feature list</a>. For extra hands, use <code>Features/ExtraHand/BEPFTU.ExtraHand.dll</code>.</td></tr>
</tbody></table>
<p>Set Copy Local to false for these references and place your own DLL in your mod’s <code>Assemblies</code> folder. Device Of Hermes initializes Base, which registers the selected features. List the required features in your installation instructions and ask players to load your mod after Util.</p>
<p>The game supplies types such as <code>LorId</code>, <code>BattleUnitModel</code> and <code>DiceCardAbilityBase</code>. A Util namespace can differ from the DLL name. For example, reference <code>BEPFTU.ExtraDice.dll</code> for <code>BEPKeywordSet.DiceUtilities</code>.</p>
<p>Replace <code>example.mod</code> below with the package ID of the mod providing the content. XML paths are relative to your mod’s root unless they refer to a bundled example. You can use built-in effects through XML without compiling a DLL. When a C# example shows just a method, place it inside a class in your mod.</p>`
  },
  {
    id: "api-base", title: "Active features and save paths",
    html: `<p><code>BEPFTU.Base.Features</code> exposes the module catalog after Base initializes. <code>IsActive(id)</code> reports a successful registration in the current session. <code>IsEnabled(id)</code> reads the selection for the next launch. The two values can differ after the player changes settings, or if registration failed.</p>
<pre><code>bool diceAvailable = BEPFTU.Base.Features.IsActive("ExtraDice");</code></pre>
<p><code>All</code> lists every <code>Feature</code> in the <a href="#xml-features">manifest</a>. <code>Visible</code> includes only the entries shown in Feature settings. Use <code>Id</code>, <code>Dll</code>, <code>Japanese</code> and <code>English</code> to identify each entry. <code>Required</code> marks mandatory features, <code>DefaultEnabled</code> gives the initial selection, <code>Hidden</code> excludes the entry from settings and <code>RequiresMod</code> identifies a required external mod.</p>
<p><code>Active</code> enumerates the IDs registered this session. <code>SetEnabled(string id, bool enabled)</code> saves the next launch’s selection for a visible optional feature and updates dependencies. Base and ExtraMenu are required. Keep optional DLL types out of methods and classes that must load when the DLL is absent.</p>
<p>Use <code>BEPFTU.Base.ExplorationServices.Active</code> to detect when the player is exploring. <code>Features.IsActive("PageExplorationBattle")</code> checks whether the feature loaded. For example, <a href="#play-favorite-folder">Favorite folders</a> uses the former to separate campaign and exploration assignments.</p>
<p><code>BEPFTU.Base.ModPaths.PackageId</code> is <code>bep.fairytechutil</code>. <code>ModRoot</code> is the installed Util directory. <code>SaveFolder(string feature)</code> takes one directory name, creates that directory under the game profile’s <code>B.E.P Fairy Tech Util</code> folder and returns its absolute path. <code>LegacyCopy(sourceFile, feature, destinationFileName)</code> copies an existing file only when the destination is missing. Use a distinct folder name for your mod’s own data.</p>
<h3>Recognize placeholder pages</h3>
<p>When a feature or ingredient is unavailable, a placeholder can retain the original page ID. When selecting materials, pass the Combat Page definition to <code>BEPFTU.Base.PageProtection.IsBlank(card)</code> or the Key Page definition to <code>BEPFTU.Base.PageProtection.IsBroken(book.ClassInfo)</code>. If the result is <code>true</code>, skip that candidate and keep the saved ID so the original page can be restored.</p>`
  },
  {
    id: "api-menu", title: "Extra menu callbacks",
    html: `<p>This implementation of the Ledger button in the <a href="#xml-menu">menu XML example</a> displays how many distinct Combat Pages the player has inscribed. Reference <code>BEPFTU.Base.dll</code> and <code>BEPFTU.PageAppend.dll</code>, then add this class to your mod’s DLL.</p>
<pre><code>namespace ExampleMod
{
    public static class LibraryActions
    {
        public static bool CanOpenLedger() =&gt;
            BEPFTU.Base.Features.IsActive("PageAppend") &amp;&amp; UI.UIAlarmPopup.instance != null;

        public static void OpenLedger()
        {
            int count = BEPPageAppend.PageInscriptionApi.GetCreatedPages().Count;
            UI.UIAlarmPopup.instance.SetAlarmText("Distinct inscribed pages " + count);
        }
    }
}</code></pre>
<pre><code>&lt;Action assembly="ExampleMod" type="ExampleMod.LibraryActions"
        method="OpenLedger" visibleWhen="CanOpenLedger" /&gt;</code></pre>
<p>Place the <code>Action</code> inside the <code>Button</code> in <code>BEPFTU.ExtraMenu/Buttons.xml</code>. Replace <code>ExampleMod</code> in <code>assembly</code> with the assembly name of the mod providing the button, without the file extension. Set <code>type</code> to the public class name including its namespace. If you rename the class or methods, update the XML to match.</p>
<p>Declare a parameterless <code>public static void</code> method for <code>method</code> and an optional parameterless <code>public static bool</code> method for <code>visibleWhen</code> on that same type. The menu checks visibility both when it opens and when the player clicks, so keep that check free of side effects.</p>
<p>Built-in menu actions provide <code>IsAvailable()</code> along with <code>BEPSaveBattleFormation.ExMenuActions.Open()</code>, <code>BEPPageAppend.ExMenuActions.OpenInscription()</code> and <code>OpenCoreFusion()</code>, <code>BEPRaidBattle.ExMenuActions.OpenRaids()</code> or <code>BEPLibraryShop.ExMenuActions.OpenShop()</code>. Each requires its owning module and the corresponding game screen. ExtraManual registers its content through XML.</p>
<p><code>BEPFTU.SimulationBattle.MenuActions.Open()</code> opens the floor picker for <a href="#play-sparring">Floor Sparring</a>. <code>BEPFTU.PageExplorationBattle.MenuActions.Toggle()</code> switches between <a href="#play-exploration">exploration</a> and the campaign. Check the corresponding class’s <code>IsAvailable()</code> first.</p>
<p>Other Library screens include <code>BEPFTU.BattlePageDescSize.Entry.Open()</code> for <a href="#play-page-size">description size</a>, <code>BEPFTU.Record.Gallery.Open()</code> for <a href="#play-record">recordings</a> and <code>BEPFTU.DevAnimationEditer.AnimationEditorInitializer.Open()</code> for the <a href="#play-animation">animation editor</a>. Call these when the feature is active and other popups are closed.</p>`
  },
  {
    id: "api-hands", title: "Extra hand scripts and page movement",
    html: `<p>Reference <code>BEPFTU.ExtraHand.dll</code>. The <a href="#xml-hands">extra hand XML example</a> gives the Archive hand the local ID <code>archive</code>. In the runtime ID <code>example.mod:archive</code>, replace the part before the colon with the hand provider’s package ID and the part after it with the hand’s <code>Id</code>.</p>
<p><code>BEPKeywordSet.ExtendedHand_Catalog.Find(id)</code> returns the hand definition. <code>GetDefaultHand(LorId)</code> returns the hand ID registered for a page. Both return <code>null</code> if there is no matching registration.</p>
<p><code>ExtendedHand_Runtime.MoveTo</code> moves a physical page while preserving its state. <code>AddNew</code> creates a battle copy from a printed ID and returns null on failure. <code>GetPages</code> snapshots unassigned pages, and <code>GetHandId</code> returns null for a page outside an unassigned extra-hand slot. <code>ReturnToHand</code> moves an eligible copy back to the ordinary hand. Subscribe to <code>Changed</code> to refresh your view for the affected unit and unsubscribe when the view closes.</p>
<pre><code>public static bool Store(BattleUnitModel unit, BattleDiceCardModel page)
{
    return BEPKeywordSet.ExtendedHand_Runtime.MoveTo(unit, page, "example.mod:archive");
}</code></pre>
<h3>Customize an individual hand</h3>
<p>Add <code>&lt;Script&gt;Archive&lt;/Script&gt;</code> to the <code>Hand</code> and declare a public concrete class <code>BEPExtraHand_Archive</code> with a public parameterless constructor. If you change <code>Archive</code>, match the <code>Script</code> value to the suffix after <code>BEPExtraHand_</code>. This example displays the number of pages in that hand that have yet to be assigned to Speed dice.</p>
<p>Util creates an instance for each owner and hand. A transfer calls <code>OnPageMoved</code> on departure and <code>OnPageAdded</code> on arrival. Other hooks include <code>OnPageUsed</code>, <code>OnStartBattle</code>, <code>OnRoundStart</code> and <code>OnRoundEnd</code>. Use <code>OnDrawPage</code> to set the displayed <code>Tint</code> and optional <code>Number</code>.</p>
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
<p>Add this definition to your mod’s <a href="#xml-dice"><code>BEPFTU.ExtraDice/ExtraDice.xml</code></a>. The <code>Effect</code> value <code>MyBoost</code> is the part of the class name after <code>BEPExtraDice_</code>. Update it if you rename the class.</p>
<pre><code>&lt;ExtraDice&gt;
  &lt;Die Id="MyAmber" Color="#FFAA44" Effect="MyBoost" Power="2"/&gt;
&lt;/ExtraDice&gt;</code></pre>
<p>Set <code>BEPExtraDice="MyAmber"</code> on a Combat Page’s <code>Behaviour</code> to add 2 Power to that die. Replace <code>MyAmber</code> with a die ID unique across mods. Use the same spelling in the <code>Die</code> element’s <code>Id</code> and the <code>Behaviour</code> element’s <code>BEPExtraDice</code>.</p>
<p>Override <code>AfterRollDice(BattleDiceBehavior die, int power)</code> to act after the roll. For both methods, <code>BEPExtraDicePower</code> on the page overrides the default <code>power</code>. All dice using the same definition share one instance, so keep per-die state separate.</p>
<h3>Change die types during a reception</h3>
<p><code>DiceUtilities.TryChangeDieType</code> changes the dice on one copy of a page for the rest of the reception. The change persists when you draw that copy again. Other pages with the same ID are unaffected. Pass <code>0</code> for the first printed die or <code>-1</code> for all dice.</p>
<pre><code>public static bool MakeAllDiceVoid(BattlePlayingCardDataInUnitModel page)
{
    return BEPKeywordSet.DiceUtilities.TryChangeDieType(page, -1, BEPKeywordSet.ExtraDieType.Void);
}</code></pre>
<p><code>BEPKeywordSet.ExtraDieType</code> accepts <code>Normal</code>, <code>Retained</code>, <code>Linked</code>, <code>Guaranteed</code>, <code>Subtractive</code>, <code>Coin</code> and <code>Void</code>. For <code>Coin</code>, set <code>coinPower</code> to the modifier on heads (default 0) and pass <code>resonance: true</code> for a Resonance Coin.</p>
<p><code>DiceUtilities.IsVoidDie(die)</code> identifies a live Void die. It always rolls 1 and cannot carry die abilities.</p>
<p>To turn every die on the opposing page into a Void die when your attack hits, add <code>Script="BEPVoidClaw"</code> to the attacking die’s <code>Behaviour</code>. ExtraDice supplies this ability. Giving the attacking die itself <code>BEPExtraDice="BEPVoid"</code> prevents the ability from triggering. See the <a href="#xml-dice">Combat Page XML example</a>.</p>
<h3>Choose the timing for a Resonance effect</h3>
<p><code>GetResonance(Faction)</code> and the owner overload read that side’s heads in the current Scene. <code>TryGetResonanceAtRoll</code> returns the value immediately after this coin’s roll. <code>TryGetResonanceAtEvent</code> reads the current value for a live coin at hit/clash time. <code>TryGetResonanceOnUse</code> reads the value when a page is used. <code>HasResonance*</code> tests an inclusive threshold.</p>
<p>Implement <code>BEPKeywordSet.IResonanceListener.OnResonanceEvent(Resonance_Context context)</code> on an equipped passive, a playing page’s ability, or a coin die’s ability. Reference Base as well as ExtraDice for <code>Resonance_Context</code> and <code>Resonance_Timing</code>. The context exposes <code>Page</code>, <code>Owner</code>, <code>Target</code>, <code>Die</code>, <code>Timing</code> and <code>Resonance</code>. A page-use event can have no die. Its timings are <code>OnRoll</code>, <code>OnUse</code>, <code>OnHit</code>, <code>OnClashWin</code> and <code>OnClashLose</code>.</p>`
  },
  {
    id: "api-keywords", title: "Keywords and physical page state",
    html: `<p><code>BEPKeywordSet.Keyword_Utilities</code> in <code>BEPFTU.ExtraKeyword.dll</code> works with a specific unit or battle copy. <code>BEPKeywordSet.Page_Keywords</code> reads the configuration for a printed <code>LorId</code>. Choose the former for changes made during battle and the latter to inspect a page definition.</p>
<table><thead><tr><th>Mechanic</th><th>Methods and usage</th></tr></thead><tbody>
<tr><td>Reminiscence</td><td><code>ReturnCard(owner, page, turn)</code> starts a wait. <code>AddTurnReturnCard</code> adjusts it by a signed number of Scenes. <code>TryGetRecollectionRemaining</code> checks one physical page. <code>GetRecollectionPages</code> snapshots the waiting copies.</td></tr>
<tr><td>Evolution</td><td><code>IsEvolutionPage</code> checks the current face. <code>IsEvolvedPage</code> checks the history of that particular copy. <code>AdvanceEvolutionInHand</code> advances a copy in the regular hand by one use without playing it.</td></tr>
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
<p>In your mod’s <a href="#xml-keywords"><code>BEPFTU.ExtraKeyword/ExtraKeywords.xml</code></a>, add <code>&lt;Keyword Id="MyAdvance" Effect="Advance"/&gt;</code> under <code>ExtraKeywords</code>. Set <code>Effect</code> to the class name after <code>BEPExtraKeyword_</code>. Replace <code>MyAdvance</code> with a keyword ID unique across mods and use it in the page’s <code>li</code> as well.</p>
<p>Place the following under the page’s <code>Card</code> element. Replace <code>103</code> with the target page ID and <code>3</code> with the required number of uses. The target must be a different page in the same mod for this example.</p>
<pre><code>&lt;BEPExtraKeyword&gt;
  &lt;li Uses="3" ID="103"&gt;Evolution&lt;/li&gt;
  &lt;li&gt;MyAdvance&lt;/li&gt;
&lt;/BEPExtraKeyword&gt;</code></pre>
<p>The battle hand calls custom <code>OnTab</code>, <code>OnShift</code> or <code>OnA</code> handlers for the pressed key in <code>li</code> order. The first handler to return <code>true</code> consumes the input, skipping later handlers and the normal action. Return <code>false</code> to pass the input along.</p>
<p>Pages sharing a keyword ID share one instance. <code>ExtraKeywordContext</code> exposes the keyword <code>Id</code>, <code>Card</code>, <code>Owner</code>, <code>IsSelected</code> and <code>ShiftHeld</code>. <code>GetArgument(name)</code> returns the value from <code>li</code> or the default from the definition as a string. It returns <code>null</code> if neither supplies the argument.</p>
<h3>Ability hooks</h3>
<p>A <code>Recollection_Ability</code> subclass can override <code>UnconfiguredWait(page)</code> for pages without a wait in XML. For a condition that applies on ordinary page use, check it in <code>OnUseCard()</code> and call <code>base.OnUseCard()</code> only when the wait should begin. Active passives can implement <code>Recollection_IWaitModifier.AdditionalRecollectionWait(page)</code> to adjust the countdown.</p>
<p>The <a href="#xml-keywords">Incineration XML example</a> uses the game’s <code>Script="drawCard"</code> to draw one page. To draw two instead, set <code>&lt;li Cost="1" Script="MyBurn"&gt;Incineration&lt;/li&gt;</code> and compile the class below into your mod. If you rename <code>MyBurn</code>, update the <code>Script</code> value and the suffix after <code>DiceCardSelfAbility_</code> together. Burning a page provides no attack target or die.</p>
<pre><code>public sealed class DiceCardSelfAbility_MyBurn : BEPKeywordSet.Incineration_Ability
{
    public override void OnIncinerate(BattleUnitModel owner, BattleDiceCardModel page)
    {
        owner.allyCardDetail.DrawCards(2);
    }
}</code></pre>
<p>For a generated page, <code>Page_Keywords.SetGeneratedPageKeywords(id, wait, nextFace)</code> records its Reminiscence wait and Choice target. Call <code>Page_Keywords.SetGeneratedPageKeywords(id, 0, null)</code> when removing the page definition. To control extra hands or dice through <code>Keyword_Utilities</code>, enable ExtraHand or ExtraDice respectively.</p>`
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
    html: `<p>Reference <code>BEPFTU.PageAppend.dll</code>. <code>BEPPageAppend.PageInscriptionApi.Version</code> gives the API version (currently <code>1</code>). <code>GetCreatedPages()</code> returns the player’s available inscription definitions, including equipped pages. Treat them and the material Key Pages returned by <code>GetReservedKeyPageMaterials()</code> as read-only. <code>GetKeyPageFusionId(book)</code> identifies a fused Key Page across saves and reloads. It returns <code>null</code> for an ordinary Key Page.</p>
<h3>Borrow a player inscription for battle</h3>
<p>Use <code>CopyTemporary(owner, source)</code> to create a battle copy. Replace <code>example.mod</code> in <code>Owner</code> with the package ID of your mod, which creates and releases the copy.</p>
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
<p>Keep the result of <code>BorrowedPages.BorrowFirst()</code> in <code>copy</code>. If it is non-null, pass <code>copy.id</code> to the battle deck. Call <code>BorrowedPages.Release(copy)</code> at the end of the Act or battle that last used it. To release every temporary page your mod created, call <code>PageInscriptionApi.ClearTemporary(owner)</code>. Temporary pages stay out of player inventory. Use permanent page IDs in saved decks.</p>
<h3>Create a temporary page from two ordinary Combat Pages</h3>
<p>Pass pages that meet the normal inscription requirements to <code>CreateTemporary(owner, basis, material, baseDie, materialDie, effectOnly)</code>. Die indices start at zero. Passing <code>-1</code> for both keeps the base dice. To copy just a die ability, set <code>effectOnly</code> to <code>true</code> and specify both the base die index and the index of a material die with an ability. Release the result in the same way as a borrowed copy.</p>
<p>Use <code>GetDeploymentLibrarians(controller)</code> to list the deployed librarians subject to reception equipment restrictions.</p>`
  },
  {
    id: "api-routes", title: "Selecting a custom reception",
    html: `<p><code>BEPFTU.CustomReceptionLine.ReceptionRoutes</code> exposes the route selection used by the reception list. Pass the live <code>UI.UIInvitationPanel</code> while its map is available. <code>AvailableStages(panel)</code> enumerates playable stages on visible, unlocked routes. <code>CanSelect(panel, stage)</code> checks eligibility. <code>Select(panel, stage)</code> attempts to open the route and select the stage, and returns whether the operation succeeded.</p>
<pre><code>public static bool SelectReception(UI.UIInvitationPanel panel, StageClassInfo stage)
{
    return BEPFTU.CustomReceptionLine.ReceptionRoutes.Select(panel, stage);
}</code></pre>
<p>The game starts the reception and handles the result. When the player wins a reception launched from that route, Util saves progress in the <code>Story</code> folder for the current save slot. Define stage order, entry conditions and layout in <code>BEPFTU.CustomReceptionLine/StoryLines.xml</code>.</p>`
  },
  {
    id: "api-symbols", title: "Granting battle symbols, checking ownership and scripting effects",
    html: `<p>Reference <code>Features/CustomBattleSymbol/BEPFTU.CustomBattleSymbol.dll</code>. In <a href="#xml-symbols">Symbols.xml</a>, use <code>grantscript</code> to name the class that checks acquisition conditions and <code>script</code> for the effect while equipped.</p>
<p>The package includes Stargazer’s Eye in <code>Examples/CustomBattleSymbol/</code>. Copy the <code>BEPFTU.CustomBattleSymbol/</code> folder with its images into your mod and add <code>Stargazer.cs.txt</code> to your project as <code>Stargazer.cs</code>. If you already have a <code>Symbols.xml</code>, merge the required <code>Symbol</code> entries and check their image paths and numeric IDs. The examples below explain the classes in that file. Include each class only once in your project.</p>
<h2>Queue a reward after three hits</h2>
<p>The bundled <code>&lt;Symbol id="1" position="Eye"&gt;</code> uses <code>&lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;</code> to select this class. For your own condition, set <code>grantscript</code> to the part of your class name after <code>BEPCustomBattleSymbol_</code>.</p>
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
<p>To award a symbol outside the grant script, build a <code>LorId</code> from the provider’s package ID and the symbol’s numeric ID. The example <code>ObservationRewards</code> class lets you do this from your own events. In both methods, replace <code>example.mod</code> with the symbol provider’s package ID and <code>1</code> with the target <code>Symbol</code> element’s <code>id</code>.</p>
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
<p>Call <code>ObservationRewards.FlagInBattle(owner)</code> for each librarian who meets your condition in battle. <code>TryQueueReward</code> accepts a participant’s <code>BattleUnitModel</code> or <code>UnitBattleDataModel</code>. Omit the third argument to allow defeat, or pass <code>requireVictory: true</code> to require victory in the entire reception.</p>
<p>A return value of true means the call queued a reward or relaxed a previous victory requirement. The method returns false for an unregistered symbol, an ineligible librarian, an existing owner or a redundant request. Requests survive Act and floor changes, including the librarian’s death. Abandoned receptions, sparring and exploration do not pay out.</p>
<p>At the end of the reception, a qualifying request or XML <a href="#xml-symbols"><code>Reward</code></a> adds the symbol unequipped and displays it on the results screen. Each librarian earns it once. For participation or victory at a specific reception, XML alone is sufficient. <code>Condition</code> supplies display text.</p>
<h2>Grant immediately</h2>
<p>Call <code>ObservationRewards.Grant(librarian)</code> for an immediate reward outside battle. <code>IsRegistered(id)</code> checks whether the definition loaded. <code>TryGrant</code> adds the symbol unequipped and returns true only on first acquisition. For a permanent reward, pass the <code>UnitDataModel</code> of a librarian in the campaign roster. The game stores the new symbol at the next campaign save. Grants to guests or a temporary exploration roster do not persist in the campaign.</p>
<p><code>TryEquip(librarian, eye)</code> and <code>TryUnequip(librarian, eye)</code> return true when the equipment changes. Both return false if the librarian lacks the symbol or the change would exceed either the regular or extended attribution budget. Change equipment before battle unit initialization. See <a href="#play-symbols">equipping and saving symbols</a>.</p>
<h2>Check ownership and equipment</h2>
<p>These static methods on <code>BattleSymbols</code> include unequipped symbols by default. Pass <code>equippedOnly: true</code> as the last argument to check equipped symbols, including those with their appearance hidden.</p>
<table><thead><tr><th>Call</th><th>Units checked</th></tr></thead><tbody>
<tr><td><code>AnyInLibrary(eye)</code></td><td>Any librarian on an unlocked floor outside battle.</td></tr>
<tr><td><code>AnyInTeam(owner.faction, eye, equippedOnly: true)</code></td><td>Any unit registered to that faction in the current battle. Defeated units count while still registered.</td></tr>
<tr><td><code>HasSymbol(unit, eye)</code></td><td>One specific <code>UnitDataModel</code> or <code>BattleUnitModel</code>.</td></tr>
</tbody></table>
<h2>Run effects on the game’s battle symbol events</h2>
<p>The sample’s <code>&lt;script&gt;Stargazer&lt;/script&gt;</code> gives the wearer 1 Haste at the start of each Scene. For your own effect, derive a public class from <code>PassiveAbilityBase</code> with a public parameterless constructor. Set <code>script</code> to the part of the class name after <code>BEPCustomBattleSymbol_</code> and put the compiled DLL in your mod’s <code>Assemblies</code> folder.</p>
<pre><code>public sealed class BEPCustomBattleSymbol_Stargazer : PassiveAbilityBase
{
    public override void OnRoundStart()
    {
        owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Quickness, 1, owner);
    }
}</code></pre>
<p>When a battle unit initializes, the game creates separate script instances for its equipped symbols. The game calls <code>OnRoundStart()</code> at the start of a Scene, <code>OnStartBattle()</code> at combat start and <code>OnRollDice(BattleDiceBehavior behavior)</code> on a die roll, alongside native battle symbol effects. Register each script in XML only. Adding it manually to the passive list would trigger it twice.</p>`
  },
  {
    id: "api-accessories", title: "Shop accessory effects",
    html: `<p>Reference <code>BEPFTU.Shop.dll</code> and derive from <code>BEPLibraryShop.AccessoryEffect</code>. The <a href="#xml-accessories">accessory XML example</a> uses <code>&lt;Script&gt;Lens&lt;/Script&gt;</code> to select this class. The Workshop Lens (accessory 701) increases the wearer’s maximum HP by 3.</p>
<p>If you change <code>Lens</code>, match the <code>Script</code> value to the part of the class name after <code>BEPAccessories_</code>. Define the class once in a DLL under the providing mod’s <code>Assemblies</code> folder and give it a public parameterless constructor.</p>
<pre><code>public sealed class BEPAccessories_Lens : BEPLibraryShop.AccessoryEffect
{
    public override int GetMaxHpBonus(UnitDataModel wearer) =&gt; 3;
}</code></pre>
<p>Each participating unit/accessory pair gets a battle script instance for the reception. <code>OnReceptionStart</code> runs at its first appearance. <code>OnWaveStart</code> and <code>OnRoundStart</code> provide the wave and Scene hooks. The page, die, hit, clash and discard hooks receive the native game model for that event.</p>
<p><code>ModifyIncomingAttack(attacker, damage)</code> returns the adjusted base attack damage before the native calculation. <code>OnTakeDamage</code> receives actual HP lost when the wearer survives, including status damage where the attacker can be null. <code>GetMaxHpBonus(wearer)</code> can run on a separate instance before a battle owner exists. Read its argument and return the bonus without changing state.</p>`
  },
  {
    id: "api-index", title: "DLL, type and member index",
    html: `<p>Expand a DLL and choose a type to see method parameters, return types and properties. For example, expand <code>BEPFTU.ExtraDice.dll</code> and select <code>BEPKeywordSet.DiceUtilities</code> to find the coin result methods.</p>
<p>Each entry lists the public members declared by the type and <code>protected</code> members available to subclasses. Accessors are grouped into properties or events. Look up inherited game and .NET members on the types that declare them.</p>
<p><code>Bootstrap</code>, <code>Entry</code> and the initializer classes run through the loader. Formation presets and <code>LibraryShopXml</code> are serialization models. <code>ReceptionListView</code> is a Unity component. Built-in accessory classes implement the shop’s effects. The <code>PackageId</code> constants on some feature entry classes identify content IDs. Use <code>BEPFTU.Base.ModPaths.PackageId</code> to identify the Util mod.</p>` +
      window.BEPApiIndex("en")
  }
];
