// Public XML authoring reference. Keep section IDs in sync across languages.
window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["xml-en"] = [
  {
    id: "xml-layout",
    title: "Configuration files",
    html: `
<p>Create each feature folder next to your mod’s <code>StageModInfo.xml</code>. For example, add <code>BEPFTU.Shop/Products.xml</code> to sell existing pages in the shop. You can leave Util’s own settings unchanged.</p>
<p>Replace <code>example.mod</code> with the <code>Workshop/ID</code> from your mod’s <code>StageModInfo.xml</code> and <code>other.mod</code> with the ID of the mod you reference. Keep <code>@origin</code> as written for base-game content. Files under <code>Examples/</code> in the distribution do not load automatically. Copy the parts you want into your mod at the paths below.</p>
<table>
<thead><tr><th scope="col">Path from the mod root</th><th scope="col">Registers</th></tr></thead>
<tbody>
<tr><td><code>BEPFTU.ExtraMenu/Buttons.xml</code></td><td>Extra Menu buttons</td></tr>
<tr><td><code>BEPFTU.ExtraManual/Manual.xml</code></td><td>F1 manual categories and pages</td></tr>
<tr><td><code>BEPFTU.ExtraHand/ExtendedHands.xml</code></td><td>Extended hand types</td></tr>
<tr><td><code>BEPFTU.ExtraKeyword/ExtraKeywords.xml</code></td><td><a href="#xml-keywords">Combat Page keyword definitions and shortcuts</a></td></tr>
<tr><td><code>BEPFTU.ExtraDice/ExtraDice.xml</code></td><td><a href="#xml-dice">Special die types, colors, animations and effects</a></td></tr>
<tr><td>Combat Page XML (e.g. <code>Data/CardInfo.xml</code>)</td><td><a href="#xml-hands">Hand assignment</a>, <a href="#xml-keywords">keywords and Group Combat</a>, <a href="#xml-dice">dice and coins</a>, <a href="#xml-animation">attack animations</a></td></tr>
<tr><td>Guest deck XML (e.g. <code>Data/Deck.xml</code>)</td><td><a href="#xml-pages">Inscribed pages</a> and <a href="#xml-accessories">accessories</a></td></tr>
<tr><td><code>BEPFTU.CustomReceptionLine/StoryLines.xml</code></td><td>Chapter switch buttons and reception maps</td></tr>
<tr><td>Stage XML (e.g. <code>Data/StageInfo.xml</code>)</td><td><a href="#xml-reception-list">Hide a reception from the Reception List</a></td></tr>
<tr><td><code>BEPFTU.PageAppend/Pages.xml</code></td><td>Inscribed guest pages</td></tr>
<tr><td><code>BEPFTU.PageAppend/EnemyAttributions.xml</code></td><td>Guest passive attributions</td></tr>
<tr><td><code>BEPFTU.PageAppend/StageRules.xml</code></td><td>Per-reception deployment restrictions</td></tr>
<tr><td><code>BEPFTU.Raid/Raids.xml</code></td><td>Raid entries and reward rules</td></tr>
<tr><td><code>BEPFTU.Shop/Products.xml</code></td><td><a href="#xml-products">Shop offers, prices, unlocks and battle symbol sales</a></td></tr>
<tr><td><code>BEPFTU.CustomBattleSymbol/Symbols.xml</code></td><td><a href="#xml-symbols">Custom battle symbol appearances, stats, effects and reception rewards</a></td></tr>
<tr><td><code>BEPFTU.Shop/Accessories.xml</code></td><td>Accessories and their effect scripts</td></tr>
</tbody>
</table>
<h3>Extend the game’s existing files</h3>
<p>Combat Page, guest deck and reception filenames vary by mod. In your mod’s <code>StageModInfo.xml</code>, look under <code>InvitationFile</code> and edit the files listed in <code>CardInfo/Path</code> for Combat Pages, <code>Deck/Path</code> for guest decks and <code>Stage/Path</code> for receptions. Move configurations from older standalone mods to the paths in the table.</p>
<p>ExtraHand, ExtraKeyword and ExtraDice read the first <code>/DiceCardXmlRoot/Card</code> with each <code>ID</code> in the file. Put all additions in the original <code>Card</code> and keep the dice in <code>BehaviourList</code> in their registered order.</p>
<h3>Load your definitions</h3>
<p>Enable Device Of Hermes, B.E.P Fairy Tech Util (<code>bep.fairytechutil</code>) and your content mod in that order. In the Library, press <kbd>N</kbd>, open Feature Settings, select the features you use and restart the game. Keep XML names and casing as shown. Replace sample IDs, images and scripts with entries that actually exist in your mod.</p>
`
  },
  {
    id: "xml-features",
    title: "Feature manifest and saves",
    html: `
<p>Ship the XML for the features your mod uses and tell players which features to enable. For example, pages with Coins require Additional dice (<code>ExtraDice</code>). Use the <code>BEPFTU.Base/Features.xml</code> bundled with Util to check feature names and dependencies.</p>
<h2>Find a guide by feature ID</h2>
<table><thead><tr><th>Feature ID</th><th>Guide</th><th>What you can do</th></tr></thead><tbody>
<tr><th scope="row"><code>Base</code></th><td><a href="#play-start">Base</a></td><td>Load features and manage settings</td></tr>
<tr><th scope="row"><code>ExtraMenu</code></th><td><a href="#play-start">Extra menu</a></td><td>Open feature screens with N</td></tr>
<tr><th scope="row"><code>ExtraManual</code></th><td><a href="#play-manual">Mod manuals</a></td><td>Read mod guides with F1</td></tr>
<tr><th scope="row"><code>ExtraHand</code></th><td><a href="#play-hands">Extra hands</a></td><td>Switch hands and play their pages</td></tr>
<tr><th scope="row"><code>BattleFormation</code></th><td><a href="#play-formations">Battle formations</a></td><td>Save and restore gear and decks</td></tr>
<tr><th scope="row"><code>UI</code></th><td><a href="#play-ui">Interface</a></td><td>Show keywords from page abilities</td></tr>
<tr><th scope="row"><code>CustomReceptionLine</code></th><td><a href="#play-receptions">Custom reception storylines</a></td><td>Unlock custom receptions in sequence</td></tr>
<tr><th scope="row"><code>ReceptionList</code></th><td><a href="#play-receptions">Reception list</a></td><td>Press Tab to search and filter by threat level</td></tr>
<tr><th scope="row"><code>ExtraDice</code></th><td><a href="#play-dice">Additional dice</a></td><td>Use special dice and coins</td></tr>
<tr><th scope="row"><code>ExtraKeyword</code></th><td><a href="#play-keywords">Additional keywords</a></td><td>Use Evolution, Reminiscence, Incineration and Group Combat</td></tr>
<tr><th scope="row"><code>FixKeywordDesc</code></th><td><a href="#play-ui">Keyword description fix</a></td><td>Combine duplicate keyword descriptions</td></tr>
<tr><th scope="row"><code>SubTargetSelect</code></th><td><a href="#play-targets">Sub-target selection</a></td><td>Use Shift to select secondary dice for Mass Attacks and Group Combat</td></tr>
<tr><th scope="row"><code>PageAppend</code></th><td><a href="#play-inscription">Page inscription and fusion</a></td><td>Inscribe pages, <a href="#play-fusion">fuse Key Pages</a> and <a href="#play-key-inspector">inspect them with P</a></td></tr>
<tr><th scope="row"><code>PageAppendReception</code></th><td><a href="#play-chain">Inscribed receptions</a></td><td>Face successive waves of guests with inscribed pages</td></tr>
<tr><th scope="row"><code>Raid</code></th><td><a href="#play-raid">Raid battles</a></td><td>Challenge raids with multiple floors</td></tr>
<tr><th scope="row"><code>Shop</code></th><td><a href="#play-shop">Library shop</a></td><td>Buy items and equip accessories</td></tr>
<tr><th scope="row"><code>SimulationBattle</code></th><td><a href="#play-sparring">Floor Sparring</a></td><td>Test floors against one another and share teams</td></tr>
<tr><th scope="row"><code>PageExplorationBattle</code></th><td><a href="#play-exploration">Page Exploration Battle</a></td><td>Collect pages and <a href="#play-loot">transfer them to the campaign</a></td></tr>
<tr><th scope="row"><code>DevAnimationEditer</code></th><td><a href="#play-animation">Dice attack animation editor</a></td><td>Create attack motions and export C#</td></tr>
<tr><th scope="row"><code>Record</code></th><td><a href="#play-record">Battle recording</a></td><td>Save battle videos and screenshots</td></tr>
<tr><th scope="row"><code>BattlePageDescSize</code></th><td><a href="#play-page-size">Combat Page description size</a></td><td>Expand the effects and dice area</td></tr>
<tr><th scope="row"><code>SwapLibrarian</code></th><td><a href="#play-swap-librarian">Swap assistant librarians</a></td><td>Hold the right button to swap assistants across floors</td></tr>
<tr><th scope="row"><code>FavoriteFolder</code></th><td><a href="#play-favorite-folder">Favorite folders</a></td><td>Press F to organize pages in named folders</td></tr>
<tr><th scope="row"><code>CustomBattleSymbol</code></th><td><a href="#play-symbols">Custom battle symbols</a></td><td>Earn and equip battle symbols added by mods</td></tr>
<tr><th scope="row"><code>RuinaDuelPatch</code></th><td><a href="#play-duel">RuinaDuel compatibility</a></td><td>Load compatibility support when RuinaDuel is enabled</td></tr>
</tbody></table>
<h3>Excerpt from the bundled manifest</h3>
<pre><code>&lt;Feature id="PageAppendReception" dll="BEPFTU.PageAppendReception.dll"
         requires="PageAppend" jp="ページ合成連戦" en="Inscribed receptions"/&gt;</code></pre>
<p>The root is <code>&lt;Features version="1"&gt;</code>. Each <code>Feature</code> has a unique <code>id</code> and <code>dll</code>. <code>jp</code> and <code>en</code> are display names. <code>required</code> defaults to <code>false</code>. <code>requires</code> accepts space- or comma-separated feature IDs. Base and ExtraMenu are mandatory. PageAppendReception requires PageAppend.</p>
<p><code>RuinaDuelPatch</code> uses two optional attributes. With <code>hidden="true"</code>, the feature has no settings entry and the game saves no user preference for it. With <code>requiresMod="RuinaDuel"</code>, the feature loads only when an active mod’s Workshop unique ID matches <code>RuinaDuel</code> exactly, including case.</p>
<p><code>ExtraManual</code>, <code>SimulationBattle</code>, <code>DevAnimationEditer</code>, <code>Record</code> and <code>BattlePageDescSize</code> require <code>ExtraMenu</code>. <a href="#play-exploration">Page Exploration Battle</a> (<code>PageExplorationBattle</code>) requires <code>ExtraMenu</code>, <code>ExtraDice</code> and <code>ExtraKeyword</code>. See <a href="#xml-exploration">Exploration page generation</a> to customize the available dice and effects.</p>
<h3>Player settings and progress</h3>
<p>Battle recording (<code>Record</code>) and Dice attack animation editor (<code>DevAnimationEditer</code>) start disabled. Enable them in Feature Settings and restart to use them. Features missing from an older settings file use the bundled <code>defaultEnabled</code> value, which defaults to true.</p>
<p>The player’s selection for the next launch is stored in <code>B.E.P Fairy Tech Util/Base/Features.xml</code> under the game’s save directory. Feature saves use <code>BattleFormation</code>, <code>CustomBattleSymbol</code>, <code>FavoriteFolder</code>, <code>PageAppend</code>, <code>PageExplorationBattle</code>, <code>Raid</code>, <code>Shop</code> and <code>Story</code>. The default Windows parent directory is <code>%USERPROFILE%/AppData/LocalLow/Project Moon/LibraryOfRuina/</code>.</p>
<p>When moving to another computer, back up <code>B.E.P Fairy Tech Util/</code> together with the main game save. This folder holds files referenced by the save as well as player preferences.</p>
<ul>
<li><a href="#play-favorite-folder">Favorite folder</a> names and assignments are separate for the main Library and Exploration. Slot 1 uses <code>FavoriteFolder/Slot1.xml</code> and <code>FavoriteFolder/Slot1.Exploration.xml</code> respectively.</li>
<li>Each main Library save records <a href="#xml-symbols">custom battle symbol</a> ownership, equipment, visibility and Library-wide shop unlocks in <code>CustomBattleSymbol/&lt;hash&gt;.xml</code>.</li>
<li><code>BattlePageDescSize/Scale.txt</code> stores the <a href="#play-page-size">description scale</a> in tenths. For example, <code>15</code> means 1.5×.</li>
<li>The <a href="#xml-animation">attack animation editor</a> starts in <code>DevAnimationEditer/</code> when you first choose a C# output file.</li>
</ul>
`
  },
  {
    id: "xml-exploration",
    title: "Exploration page generation",
    html: `
<p>Page Exploration Battle reads its generation settings from <code>BEPFTU.PageExplorationBattle/</code> in the Util installation. Adding a folder of the same name to your own mod has no effect. To customize your local game, keep a copy of the original files, edit the tables and restart. Changes apply to newly generated pages.</p>
<p><code>Dice.xml</code>, <code>PageEffects.xml</code> and <code>DiceEffects.xml</code> list dice, page effects and die effects respectively. Set <code>MinRarity="Rare"</code> for Limited and above, or <code>MinRarity="Unique"</code> for Objet d’art only. The bundled <code>README.ja.md</code> in the same folder lists costs and effects in Japanese.</p>
<p>Each <code>&lt;Die&gt;</code> or <code>&lt;Effect&gt;</code> in the three files accepts a <code>Weight</code> relative to other eligible entries in the same roll. The default is 1. Use <code>0.5</code> for half that weight or <code>0</code> to disable the entry.</p>
<h3>Add dice and effects</h3>
<p>Put the first line in the <code>Dice</code> element of <code>Dice.xml</code>, the second in <code>Effects</code> in <code>DiceEffects.xml</code>, and the third in <code>Effects</code> in <code>PageEffects.xml</code>. The last example draws two pages on use if the deck meets the Singleton condition.</p>
<pre><code>&lt;Die Detail="Slash" Trait="Normal" Min="8" Max="13" Points="17" MinRarity="Rare"/&gt;
&lt;Effect When="Hit" Action="Poison" Amount="1" Points="3" MinRarity="Uncommon"/&gt;
&lt;Effect When="Use" Condition="Singleton" Action="Draw" Amount="2" Points="9" MinRarity="Rare"/&gt;</code></pre>
<p>Set <code>Points</code> to a positive integer for each entry. The normal budget is 10 + 5 × Light cost + 3 × (threat level − 1) + rarity bonus. Threat levels run from 1 to 7. Rarity adds 0, 2, 4 or 6 in ascending order. Bosses multiply the budget by 1.5 and round down. A Mass Attack spends 8 points before choosing dice and effects.</p>
<ul>
<li>In <code>Dice.xml</code>, set <code>Min</code> and <code>Max</code> between 1 and 99, with <code>Min</code> at most <code>Max</code>. Keep at least one enabled <code>Common</code> attack die with <code>Trait="Normal"</code> and a cost of 10 points or less.</li>
<li>Choose one <code>Trait</code> from <code>Normal</code>, <code>Counter</code>, <code>Retained</code>, <code>Linked</code>, <code>Guaranteed</code>, <code>Subtractive</code> (attack only), <code>Coin</code> or <code>ResonanceCoin</code>. Only the two coin types take a nonzero integer <code>CoinPower</code> from −99 to 99. Only Normal and Counter dice appear before Urban Plague. Mass Attacks draw only normal attack dice.</li>
<li>Effects take an <code>Amount</code> of 1–99. Both tables accept <code>Hit</code>, <code>Win</code> and <code>Lose</code> for <code>When</code>. Page effects also accept <code>Use</code>, <code>Start</code>, <code>Clash</code>, <code>OneSide</code> and <code>Incinerate</code>. Die effects also accept <code>Draw</code> (tied clash), <code>Even</code> and <code>Odd</code> (unmodified roll).</li>
<li>Page effects can set a <code>Condition</code> and a Reminiscence delay of 1–99 Scenes, e.g. <code>Recollection="2"</code>. Special effects require <code>MinRarity="Unique"</code>. For example, <code>When="Hit" Special="Reuse" Amount="1"</code> reuses the first attack die to land a hit. Omit <code>Action</code>, <code>Then</code>, <code>Condition</code> and <code>Recollection</code> when using <code>Special</code>.</li>
</ul>
<h3>Paired effects and Incineration</h3>
<p>In <code>PageEffects.xml</code>, <code>IncinerationChance</code> sets the chance that a page effect roll includes Incineration. Use a decimal from 0 to 1. The default is <code>0.05</code> (5%). Set it to <code>0</code> to disable Incineration or <code>1</code> to include eligible Incineration effects every time. Even at 1, the roll can still pick an ordinary effect because all eligible entries compete using their individual <code>Weight</code> values.</p>
<pre><code>&lt;Effects IncinerationChance="0.05"&gt;
  &lt;Effect MinRarity="Rare" When="Use" Action="Draw" Amount="1" Then="Light" ThenAmount="1" Points="9" /&gt;
  &lt;Effect When="Incinerate" Incineration="0" Action="Draw" Amount="1" Points="2" /&gt;
  &lt;Effect MinRarity="Rare" When="Incinerate" Incineration="1" All="true" Action="Draw" Amount="1" Points="4" /&gt;
&lt;/Effects&gt;</code></pre>
<p>The first entry draws one page on use, then restores 1 Light. Give <code>Then</code> an effect different from <code>Action</code> and set its <code>ThenAmount</code> to 1–99. Use <code>When="Start"</code> for Combat Start. Device Of Hermes provides <code>Shield</code> for the current Scene only and <code>ClashPowerUp</code> for the next Scene.</p>
<p><code>When="Incinerate"</code> triggers only on Incineration. <code>Incineration</code> sets the Light cost (0–99) and <code>Points</code> sets the generation cost. In the second example the user draws one page for 0 Light. In the third, the user spends 1 Light and each ally draws one page.</p>
<p>Omit <code>All</code> for effects on the user only. With <code>All="true"</code>, beneficial effects apply to all allies and debuffs apply to all enemies. Incineration cannot be combined with <code>Then</code>, <code>Special</code>, <code>Condition</code> or <code>Recollection</code>.</p>
<p>The bundled Incineration effects generally cost fewer points than ordinary effects. All rarities share 50 effects for the user. Of the effects that target all allies or enemies, 30 are available from Limited onward and 20 are exclusive to Objet d’art.</p>
`
  },
  {
    id: "xml-menu",
    title: "Extra Menu buttons",
    html: `
<p>Register a click handler in your mod’s <code>BEPFTU.ExtraMenu/Buttons.xml</code>. This example assumes you implement a ledger screen. Replace the values in <code>Action</code> with <a href="#api-menu">the assembly, class and methods from your own DLL</a>. Omit <code>Icon</code> if you have no image for the button.</p>
<pre><code>&lt;ExMenu version="1"&gt;
  &lt;Button id="ledger"&gt;
    &lt;Label&gt;&lt;jp&gt;記録帳&lt;/jp&gt;&lt;en&gt;Ledger&lt;/en&gt;&lt;/Label&gt;
    &lt;Icon&gt;ArtWork/Ledger.png&lt;/Icon&gt;
    &lt;Action assembly="ExampleMod" type="ExampleMod.LibraryActions"
            method="OpenLedger" visibleWhen="CanOpenLedger"/&gt;
  &lt;/Button&gt;
&lt;/ExMenu&gt;</code></pre>
<p>Use a unique <code>Button id</code> in each file. Supply a <code>textId</code> or an <code>&lt;en&gt;</code> fallback on <code>Label</code>. The menu tries the translation key, the current language, then English. The optional <code>Icon</code> is an image path relative to the mod root.</p>
<p>Set <code>assembly</code> to the simple name of an assembly loaded for the declaring mod and <code>type</code> to the fully qualified public type. Declare <code>public static void OpenLedger()</code> on that type. An optional <code>visibleWhen</code> calls a <code>public static bool CanOpenLedger()</code> declared on the same type and shows the button when it returns true.</p>
<p>Press <kbd>N</kbd> in the main Library to check the button. The menu resolves <a href="#api-menu">callbacks</a> in the assembly of the mod that owns the button and checks <code>visibleWhen</code> again on click. During Exploration the menu shows only Feature Settings and Exploration actions.</p>
`
  },
  {
    id: "xml-manual",
    title: "Manual entries",
    html: `
<p>Use <code>BEPFTU.ExtraManual/Manual.xml</code> to add a category, entry and one or more pages to the F1 manual. Each category and entry requires an <code>id</code> unique among its siblings and a <code>Title</code>.</p>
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
<p>Each <code>Entry</code> needs at least one <code>Page</code>. The required <code>Text</code> and <code>Title</code> accept plain text, a <code>textId</code>, or language children with an <code>en</code> fallback. <code>Image</code> is optional. For a shared image, put its relative path directly in the element. To use the example, include both screenshots under the mod’s <code>ArtWork/</code> directory.</p>
<p>Use one manual file per content mod at the path above. It can contain multiple <code>Category</code> elements, each with at least one valid entry. Restart the game and check the category names, text and images in the <a href="#play-manual">F1 manual</a>.</p>
`
  },
  {
    id: "xml-hands",
    title: "Extended hands",
    html: `
<p>Define a hand type in <code>BEPFTU.ExtraHand/ExtendedHands.xml</code> and reference it from a combat page’s <code>Card</code> element. The page is routed to that hand when drawn.</p>
<pre><code>&lt;ExtendedHands&gt;
  &lt;Hand Id="archive" Tint="#A6CEDA" CanPlay="true" CanChoose="false"&gt;
    &lt;Name&gt;&lt;jp&gt;記録&lt;/jp&gt;&lt;en&gt;Archive&lt;/en&gt;&lt;/Name&gt;
  &lt;/Hand&gt;
&lt;/ExtendedHands&gt;</code></pre>
<h3>Child of a combat page</h3>
<pre><code>&lt;ExtendedHand Type="archive"/&gt;</code></pre>
<p>For a hand in the same mod, specify just <code>Type</code>. For a hand from a different mod, add <code>Pid="other.mod"</code> with that mod’s ID. The local <code>Id</code> cannot contain a colon. If your mod ID is <code>example.mod</code>, the <a href="#api-hands">hand ID in C#</a> is <code>example.mod:archive</code>. <code>Tint</code> accepts <code>#RRGGBB</code> or <code>#RRGGBBAA</code> and defaults to white. <code>Icon</code> is an optional relative image path. The local ID serves as the fallback name.</p>
<p><code>CanPlay</code> defaults to true. <code>CanChoose</code> (switch a Choice face) and <code>CanIncinerate</code> default to <code>CanPlay</code>. Optional <code>&lt;Script&gt;Archive&lt;/Script&gt;</code> resolves a public concrete <code>BEPExtraHand_Archive</code> subclass of <code>BEPKeywordSet.BEPExtraHand_Base</code> with a public parameterless constructor. Use the <code>Reminiscence</code> keyword for Reminiscence timers.</p>
<p>The Archive hand in this example allows play and Incineration and disables Choice. To disable burning too, add <code>CanIncinerate="false"</code> to <code>Hand</code>. These flags control which actions are available. Define the <a href="#xml-keywords">keywords on the page</a> to grant those actions. The Reminiscence waiting hand is reserved and cannot be assigned through <code>ExtendedHand</code>.</p>
`
  },
  {
    id: "xml-keywords",
    title: "Combat page keywords",
    html: `
<p>Add <code>BEPExtraKeyword</code> directly under <code>Card</code> in the Combat Page XML (e.g. <code>Data/CardInfo.xml</code>). Write one keyword ID per <code>li</code>. This Banned page returns to your hand in the next Scene after you play it.</p>
<pre><code>&lt;BEPExtraKeyword&gt;
  &lt;li&gt;Banned&lt;/li&gt;
  &lt;li&gt;Reminiscence&lt;/li&gt;
&lt;/BEPExtraKeyword&gt;</code></pre>
<p>Pass arguments as attributes, e.g. <code>&lt;li Wait="2"&gt;Reminiscence&lt;/li&gt;</code>, or as named child elements, e.g. <code>&lt;li&gt;Reminiscence&lt;Wait&gt;2&lt;/Wait&gt;&lt;/li&gt;</code>.</p>
<table>
<thead><tr><th scope="col">Example</th><th scope="col">Effect</th></tr></thead>
<tbody>
<tr><td><code>&lt;li Wait="2"&gt;Reminiscence&lt;/li&gt;</code></td><td>Returns the played copy at the start of the Scene two Scenes later. Wait must be positive and defaults to 1. Enable ExtraHand to inspect waiting copies in the Reminiscence hand.</td></tr>
<tr><td><code>&lt;li ID="102"&gt;Choice&lt;/li&gt;</code></td><td>Switches to the referenced page face. Give the other face a Choice back to the original for a two-way switch.</td></tr>
<tr><td><code>&lt;li Cost="1" Script="drawCard"&gt;Incineration&lt;/li&gt;</code></td><td>Spend 1 Light and discard the page to draw one page with a base-game self ability. <code>Cost</code> is non-negative and defaults to 0. <code>Script</code> is an optional self-ability ID.</td></tr>
<tr><td><code>&lt;li Uses="3" ID="103"&gt;Evolution&lt;/li&gt;</code></td><td>After the same copy is played Uses times, its evolved form enters the hand at the start of the next Scene. Uses must be positive.</td></tr>
<tr><td><code>&lt;li Count="1"&gt;GroupCombat&lt;/li&gt;</code></td><td>Engages the main target and up to Count additional opponents. Count must be positive.</td></tr>
<tr><td><code>&lt;li&gt;Banned&lt;/li&gt;</code></td><td>A deck can hold one Banned Combat Page in total. The native Keyword element also accepts BEPBanned.</td></tr>
</tbody>
</table>
<p>Legacy tags such as <code>&lt;Recollection Wait="2"/&gt;</code> still work. The new ID for Recollection is <code>Reminiscence</code>. For the same effect, the new entry takes precedence. Keep <a href="#xml-dice"><code>BasePower</code></a> directly under <code>Card</code> for Coins.</p>
<h3>Define a keyword and choose a hand shortcut</h3>
<p>Add definitions to <code>BEPFTU.ExtraKeyword/ExtraKeywords.xml</code> in your mod. With this definition, a Combat Page with <code>&lt;li ID="102"&gt;MyChoice&lt;/li&gt;</code> switches to page 102 when you press <kbd>A</kbd> in the battle hand.</p>
<pre><code>&lt;ExtraKeywords&gt;
  &lt;Keyword Id="MyChoice" Effect="Choice" Key="A"
           Tooltip="ChangePageChoice" TooltipA="ChangePageChoiceA"/&gt;
&lt;/ExtraKeywords&gt;</code></pre>
<p>Choose an <code>Id</code> unique across active mods. Built-in definitions take precedence. Specify at least one of <code>Tooltip</code> and <code>Effect</code>. <code>Tooltip</code> is a game keyword ID. Use <code>TooltipA</code> and <code>TooltipShift</code> for key-specific tooltip IDs. For an <a href="#api-keywords">effect class</a> named <code>BEPExtraKeyword_Name</code>, set <code>Effect="Name"</code>. Other attributes supply default arguments that <code>li</code> can override.</p>
<p>For <code>Choice</code> and <code>Incineration</code>, set <code>Key</code> to <code>Tab</code>, <code>Shift</code> or <code>A</code>. Press <kbd>Shift</kbd> on its own when assigned. To set the shortcut on one page, use <code>&lt;li ID="102" Key="A"&gt;Choice&lt;/li&gt;</code>.</p>
<p>Explicit bindings take priority over defaults. If both actions omit <code>Key</code> or both use <code>Tab</code>, <kbd>Tab</kbd> burns the page and <kbd>Shift</kbd>+<kbd>Tab</kbd> switches its face. Deck previews always keep their original controls.</p>
<h3>Combine keywords on a page</h3>
<p>List each keyword ID and each built-in effect only once per page. For <code>Choice</code> and <code>Evolution</code>, use a non-negative <code>ID</code> that resolves to a different registered page. Optional <code>Pid</code> defaults to your mod. Use <code>@origin</code> for the base game.</p>
<p>Add the following to the original page. Here 101, 102 and 103 stand for your original page, alternate Choice face and Evolution target respectively. Use the IDs of three pages you have registered.</p>
<pre><code>&lt;BEPExtraKeyword&gt;
  &lt;li ID="102"&gt;Choice&lt;/li&gt;
  &lt;li Uses="3" ID="103"&gt;Evolution&lt;/li&gt;
  &lt;li Cost="1" Script="drawCard"&gt;Incineration&lt;/li&gt;
&lt;/BEPExtraKeyword&gt;</code></pre>
<p>In deck building, hold <kbd>Tab</kbd> to preview evolution 103 or <kbd>Shift</kbd>+<kbd>Tab</kbd> to preview face 102. In battle, hover over page 101 in hand and press <kbd>Tab</kbd> to burn it or <kbd>Shift</kbd>+<kbd>Tab</kbd> to switch to 102. Burning spends 1 Light and discards page 101, then draws one page without advancing its use count for Evolution.</p>
<p><code>Script="drawCard"</code> invokes <code>OnUseCard()</code> on the base game’s <code>DiceCardSelfAbility_drawCard</code>. To give a page a custom burn effect, implement <code>OnIncinerate(owner, page)</code> in a subclass of <a href="#api-keywords"><code>Incineration_Ability</code></a>. Set <code>Script</code> to the part of the class name after <code>DiceCardSelfAbility_</code>. No attack target or active die exists during a burn. Playing the page normally or discarding it through another effect skips this burn script.</p>
<h3>Choose secondary targets for Group Combat and Mass Attacks</h3>
<p><code>ExtraKeyword</code> provides Group Combat on pages with <code>Range="Near"</code> or <code>Range="Far"</code>. It excludes <code>TeamNear</code> and Mass Attacks. In this example, each die rolls once and the result applies to the main opponent and then up to two more opponents.</p>
<pre><code>&lt;Spec Range="Near" Cost="2"/&gt;
&lt;BEPExtraKeyword&gt;&lt;li Count="2"&gt;GroupCombat&lt;/li&gt;&lt;/BEPExtraKeyword&gt;</code></pre>
<p>Enable <a href="#play-targets"><code>SubTargetSelect</code></a> to let players <kbd>Shift</kbd>+click one Speed die per opponent before assigning the main target. For Group Combat, picking beyond <code>Count</code> replaces the oldest choice. Available opponents fill any unused places automatically. After assignment, players can hover over the user’s Speed die and press <kbd>Tab</kbd> to cycle through combinations.</p>
<p>Mass Attacks with <code>FarArea</code> (Summation) or <code>FarAreaEach</code> (Individual) support this shortcut with <code>SubTargetSelect</code> alone. No additional XML is required. The game determines which units are affected. The shortcut changes only the Speed dice chosen for those units.</p>
<h3>Show Instant and Poison descriptions</h3>
<p>Add <code>&lt;li&gt;Instant&lt;/li&gt;</code> or <code>&lt;li&gt;Poison&lt;/li&gt;</code> inside <code>BEPExtraKeyword</code> to display the corresponding tooltip. Apply stacks through the <a href="#api-keywords">keyword API</a>. For example, <code>Keyword_Utilities.AddInstantNextScene(owner, 2)</code> grants 2 Instant next Scene and <code>Keyword_Utilities.AddPoison(target, 5)</code> immediately adds 5 Poison to the target.</p>
<h3>Add a tooltip to a custom page ability</h3>
<p><code>UI</code> reads <code>Keywords</code> from a mod’s self ability. Put <code>&lt;Script&gt;ArchiveInstant&lt;/Script&gt;</code> directly under <code>Card</code> and add this class to your mod’s DLL. The call that grants Instant requires a <a href="#api-integration">reference to <code>BEPFTU.ExtraKeyword.dll</code></a>.</p>
<pre><code>public sealed class DiceCardSelfAbility_ArchiveInstant : DiceCardSelfAbilityBase
{
    public override string[] Keywords =&gt; new[] { "BEPInstant" };
    public override void OnUseCard() =&gt;
        BEPKeywordSet.Keyword_Utilities.AddInstantNextScene(owner, 2);
}</code></pre>
<p>Use a script name distinct from built-in page abilities and die abilities. <code>FixKeywordDesc</code> shows each keyword ID once, even if it occurs on the page and several dice. Register a name and description in the game’s effect texts for any custom ID.</p>
<h3>Pages with five or more keyword descriptions</h3>
<p>In Feature settings, enable “Keyword description fix” (<code>FixKeywordDesc</code>) to display up to four descriptions per column on Combat Pages. The fifth starts a second column and the ninth starts a third. This feature works independently of Additional keywords and requires no extra XML.</p>
`
  },
  {
    id: "xml-dice",
    title: "Dice and coins",
    html: `
<p>Set <code>BEPExtraDice</code> to one special die ID per <code>BehaviourList/Behaviour</code> on a Combat Page. The following fragment belongs inside <code>Card</code>. Its first Coin starts at Base Power 5, giving 8 on heads or 5 on tails before Power modifiers.</p>
<pre><code>&lt;BasePower Value="5"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="1" Dice="6" Type="Atk" Detail="Slash" Motion="J" BEPExtraDice="BEPCoin" BEPExtraDicePower="+3"/&gt;
  &lt;Behaviour Min="2" Dice="5" Type="Def" Detail="Guard" Motion="G" BEPExtraDice="BEPRetained"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<p><code>BEPExtraDicePower</code> passes a signed integer to the effect. It defaults to the die definition’s <code>Power</code>, or 0 if both are omitted. Use <code>Script</code> for ordinary die abilities as usual.</p>
<table>
<thead><tr><th scope="col">BEPExtraDice</th><th scope="col">Effect</th><th scope="col">Legacy example</th></tr></thead>
<tbody>
<tr><td><code>BEPRetained</code></td><td>Attack or defense. A clash win or a hit retains the die for a later clash or incoming one-sided attack that Scene.</td><td><code>Retain="true"</code></td></tr>
<tr><td><code>BEPLinked</code></td><td>Later allied Linked dice inherit abilities from previously rolled allied Linked dice that Scene.</td><td><code>Linked="true"</code></td></tr>
<tr><td><code>BEPGuaranteed</code></td><td>Wins a clash against an ordinary die regardless of roll. Two Guaranteed dice and Mass Attacks use the usual checks.</td><td><code>Guaranteed="true"</code></td></tr>
<tr><td><code>BEPSubtractive</code></td><td>Attack dice. On a clash win, subtract the opposing roll for the hit, with a minimum of 1.</td><td><code>Subtract="true"</code></td></tr>
<tr><td><code>BEPVoid</code></td><td>A Void die always rolls 1 after modifiers and cannot carry die abilities. Page and unit effects still apply.</td><td><code>Void="true"</code></td></tr>
<tr><td><code>BEPCoin</code></td><td>Heads adds the specified Power. Tails adds 0.</td><td><code>Coin="+3"</code></td></tr>
<tr><td><code>BEPResonanceCoin</code></td><td>A Resonance Coin uses the Power accumulated by your side’s normal Coin heads that Scene.</td><td><code>Coin="+2" Resonance="true"</code></td></tr>
</tbody>
</table>
<p>Legacy attributes still work for one special type per die. Together, <code>Coin</code> and <code>Resonance="true"</code> count as one Resonance Coin. <code>BEPExtraDice</code> takes precedence when both formats are present.</p>
<h3>Define a special die</h3>
<p>Add one <code>Die</code> per type to <code>BEPFTU.ExtraDice/ExtraDice.xml</code> in your mod. This example creates a blue Linked die with sparkles. Use <code>BEPExtraDice="MyBlue"</code> on the Combat Page.</p>
<pre><code>&lt;ExtraDice&gt;
  &lt;Die Id="MyBlue" Type="Atk,Def" Color="#3388FF" Glow="#88CCFF"
       Animation="Sparkles" Effect="Linked" Keywords="BEPLinkedDie"/&gt;
&lt;/ExtraDice&gt;</code></pre>
<ul>
<li>Choose a case-sensitive <code>Id</code> unique across all active mods. Built-in definitions take precedence.</li>
<li><code>Type</code> specifies which dice can use this definition. It defaults to <code>Any</code>. To restrict it, list one or more of <code>Atk</code>, <code>Def</code> and <code>Standby</code>, separated by commas.</li>
<li>Use <code>#RRGGBB</code> for colors. <code>Color</code> defaults to white. <code>Glow</code> and <code>IconColor</code> default to <code>Color</code>, except that the glyph on a coin defaults to white.</li>
<li>Choose <code>None</code> (default), <code>Retained</code> (counter icon), <code>Subtractive</code> (subtractive icon), <code>Sparkles</code>, <code>Fade</code> or <code>Coin</code> for <code>Animation</code>. Use <code>Color</code> for heads, <code>CoinTails</code> for tails, <code>Glow</code> for the rim and <code>CoinDark</code> for the rim shadow. <code>Animation="Coin"</code> alone keeps the numeric roll. Use <code>Effect="Coin"</code> or <code>Effect="ResonanceCoin"</code> to determine the result with a coin toss.</li>
<li>For a class named <code>BEPExtraDice_Name</code>, set <code>Effect="Name"</code>. For built-in effects, drop the initial <code>BEP</code> from the IDs above. Omit <code>Effect</code> to change only the appearance. See <a href="#api-dice">how to add a custom effect in C#</a>.</li>
<li>Optionally list the keyword IDs to show on the page in <code>Keywords</code>, separated by commas.</li>
</ul>
<h3>Chain two coin flips</h3>
<p>Put <code>BasePower</code> directly under <code>Card</code>. Its integer <code>Value</code> sets the base of the first Coin flipped on that page, even if a normal die rolled first. Later Coins carry over the previous die’s unmodified roll, floored at 0. A destroyed or skipped previous die contributes 0.</p>
<pre><code>&lt;BasePower Value="5"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="1" Dice="6" Type="Atk" Detail="Slash" Motion="J" BEPExtraDice="BEPCoin" BEPExtraDicePower="+3"/&gt;
  &lt;Behaviour Min="1" Dice="6" Type="Atk" Detail="Slash" Motion="J" BEPExtraDice="BEPResonanceCoin" BEPExtraDicePower="+2"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<p>Suppose your side has flipped no other Coins this Scene. Heads on the first die rolls 8 and stores 3 Power for your side. Heads on the second adds its printed 2 and the stored 3 to 8, giving 13 before modifiers and spending all stored Power. Tails on the second leaves the roll at 8 and keeps the 3 stored Power.</p>
<p>Only positive values on ordinary Coin heads build stored Power. The heads count exposed by the <a href="#api-dice">Resonance API</a> includes Resonance Coin heads and stays intact when Power is spent. Both totals reset per side each Scene. See <a href="#play-dice">Additional Dice</a> for the odds of heads and Emotion Coin rules.</p>
<h3>Turn an opposing page’s dice into Void dice on hit</h3>
<p>Set <code>Script="BEPVoidClaw"</code> on an attack die of your own Combat Page. This die ability comes with <code>ExtraDice</code>. The example sets up one Slash die on a 0-cost melee page. On an existing page, you can change just the <code>Script</code> attribute of the chosen <code>Behaviour</code>.</p>
<pre><code>&lt;Spec Range="Near" Cost="0"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="3" Dice="5" Type="Atk" Detail="Slash" Motion="J" Script="BEPVoidClaw"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<p>On hit, all dice on that copy of the opposing page become Void dice for the rest of the reception. Subsequent rolls are fixed at 1. On a one-sided hit, the effect targets the page assigned to the chosen Speed die. An empty slot has no effect. Leave <code>BEPExtraDice="BEPVoid"</code> off the attacking die itself so it keeps its on-hit ability.</p>
<p>Use the <a href="#api-dice">C# dice API</a> to change just one die or choose a different type.</p>
`
  },
  {
    id: "xml-animation",
    title: "Assign an animation to an attack die",
    html: `
<h2>Build the generated C# into your mod</h2>
<ol>
<li>Choose <strong>Export C#</strong> in the <a href="#play-animation">Dice attack animation editor</a>. For example, saving a Mass Attack (Summation) as <code>MyMod_Wave.cs</code> generates the class <code>BehaviourAction_MyMod_Wave</code> and copies <code>ActionScript="MyMod_Wave"</code> to the clipboard. Use 1–96 ASCII letters, digits or underscores before the extension. Include your mod’s name to avoid conflicts.</li>
<li>Add the <code>.cs</code> file to your mod’s C# project. The editor embeds up to 1 MiB of images as Base64 in the source. If it also writes <code>Anim_*.png</code> or <code>Anim_*.jpg</code> files beside the source, add those files to the project with their generated names and set their build action to <strong>Embedded Resource</strong> (<code>EmbeddedResource</code>).</li>
<li>Reference <code>Assembly-CSharp.dll</code>, <code>UnityEngine.CoreModule.dll</code>, <code>UnityEngine.ImageConversionModule.dll</code> and <code>UnityEngine.AudioModule.dll</code> from the game’s <code>LibraryOfRuina_Data/Managed</code> folder. Build the project and place the DLL in your mod’s <code>Assemblies</code> folder. The generated animation runs independently of Util and Device Of Hermes.</li>
</ol>
<p>The C# includes image anchoring, tint, rotation, hold and fade times, sound references and pitch settings. It also stores the fade mode, direction, edge color, particle size and particle speed. Vanilla sounds load from the game, so you can distribute your mod without audio files. Include the <code>UnityEngine.AudioModule.dll</code> reference when rebuilding a file you opened and saved from the previous editor version, too.</p>
<h2>Set the combat page range and assign the die</h2>
<p>In your combat page XML, match the <code>Range</code> attribute of the existing <code>Spec</code> element to the attack type. Paste the copied <code>ActionScript</code> attribute into the attack die under <code>BehaviourList</code>, matching the filename’s case. This excerpt shows a Mass Attack (Summation).</p>
<pre><code>&lt;Spec Range="FarArea" Cost="3"/&gt;
&lt;BehaviourList&gt;
  &lt;Behaviour Min="8" Dice="14" Type="Atk" Detail="Slash" Motion="J"
             ActionScript="MyMod_Wave"/&gt;
&lt;/BehaviourList&gt;</code></pre>
<table>
<thead><tr><th scope="col">Attack type</th><th scope="col">Attribute on Spec</th><th scope="col">Where to assign the animation</th></tr></thead>
<tbody>
<tr><td>Single target</td><td><code>Range="Near"</code></td><td>Assign it to a melee attack die. It plays on a win.</td></tr>
<tr><td>Ranged</td><td><code>Range="Far"</code></td><td>Assign it to a ranged attack die. Use <code>Motion="F"</code> for the firing pose. It plays on a win.</td></tr>
<tr><td>Mass Attack (Summation)</td><td><code>Range="FarArea"</code></td><td>Assign it to the attack die used for summation.</td></tr>
<tr><td>Mass Attack (Individual)</td><td><code>Range="FarAreaEach"</code></td><td>Assign an animation to each attack die individually.</td></tr>
</tbody>
</table>
<p>For a melee example, choose <strong>Examples → Single target　Azure Flurry</strong> in the editor. Export it as <code>AzureFlurry.cs</code>, build it into your DLL and set <code>ActionScript="AzureFlurry"</code> on one attack die of a melee page. That die plays all five slashes.</p>
<h2>Create a new ranged page in C#</h2>
<p>Classes exported as <strong>Ranged</strong> also include <code>CreatePage</code>. For this example choose <strong>Examples → Ranged　Azure Ray</strong> and export it as <code>AzureRay.cs</code>. Replace <code>my.mod</code> with your mod ID, <code>101</code> with an unused page number and <code>AzureRayArt</code> with your artwork key. You can change the page name too.</p>
<pre><code>var page = BehaviourAction_AzureRay.CreatePage(
    new LorId("my.mod", 101), "Azure Ray", "AzureRayArt");
ItemXmlDataList.instance.AddCardInfoByMod(page.workshopID,
    new System.Collections.Generic.List&lt;LOR_DiceSystem.DiceCardXmlInfo&gt; { page });</code></pre>
<p>The default page costs 1 and has one Pierce die rolling 4–7. Override these with <code>cost</code>, <code>min</code>, <code>max</code> and <code>detail</code>. Register the page once after the game initializes its page list. If your mod registers pages together, include <code>page</code> in that list. Set up how players obtain the page separately.</p>
<p>Restart the game and test the page in a reception. After further edits, update the source and images and rebuild your mod.</p>
`
  },
  {
    id: "xml-story",
    title: "Reception storylines",
    html: `
<p>Use <code>BEPFTU.CustomReceptionLine/StoryLines.xml</code> to arrange receptions already registered by your mod. This example places an entrance left of the Chapter 2 title. Obtaining book 1 opens the route. Clearing reception 101 on this route unlocks 102.</p>
<p>Replace <code>1</code> in <code>UnlockBook</code> and <code>101</code> and <code>102</code> in the <code>Stage</code> entries with the book and reception IDs from your mod. Omit <code>UnlockBook</code> if you want to open the route without a book.</p>
<pre><code>&lt;StoryLines version="1"&gt;
  &lt;Line id="archive" title="Workshop" description="Select a reception."&gt;
    &lt;Button chapter="2" x="-277" y="0" size="73.33"/&gt;
    &lt;UnlockBook id="1"/&gt;
    &lt;Node x="0" y="325"&gt;&lt;Stage id="101"/&gt;&lt;/Node&gt;
    &lt;Node x="0" y="650"&gt;&lt;Stage id="102"/&gt;&lt;/Node&gt;
  &lt;/Line&gt;
&lt;/StoryLines&gt;</code></pre>
<table>
<thead><tr><th scope="col">Element</th><th scope="col">Configuration</th></tr></thead>
<tbody>
<tr><td><code>Line</code></td><td>One file can contain multiple lines. Set a unique local id, title, description, start-button caption (start) and chapter image (emblem). Text beginning with @ references a localization key.</td></tr>
<tr><td><code>Button</code></td><td>Required. chapter is 1–7 (default 2). x and y are right/up from the chapter title centre (defaults −277, 0). size must be positive (default 73.33). icon and the Line emblem are mod-relative image paths.</td></tr>
<tr><td><code>Node / Stage</code></td><td>Each Node holds one or more Stage entries, played in order. Clearing the last stage of a node reveals the next node. Default coordinates are x=0 and y=325 times the one-based node number. Each stage must be unique within its line and the native stage-slot limit applies per node.</td></tr>
<tr><td><code>RequireClear</code></td><td>Add &lt;RequireClear id="3"/&gt; directly under a Line or Node. All listed prerequisites must be cleared. Stages on this line use their route victories. Other stages use ordinary reception history. A Node can supply a hint.</td></tr>
<tr><td><code>UnlockBook</code></td><td>Optional entrance book gate. Unlocking persists after burning the book. The restoreAfterClear attribute supplies an alternative stage-clear condition for this book gate.</td></tr>
</tbody>
</table>
<p>On <code>Stage</code>, <code>RequireClear</code> and <code>UnlockBook</code>, <code>Pid</code> defaults to the provider. Supply another mod’s ID or <code>@origin</code> for base-game content. <code>restoreAfterClear</code> uses the <code>Pid</code> on the same <code>UnlockBook</code>.</p>
<h3>Adapt the bundled example</h3>
<p>The distribution’s <code>Examples/CustomReceptionLine/StoryLines.xml</code> illustrates a route through seven receptions from a separate mod, B.E.P Fairy Tech. Installing Util alone does not add these receptions. Copy the file to your mod’s <code>BEPFTU.CustomReceptionLine/</code> and change the reception, book and prerequisite IDs. Replace text beginning with <code>@</code> with your localization keys or literal text. Supply your own paths for <code>icon</code> and <code>emblem</code> or omit those attributes.</p>
<h3>Keep route progress across updates</h3>
<p>When the game saves, it writes route clears and book unlocks to <code>B.E.P Fairy Tech Util/Story/slot-&lt;number&gt;/&lt;revision&gt;.xml</code>. Keep your mod ID and <code>Line id</code> stable after release. Copy the game save and the <code>Story</code> folder together when moving to another computer.</p>
`
  },
  {
    id: "xml-pages",
    title: "Inscribed guest pages",
    html: `
<p>Recipes in <code>BEPFTU.PageAppend/Pages.xml</code> generate pages that guest decks can reference by a stable ID. This example uses the base-game pages Draw of the Sword (512001) and Switcheroo (614001). The first die on Draw of the Sword gains the first die’s on-hit Paralysis effect from Switcheroo.</p>
<pre><code>&lt;PageAppend version="1"&gt;
  &lt;Page id="1" mode="append" baseDie="1" materialDie="1"&gt;
    &lt;Name&gt;Inscribed Slash&lt;/Name&gt;
    &lt;Base Pid="@origin"&gt;512001&lt;/Base&gt;
    &lt;Material Pid="@origin"&gt;614001&lt;/Material&gt;
  &lt;/Page&gt;
&lt;/PageAppend&gt;</code></pre>
<table>
<thead><tr><th scope="col">mode</th><th scope="col">What happens to the dice</th></tr></thead>
<tbody>
<tr><td><code>keep</code></td><td>Default. Keeps the base dice. Omit baseDie and materialDie.</td></tr>
<tr><td><code>append</code></td><td>Adds the selected material die’s ability to the selected base die. The material die must have an ability.</td></tr>
<tr><td><code>replace</code></td><td>Replaces the selected base die with the selected material die.</td></tr>
</tbody>
</table>
<p>Use a positive <code>Page id</code> unique to the provider. Dice indices in <code>append</code> and <code>replace</code> are one-based. Both inputs must be existing, uninscribed pages, and the material’s cost must be at most the base’s cost. For a localized name, set <code>textId</code> on <code>Name</code> to your translation key. Omit <code>Name</code> to use the names of the source pages. <code>Pid</code> defaults to the provider.</p>
<h3>Reference the result in a guest deck</h3>
<pre><code>&lt;Card Pid="@example.mod.pageappend"&gt;1&lt;/Card&gt;</code></pre>
<p>Add this element to your guest <code>Deck</code>. Replace <code>example.mod</code> with the ID of the mod defining the recipe, keeping the leading <code>@</code> and trailing <code>.pageappend</code>. The value <code>1</code> is the recipe’s <code>Page id</code>. For optional integrations, add <code>&lt;Requires&gt;&lt;Mod&gt;other.mod&lt;/Mod&gt;&lt;/Requires&gt;</code> inside <code>Page</code>. The recipe registers when all listed mods are active.</p>
`
  },
  {
    id: "xml-attributions",
    title: "Guest passive attributions",
    html: `
<p>Use <code>BEPFTU.PageAppend/EnemyAttributions.xml</code> to assign passives to a guest. This example grants Dark Cloud Blade (230118) from Sayo’s base-game Key Page (230018). Replace the number in <code>Enemy id="1"</code> with the guest’s unit ID in your mod.</p>
<pre><code>&lt;EnemyAttributions version="1"&gt;
  &lt;Enemy id="1"&gt;
    &lt;Donor Pid="@origin" id="230018"&gt;
      &lt;Passive&gt;230118&lt;/Passive&gt;
    &lt;/Donor&gt;
  &lt;/Enemy&gt;
&lt;/EnemyAttributions&gt;</code></pre>
<p>For <code>Enemy</code> and <code>Donor</code>, an omitted <code>Pid</code> means the provider. On <code>Passive</code>, it inherits the donor’s package. Select one or more transferable passives present on each donor Key Page. A guest can use at most four distinct donors and 12 total passive cost. Duplicate or conflicting selections invalidate the entry. A passive already present on the guest’s equipped Key Page is skipped.</p>
<p>An <code>Enemy</code> may also contain <code>&lt;Requires&gt;&lt;Mod&gt;other.mod&lt;/Mod&gt;&lt;/Requires&gt;</code>. To target another mod’s guest, qualify the enemy itself, for example <code>&lt;Enemy Pid="other.mod" id="1"&gt;</code>.</p>
`
  },
  {
    id: "xml-reception-list",
    title: "Hide a reception from the Reception List",
    html: `
<p>Open the stage XML specified by <code>InvitationFile/Stage/Path</code> in your mod’s <code>StageModInfo.xml</code>. Add <code>HideFromReceptionList</code> directly inside the chosen <code>Stage</code> and restart the game.</p>
<pre><code>&lt;StageXmlRoot&gt;
  &lt;Stage id="12"&gt;
    &lt;HideFromReceptionList&gt;true&lt;/HideFromReceptionList&gt;
    &lt;!-- Keep the existing stage definition here --&gt;
  &lt;/Stage&gt;
&lt;/StageXmlRoot&gt;</code></pre>
<p>Set the flag to <code>true</code> or <code>1</code> to exclude this reception from the list, search results, counts and numbering of duplicate names. Omit it or use <code>false</code> or <code>0</code> for normal visibility. Other mods can still use the same stage ID.</p>
<p>This setting applies only to <code>ReceptionList</code>. Book recipes, regular and custom story maps and unlock conditions remain unchanged.</p>
<p>Add the element once as a child of the stage definition. The loader ignores attributes on <code>Stage</code> and settings placed on references in <code>StoryLines.xml</code>. It trims surrounding whitespace and accepts either case for true and false. Empty or invalid values produce a warning and leave the normal listing rules in effect.</p>
<h3>Direct players to your custom map</h3>
<p>For example, put reception 12 after another reception on a <a href="#xml-story">custom storyline</a>. Hiding it keeps it out of name searches and threat filters in the <a href="#play-receptions">Reception List</a>. Players can still select it on the map once they clear its predecessor. Replace <code>12</code> with your reception ID.</p>
`
  },
  {
    id: "xml-stage-rules",
    title: "Deployment restrictions",
    html: `
<p>Use <code>BEPFTU.PageAppend/StageRules.xml</code> to restrict what librarians can equip for a reception. This example blocks both ordinary and Forbidden fused Key Pages while allowing inscribed Combat Pages. Replace the number in <code>id="1"</code> with the reception ID from your mod.</p>
<pre><code>&lt;StageRules version="1"&gt;
  &lt;Stage id="1" allowFusedKey="false" allowForbiddenKey="false"/&gt;
&lt;/StageRules&gt;</code></pre>
<p>The <code>id</code> is a reception in the provider mod. Each of four independent attributes defaults to allowed. Set <code>allowInscribedCombat</code> for ordinary inscribed combat pages, <code>allowFusedKey</code> for ordinary fused Key Pages, <code>allowForbiddenCombat</code> for Forbidden inscribed combat pages, or <code>allowForbiddenKey</code> for Forbidden fused Key Pages. Values accept <code>true</code> / <code>false</code> or <code>1</code> / <code>0</code>.</p>
`
  },
  {
    id: "xml-raids",
    title: "Raid receptions",
    html: `
<p>Register a reception in <code>BEPFTU.Raid/Raids.xml</code> to add it to the Extra Menu’s raid list. <code>stageId</code> identifies a reception owned by the provider. Define it in the game’s ordinary stage XML as an <code>Invitation</code> stage with at least one wave.</p>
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
<thead><tr><th scope="col">Field</th><th scope="col">Behavior and defaults</th></tr></thead>
<tbody>
<tr><td><code>requireStageOpen</code></td><td>If true, hides the entry while its ordinary stage is closed. Defaults to false.</td></tr>
<tr><td><code>Label / Tag / Icon</code></td><td>Label names the entry (default: stage name). asStageName="true" also uses it as the stage name. Tag groups entries (default: uncategorized). Text supports textId, language children or literal text. Icon takes a native story key in its story attribute or a mod-relative PNG path as text. Its default is the stage’s story icon.</td></tr>
<tr><td><code>Rewards</code></td><td>Set abnormality and ego independently to Shared (the default) or PerFloor for Abnormality and E.G.O page rewards.</td></tr>
<tr><td><code>EmotionCoinsPerScene</code></td><td>Additional Emotion Coins awarded to each living librarian at Scene start. Range 0–255, default 0.</td></tr>
</tbody>
</table>
<h3>Require prior raid victories</h3>
<pre><code>&lt;Unlock&gt;
  &lt;Clear stageId="1"/&gt;
  &lt;Clear packageId="other.mod" stageId="8"/&gt;
&lt;/Unlock&gt;</code></pre>
<p>Add this inside a later <code>Raid</code>, for example <code>stageId="2"</code>. All listed raids must be cleared. Omitting <code>packageId</code> selects your mod. Keep the second <code>Clear</code> only if your raid depends on another mod, and replace its mod ID and raid stage number. A raid cannot require itself. Use <code>requireStageOpen</code> for ordinary invitation availability.</p>
`
  },
  {
    id: "xml-products",
    title: "Shop offers and unlocks",
    html: `
<p>Use <code>BEPFTU.Shop/Products.xml</code> to set the item, price and purchase limit. From Chapter 3 onward, players who have sold the base-game page Bite Off (101004) can buy your Combat Page up to twice for 500 PP each. Replace the number in <code>itemId="101"</code> with your page ID.</p>
<pre><code>&lt;LibraryShop version="1"&gt;
  &lt;Product id="9001" kind="BattlePage" itemId="101" price="500" purchaseLimit="2"&gt;
    &lt;Unlock chapter="3"&gt;
      &lt;SoldBattlePage packageId="@origin" id="101004"/&gt;
    &lt;/Unlock&gt;
  &lt;/Product&gt;
&lt;/LibraryShop&gt;</code></pre>
<table>
<thead><tr><th scope="col">Field</th><th scope="col">Meaning</th></tr></thead>
<tbody>
<tr><td><code>id / itemId / packageId</code></td><td>id identifies the offer within the provider. Keep it stable so purchase counts survive updates. itemId identifies the item for sale, and packageId its owner. The owner defaults to the provider. Use @origin for a base-game item.</td></tr>
<tr><td><code>kind</code></td><td>Use BattlePage, KeyPage, Accessory or BattleSymbol. The item must exist in the corresponding catalog.</td></tr>
<tr><td><code>price / purchaseLimit</code></td><td>Set the price in whole PP, at least 1. The optional purchase limit is a positive integer. Omit it to leave the offer uncapped. Each battle symbol can be purchased only once regardless of this setting.</td></tr>
<tr><td><code>Unlock</code></td><td>One optional Unlock can set the minimum chapter (1–7) and gameClear="true" for story completion. If it contains several SoldBattlePage entries, each page must have been sold to unlock purchasing.</td></tr>
</tbody>
</table>
<p>If an offer or its item definition is missing when the shop data loads, its purchase count resets on the next save. Sold-out and locked offers retain their counts. Tell players which mods and features they need for items supplied by another mod.</p>
<h3>Sell a battle symbol in the shop</h3>
<p>Define the symbol in <a href="#xml-symbols"><code>Symbols.xml</code></a> first, then add an offer to your mod’s <code>BEPFTU.Shop/Products.xml</code>. This example uses offer ID 1 to sell symbol 3, Star Mark, for 120 PP.</p>
<pre><code>&lt;LibraryShop version="1"&gt;
  &lt;Product id="1" kind="BattleSymbol" itemId="3" price="120"/&gt;
&lt;/LibraryShop&gt;</code></pre>
<p>Use the <code>Symbol</code> entry’s <code>id</code> as <code>itemId</code>. To sell another mod’s symbol, set <code>packageId</code> on the <code>Product</code> to that mod’s Workshop unique ID. Standard <code>Unlock</code> conditions also apply.</p>
<p>With Shop and Custom battle symbols enabled, the <a href="#play-shop">shop</a> shows a Battle Symbols tab when it has offers to list. Players can search names and effects and filter by mod. Closing the shop confirms a purchase and permanently unlocks that symbol for every current and future librarian on that save. Players cannot sell it. The unlock persists if Shop is later disabled.</p>
`
  },
  {
    id: "xml-symbols",
    title: "Custom battle symbols",
    html: `
<p>Define the <a href="#play-symbols">battle symbols librarians can equip</a> in <code>BEPFTU.CustomBattleSymbol/Symbols.xml</code> in your own mod. These three examples are adapted from <code>Examples/CustomBattleSymbol/</code> in the distribution. They become available when you add them to your mod.</p>
<p>To start with XML alone, put only symbol 2, Dawn Earring, inside <code>BattleSymbols</code>. Symbol 1, Stargazer’s Eye, uses the bundled C# code. To sell symbol 3, Star Mark, add a <a href="#xml-products">shop offer</a> too.</p>
<pre><code>&lt;BattleSymbols version="1"&gt;
  &lt;Symbol id="1" position="Eye"&gt;
    &lt;Name&gt;&lt;jp&gt;星読みの瞳&lt;/jp&gt;&lt;en&gt;Stargazer's Eye&lt;/en&gt;&lt;/Name&gt;
    &lt;Description&gt;+8 HP, +5 Stagger Resist, +2 Speed, +1 Slash resistance, -1 Pierce Stagger resistance. Gain 1 Haste at the start of each Scene.&lt;/Description&gt;
    &lt;Condition&gt;Land 3 hits in one reception.&lt;/Condition&gt;
    &lt;Image path="Images/Stargazer.png" side="Images/StargazerSide.png"/&gt;
    &lt;Stats HP="8" Break="5" Speed="2" SResist="1" PBResist="-1"/&gt;
    &lt;script&gt;Stargazer&lt;/script&gt;
    &lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;
  &lt;/Symbol&gt;
  &lt;Symbol id="2" position="Ear"&gt;
    &lt;Name&gt;Dawn Earring&lt;/Name&gt;
    &lt;Description&gt;+2 attribution points, +1 Speed die, +1 starting page, +1 starting Light, +2 initial maximum Light.&lt;/Description&gt;
    &lt;Condition&gt;Participate in base game reception 1 or win reception 2 as a participant.&lt;/Condition&gt;
    &lt;Reward stageId="1" packageId="@origin"/&gt;
    &lt;Reward stageId="2" packageId="@origin" requireVictory="true"/&gt;
    &lt;Stats PassiveCost="2" SpeedDice="1" StartHand="1" StartLight="1" MaxLight="2"/&gt;
  &lt;/Symbol&gt;
  &lt;Symbol id="3" position="Cheek"&gt;
    &lt;Name&gt;Star Mark&lt;/Name&gt;
    &lt;Description&gt;+3 HP&lt;/Description&gt;
    &lt;Condition&gt;Unlock for all librarians in the shop.&lt;/Condition&gt;
    &lt;Stats HP="3"/&gt;
  &lt;/Symbol&gt;
&lt;/BattleSymbols&gt;</code></pre>
<h3>Participation and victory rewards</h3>
<p>Place <code>Reward</code> directly inside <code>Symbol</code> to grant it at the end of a reception. A librarian can earn Dawn Earring by participating in base-game reception 1, even on defeat, or by taking part in a victory in base-game reception 2. Either qualifies.</p>
<ul>
<li>Use an empty <code>Reward</code> element with the positive reception ID in <code>stageId</code>. The optional <code>packageId</code> defaults to the mod defining the symbol. Use <code>@origin</code> for the base game or the Workshop unique ID of the mod providing the reception.</li>
<li><code>requireVictory</code> defaults to <code>false</code>. Set it to <code>true</code> to require a win. A symbol can have multiple <code>Reward</code> elements for different receptions, one per reception.</li>
<li>Only librarians who entered combat qualify, including those who died. Reserves who never entered combat are ineligible. Abandoning a reception, Floor Sparring and Page Exploration Battle give no reception rewards. Newly earned symbols appear beside each librarian on the results screen.</li>
</ul>
<p><code>Condition</code> is display text only. You can combine a <code>Reward</code> for a specific reception with a <code>grantscript</code> for a custom battle condition. Meeting either condition grants the symbol once at the end of the reception.</p>
<h3>IDs, equipment slots and text</h3>
<ul>
<li>Put one <code>Symbol</code> per entry directly under <code>&lt;BattleSymbols version="1"&gt;</code>. Give each one a unique integer <code>id</code> within your mod (1 to 2147483647). Saves use both your mod’s Workshop unique ID and the symbol’s <code>id</code>. Keep both stable after release.</li>
<li>The required <code>position</code> is one of <code>Eye</code>, <code>Nose</code>, <code>Cheek</code>, <code>Mouth</code>, <code>Ear</code>, <code>HairAccessory</code>, <code>Hood</code>, <code>Mask</code> or <code>Helmet</code>.</li>
<li>Use <code>appearanceId</code> to choose a base-game symbol in the same slot as a reference for placement and size. Its stats and scripts do not carry over. If omitted, the loader uses the first visible symbol in that slot with a positive ID and an appearance resource. Registration requires a matching appearance.</li>
<li>Use plain text or language elements for <code>Name</code> (required), <code>Description</code> (effect text) and <code>Condition</code> (displayed unlock condition). The loader tries the game’s language, then <code>en</code>, then the first child element. Use <code>jp</code> for Japanese.</li>
</ul>
<h3>Custom PNG artwork</h3>
<p>Open the <a href="symbol-editor/index.html?lang=en">Battle Symbol editor</a> to preview both views. Your browser processes the PNGs locally without uploading them.</p>
<ol>
<li>Choose the same slot as the <code>Symbol</code> entry’s <code>position</code>. If you set <code>appearanceId</code>, select the same reference ID.</li>
<li>Load a front PNG and an optional side PNG. Use transparent images cropped close to the artwork. Drag to move and resize each view. Fine-tune <code>scale</code>, <code>x</code> and <code>y</code> as needed.</li>
<li>Copy the generated <code>&lt;Image .../&gt;</code> directly inside the matching <code>Symbol</code> in <code>Symbols.xml</code>, replacing any existing <code>Image</code>. Copy the PNGs into your mod separately at the paths shown in the XML.</li>
</ol>
<p>Use the face outline and the black ovals as placement guides. The ovals mark the centers and heights of the eyes in the normal expression for eye style 0. Use the eye icon to hide the symbol temporarily. Check the final appearance with hair and expressions in game.</p>
<p>For the Eyes slot, select <strong>Align eyes</strong> to center the PNG between the eyes in front view or on the visible eye in side view. The XML includes these offsets. Zoom and opacity only affect the preview.</p>
<p>All paths are relative to <code>Symbols.xml</code>. For example, <code>&lt;Image path="Images/Stargazer.png"/&gt;</code> expects the front view at <code>BEPFTU.CustomBattleSymbol/Images/Stargazer.png</code> in your mod.</p>
<ul>
<li><code>path</code> is required for the front view. Set <code>side</code> for the side view and <code>icon</code> for the UI icon. Each uses the front image if its path is absent or the file cannot be loaded.</li>
<li>By default, the image matches the center and width of the reference symbol. <code>scale="1"</code> sets the multiplier for that size. <code>x="0"</code> and <code>y="0"</code> set offsets in units of the reference width. Positive values move the artwork right and up, respectively. For example, <code>y="0.1"</code> moves it up by 10% of that width.</li>
<li>Adjust the side view separately with <code>sideScale</code>, <code>sideX</code> and <code>sideY</code>. Each defaults to its front-view setting.</li>
</ul>
<p>If you omit <code>Image</code> or the front image cannot be loaded, the symbol uses the base-game artwork. This has no effect on unlocking the symbol or its stats.</p>
<h3>Stats while equipped</h3>
<p>Use a single optional, empty <code>Stats</code> element. Each attribute is an integer modifier per symbol and defaults to zero. The game adds up modifiers from equipped symbols before applying them to the base values.</p>
<table>
<thead><tr><th scope="col">Attribute</th><th scope="col">Allowed range</th><th scope="col">Effect</th></tr></thead>
<tbody>
<tr><td><code>HP</code>, <code>Break</code></td><td>-9999 to 9999</td><td>HP and Stagger Resist. Symbol penalties cannot reduce starting values below 1.</td></tr>
<tr><td><code>Speed</code></td><td>-99 to 99</td><td>Adjusts both minimum and maximum Speed (base range 1–99).</td></tr>
<tr><td><code>SpeedDice</code></td><td>-9 to 9</td><td>Adjusts the base number of Speed dice (1–10). Passives, Emotion Level and other battle effects apply afterward.</td></tr>
<tr><td><code>PassiveCost</code></td><td>0 to 999</td><td>Raises the normal and extended attribution limits separately. Players cannot remove or swap a symbol or Key Page if either limit would be exceeded.</td></tr>
<tr><td><code>StartHand</code></td><td>-9 to 9</td><td>Adjusts the opening draw count (minimum 0). Deck availability and hand limits still apply.</td></tr>
<tr><td><code>StartLight</code>, <code>MaxLight</code></td><td>-12 to 12</td><td>Adjusts starting Light (base 0–13) and initial maximum Light (base 1–13) independently. Starting Light cannot exceed the current maximum.</td></tr>
<tr><td><code>Resist</code></td><td>-5 to 5</td><td>Default resistance modifier for all six combinations of Slash, Pierce and Blunt damage to HP and Stagger Resist.</td></tr>
<tr><td><code>SResist</code>, <code>PResist</code>, <code>HResist</code></td><td>-5 to 5</td><td>Individual Slash, Pierce and Blunt resistances to HP damage, respectively.</td></tr>
<tr><td><code>SBResist</code>, <code>PBResist</code>, <code>HBResist</code></td><td>-5 to 5</td><td>Individual Slash, Pierce and Blunt resistances to Stagger damage, respectively.</td></tr>
</tbody>
</table>
<p>Individual values override <code>Resist</code> on the same symbol. For example, <code>&lt;Stats Resist="1" PBResist="-1" HResist="0"/&gt;</code> lowers Pierce Stagger resistance by one grade, leaves Blunt HP resistance unchanged and raises the other four by one grade. Grades stay between <code>Weak</code> and <code>Immune</code>. The status display shows increases in blue and decreases in red.</p>
<h3>Scripts for acquisition and equipment effects</h3>
<p>Both lowercase elements are optional. Place them directly inside <code>Symbol</code>. You can repeat each with different class names. See the <a href="#api-symbols">C# examples for both scripts</a>.</p>
<ul>
<li><code>&lt;grantscript&gt;ObserveStars&lt;/grantscript&gt;</code> calls <code>BEPCustomBattleSymbol_ObserveStars</code> for librarians who have yet to earn the symbol. The sample counts hits across Acts of a single reception and calls <code>TryQueueReward()</code> on the third hit. Use <code>TryQueueReward(requireVictory: true)</code> to require a win as well.</li>
<li><code>&lt;script&gt;Stargazer&lt;/script&gt;</code> runs <code>BEPCustomBattleSymbol_Stargazer</code> while equipped, alongside regular battle symbol effects. The sample grants 1 Haste at the start of each Scene.</li>
</ul>
<p>The loader looks for <code>BEPCustomBattleSymbol_</code> followed by the specified name in DLLs loaded from the provider’s <code>Assemblies/</code> directory. Exactly one class must match the case-sensitive name, ignoring namespaces. Use a public, concrete, non-generic subclass of <code>PassiveAbilityBase</code> with a public parameterless constructor. Grant scripts can use its subclass <code>BattleSymbolGrantScript</code> as their base.</p>
<p>From other events, call <code>BattleSymbols.TryQueueReward(unit, id)</code> to queue a reward for the end of the reception or <code>BattleSymbols.TryGrant(librarian, id)</code> to grant it immediately.</p>
<h3>Add all three bundled symbols to your mod</h3>
<ol>
<li>Copy <code>BEPFTU.CustomBattleSymbol/</code> and its images from <code>Examples/CustomBattleSymbol/</code> to your mod root. If you already have <code>Symbols.xml</code>, append the <code>Symbol</code> entries and avoid duplicate IDs.</li>
<li>For symbol 1, add <code>Stargazer.cs.txt</code> to your C# project as <code>Stargazer.cs</code>. <a href="#api-symbols">Reference the required DLLs and build</a>, then place the compiled DLL in your mod’s <code>Assemblies/</code> folder.</li>
<li>For symbol 3, copy the example’s <code>BEPFTU.Shop/Products.xml</code> or append just the <code>Product</code> to your existing file. If you changed the symbol’s ID, update the offer’s <code>itemId</code> to match.</li>
</ol>
<p>If a symbol is missing, look for <code>[BEPFTU.CustomBattleSymbol]</code> and its ID in the log. Out-of-range stats, unknown <code>Stats</code> attributes and missing or duplicate scripts cause the loader to skip that symbol.</p>
`
  },
  {
    id: "xml-accessories",
    title: "Accessories and guest decks",
    html: `
<p>Define an accessory in <code>BEPFTU.Shop/Accessories.xml</code> and implement its effect in your mod’s DLL. This example uses the artwork from the base-game page Bite Off (101004) and adds 3 to the wearer’s maximum HP. Compile <a href="#api-accessories">the C# example <code>BEPAccessories_Lens</code></a> into your DLL to use <code>&lt;Script&gt;Lens&lt;/Script&gt;</code>.</p>
<pre><code>&lt;LibraryShop version="1"&gt;
  &lt;Accessory id="701" rarity="Rare"&gt;
    &lt;Chapter&gt;3&lt;/Chapter&gt;
    &lt;Name&gt;&lt;jp&gt;工房のレンズ&lt;/jp&gt;&lt;en&gt;Workshop Lens&lt;/en&gt;&lt;/Name&gt;
    &lt;Description&gt;&lt;jp&gt;最大体力 +3&lt;/jp&gt;&lt;en&gt;Max HP +3&lt;/en&gt;&lt;/Description&gt;
    &lt;Artwork packageId="@origin" cardId="101004"/&gt;
    &lt;Script&gt;Lens&lt;/Script&gt;
  &lt;/Accessory&gt;
&lt;/LibraryShop&gt;</code></pre>
<p>Use a game <code>rarity</code> such as <code>Common</code>, <code>Uncommon</code>, <code>Rare</code> or <code>Unique</code>. Optional <code>Chapter</code> ranges from 1 to 7 and defaults to 1. A <code>Name</code> and <code>Description</code> are required and accept literal text, language children or <code>textId</code>. Required <code>Artwork</code> references an existing combat page by <code>cardId</code> and optional <code>packageId</code>.</p>
<p><code>Script</code> is the class-name suffix after <code>BEPAccessories_</code>. It defaults to the accessory ID. The matching public concrete type must derive from <code>BEPLibraryShop.AccessoryEffect</code>, have a public parameterless constructor and load from the provider’s <code>Assemblies/</code> tree. To sell it, add a separate offer with <code>kind="Accessory" itemId="701"</code> to <code>Products.xml</code>.</p>
<h3>Equip a guest deck</h3>
<pre><code>&lt;Accessory&gt;701&lt;/Accessory&gt;</code></pre>
<p>Add one such child to <code>/DeckXmlRoot/Deck</code> in your guest deck XML. Here <code>701</code> identifies an accessory in the same mod. For a different provider, use <code>&lt;Accessory Pid="other.mod"&gt;701&lt;/Accessory&gt;</code> with that mod’s ID and accessory number.</p>
`
  }
];
