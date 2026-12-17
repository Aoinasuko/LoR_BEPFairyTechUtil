// Player guides. Keep topic IDs and reading order in sync with play.ja.js.
window.BEPDocs = window.BEPDocs || {};
window.BEPDocs["play-en"] = [
  {
    id: "play-start",
    title: "Choosing and enabling features",
    html: `
<p>Press <kbd>N</kbd> on the Library floor map to open the Extra menu. After clearing the Rats’ reception, you can also select “…” below Credenza. The menu shows up to four available actions at a time.</p>
<p>Use <strong>Previous</strong> and <strong>Next</strong> to change pages. On the keyboard, move up or down to <strong>Back</strong>, then left or right to a page button. Press <kbd>Enter</kbd> to confirm. Press <kbd>N</kbd> or <kbd>Esc</kbd> to close the menu.</p>
<h2>What would you like to do?</h2>
<dl class="setup">
<div><dt>Collect pages</dt><dd><a href="#play-exploration">Page Exploration Battle</a><a href="#play-loot">Rewards and transfers</a></dd></div>
<div><dt>Improve a build</dt><dd><a href="#play-shop">Shop and accessories</a><a href="#play-inscription">Combat page inscription</a><a href="#play-fusion">Key page fusion and attribution</a><a href="#play-symbols">Custom battle symbols</a></dd></div>
<div><dt>Find a challenge</dt><dd><a href="#play-chain">Inscribed receptions</a><a href="#play-raid">Raid battles</a><a href="#play-receptions">Reception list and storylines</a></dd></div>
<div><dt>Test a team</dt><dd><a href="#play-favorite-folder">Favorite folders</a><a href="#play-swap-librarian">Swap assistant librarians</a><a href="#play-formations">Battle formations</a><a href="#play-sparring">Floor Sparring and sharing teams</a></dd></div>
<div><dt>Read page details</dt><dd><a href="#play-key-inspector">Key Page details and passive abilities</a><a href="#play-page-size">Combat Page description size</a><a href="#play-ui">Interface and tooltips</a></dd></div>
<div><dt>Learn battle controls</dt><dd><a href="#play-targets">Sub-target selection</a><a href="#play-hands">Extra hands</a><a href="#play-dice">Additional dice</a><a href="#play-keywords">Additional keywords</a></dd></div>
<div><dt>Revisit a reception</dt><dd><a href="#play-record">Battle recording and screenshots</a></dd></div>
<div><dt>Get help in the game</dt><dd><a href="#play-manual">Mod manuals</a></dd></div>
<div><dt>Play against another person</dt><dd><a href="#play-duel">RuinaDuel compatibility</a></dd></div>
<div><dt>Preview attack animations</dt><dd><a href="#play-animation">Dice attack animation editor</a><a href="#xml-animation">Assign an animation to a die</a></dd></div>
</dl>
<h2>Feature settings</h2>
<ol>
<li>If you’re installing the ZIP release, close the game and extract the archive into <code>LibraryOfRuina_Data/Mods</code>. Check that you have <code>Mods/B.E.P Fairy Tech Util/StageModInfo.xml</code>.</li>
<li>Launch the game with mods. Load Device Of Hermes (Workshop ID <code>3689874580</code>) first, followed by B.E.P Fairy Tech Util. If you use compatible content mods, load them after Util. Disable older standalone versions of features included in Util.</li>
<li>Press <kbd>N</kbd> in the Library and open Feature settings. Battle recording and the Dice attack animation editor start disabled. Base and Extra menu stay enabled.</li>
<li>Check the features you want. The game also enables their prerequisites. Turning off <strong>Page inscription and fusion</strong> also turns off <strong>Inscribed receptions</strong>. Turning off either <strong>Additional dice</strong> or <strong>Additional keywords</strong> disables <strong>Page Exploration Battle</strong>.</li>
<li>Each change saves automatically and takes effect when you restart the game. All save slots share these settings.</li>
</ol>
<p>Check the installation instructions for any other mods you use. If a mod lists <code>ExtraDice</code> as a requirement, for example, enable <strong>Additional dice</strong>. The <a href="#xml-features">feature ID list</a> shows the name to look for in the settings.</p>
<h2>If a button is missing</h2>
<p>Close any equipment screens or reception preparation panels and return to the Library’s main screen. During exploration, the menu only shows Feature settings and Page Exploration Battle. Choose Page Exploration Battle again to return to the campaign and access the other features.</p>
<p>Receptions, shop items and extra hands vary with the active content mods. If an item in a screenshot is missing, enable the mod that adds it and its required features, then restart the game. Installing Util alone does not add the sample content in the <code>Examples</code> folder to your game.</p>
<h2>Back up or move a save</h2>
<p>Close the game and <strong>copy both your campaign saves and the <code>B.E.P Fairy Tech Util</code> folder beside them.</strong> The default location on Windows is <code>%USERPROFILE%/AppData/LocalLow/Project Moon/LibraryOfRuina/</code>. When moving to another PC or restoring an earlier save, use both parts from the same backup. <a href="#play-record">Battle recordings</a> are stored separately in Videos.</p>
<p>When you first enable Page Inscription, the shop or raids, Util copies files from the corresponding standalone mod. The originals stay in place. If a file with the same name already exists at the destination, Util keeps it.</p>
<p>Older campaign saves can contain raid clears, the stats and effects of pages transferred from exploration, and battle formations. Enable the corresponding features and load your save to start migration. The next campaign save links to the files in the folder above for each successful transfer.</p>
<h2>If you see a Blank Page or Broken Page</h2>
<p><strong>Keep B.E.P Fairy Tech Util itself enabled.</strong> If a transferred or inscribed Combat Page cannot be loaded, it appears as a Blank Page. A missing exploration Key Page appears as a Broken Page. A fusion with missing materials appears as a <a href="#play-fusion">Broken Fused Page</a>. You cannot equip a broken Key Page.</p>
<p>Enable the relevant features and the mods that supply the pages or materials. If files are missing, close the game and restore them from your backup. Restart the game, reload your save and re-equip any pages that came off.</p>
<p>This protection does not cover every page from other mods. If the game asks whether to delete invalid items, choose <strong>No</strong> to keep them and check which mods supplied them.</p>
`
  },
  {
    id: "play-manual",
    title: "Mod manuals",
    html: `
<p>Press <kbd>F1</kbd> and select the <strong>B.E.P Mods</strong> tab to read guides supplied by enabled features and compatible mods.</p>
<ol>
<li>Expand a category on the left and select a topic. Scroll the list to see more entries.</li>
<li>If you see a page number at the top right, use <strong>Previous</strong> and <strong>Next</strong> to change pages. Scroll over the text to read longer descriptions.</li>
</ol>
<p>If the tab is missing, press <kbd>N</kbd> in the Library, open <strong>Feature settings</strong>, enable <strong>Mod manuals</strong> and restart. If a topic is missing, check whether the corresponding feature is enabled. For features without an in-game manual, see the <a href="#play-start">gameplay guide</a>.</p>
`
  },
  {
    id: "play-exploration",
    title: "Page Exploration Battle",
    html: `
<p>Receive randomly generated guests and collect their key pages and combat decks. Start with nine basic combat pages, refit your librarians after each victory and <a href="#play-loot">move your favorite finds to the campaign</a>.</p>
<h2>Start your first reception</h2>
<ol>
<li>Make sure Page Exploration Battle, Additional dice and Additional keywords are enabled in <a href="#play-start">Feature settings</a>. Press <kbd>N</kbd> in the Library and choose Page Exploration Battle.</li>
<li>Each unlocked floor has five exploration librarians. Use the list on the right to check their equipment. Exploration has its own inventories, equipment and saved decks. Passive attribution and shop accessories are unavailable here.</li>
<li>Open Invitation, choose Canard for your first run and select Start challenge. You can also use the arrow keys and <kbd>Enter</kbd>. You need no books. Select your librarians in preparation and start the reception.</li>
<li>After winning, check the results for your new pages. Select a librarian on the right to equip a key page and build the next deck from basic pages and your finds.</li>
</ol>
<p><strong>To return to the campaign</strong>, press <kbd>N</kbd> in the exploration library and choose Page Exploration Battle again. Your collection and the win count for each threat level carry over to your next visit.</p>
<h2>Choose a threat level</h2>
<p>Guest stats and passives vary with the threat level. The multipliers below affect guest HP and Stagger Resist during the reception, rounded to the nearest whole number. The Key Pages you collect retain their base stats. Starting Light is usually 3, but can reach 4 at Star of the City and Impuritas Civitatis.</p>
<table>
<thead><tr><th scope="col">Threat level</th><th scope="col">Regular guests</th><th scope="col">HP and Stagger Resist</th><th scope="col">What changes</th></tr></thead>
<tbody>
<tr><th scope="row">1 · Canard</th><td>1–3</td><td>×1</td><td>Melee pages, normal and counter dice</td></tr>
<tr><th scope="row">2 · Urban Myth</th><td>2–3</td><td>×1</td><td>Same range and dice as Canard</td></tr>
<tr><th scope="row">3 · Urban Legend</th><td>3–4</td><td>×1</td><td>Ranged pages</td></tr>
<tr><th scope="row">4 · Urban Plague</th><td>3–5</td><td>×1</td><td><a href="#play-dice">Additional dice</a> such as Retained, Linked, Guaranteed Win, Subtractive and Coin dice</td></tr>
<tr><th scope="row">5 · Urban Nightmare</th><td>3–5</td><td>×1.2</td><td>Mass attacks on Limited and Objet d'art pages</td></tr>
<tr><th scope="row">6 · Star of the City</th><td>3–5</td><td>×1.5</td><td>Limited and Objet d'art key pages have a 50% chance to start with 4 Light.</td></tr>
<tr><th scope="row">7 · Impuritas Civitatis</th><td>3–5</td><td>×2</td><td>Same options as Star of the City, with tougher guests</td></tr>
</tbody>
</table>
<h2>Build a deck around your key page</h2>
<p>Starter key pages and those found at Canard and Urban Myth are melee-only. From Urban Legend onward, you can also find <strong>Ranged</strong> key pages that allow both melee and ranged combat pages, and <strong>Ranged Only</strong> key pages. Guests build their decks around the same restrictions.</p>
<p class="tip"><strong>Ranged Only excludes the basic melee pages in your starter deck.</strong> If you’re short on ranged pages, choose Ranged to mix both types. Any key page can use mass attacks.</p>
<p>New key pages, including starter gear, have one base Speed die. Limited and Objet d'art key pages at Urban Legend and all rarities from Urban Plague onward can gain one Speed passive. Speed adds one die. Urban Nightmare unlocks two more possibilities. Speed II adds two dice, and Speed III adds one die plus another at Emotion Level 3. Key pages you already own keep their original stats and abilities.</p>
<h2>Use paired effects and Incineration</h2>
<p>Limited pages unlock 100 pairs of effects that share a trigger, such as drawing one page and restoring 1 Light on use. Objet d'art adds another 100 pairs.</p>
<p>[Combat Start] triggers before the page takes its turn. The Shield from Device Of Hermes absorbs damage only for the current Scene. Clash Power Up boosts clashes in the next Scene.</p>
<p>To trigger [<a href="#play-keywords">Incineration X</a>] during page assignment, hover over the page in hand and press <kbd>Tab</kbd> to spend X Light and discard it. Playing the page or discarding it another way won’t trigger the effect. For example, [Incineration 0] with a one-page draw lets you replace the page without spending Light.</p>
<p>By default, each page effect roll has a 5% chance to include Incineration alongside ordinary effects. The roll can still pick an ordinary effect. All rarities can have Incineration effects that help the user. Limited and higher pages can also support all allies or weaken all enemies.</p>
<p>The default pool contains 400 dice, 750 page effects and 300 die effects. See <a href="#xml-exploration">exploration page generation</a> to adjust how often an effect appears and which rarities can roll it.</p>
<h2>After ten wins at one level</h2>
<p>Win ten regular receptions at the same level to turn its icon red and reveal <strong>BOSS</strong>. Each level keeps its own count. A loss leaves your progress intact, and you can play another level before returning to the boss.</p>
<figure><a href="assets/play/exploration-boss.png"><img src="assets/play/exploration-boss.png" width="1600" height="900" loading="lazy" alt="The Japanese Invitation panel shows red BOSS markers for Canard and Star of the City. Star of the City is selected."></a><figcaption>At Star of the City, the two escorts have 1.5 times their base HP and Stagger Resist. The boss has three times its base values.</figcaption></figure>
<p>The next reception at that level has one boss with an Objet d'art key page and two escorts. The boss doubles the usual HP and Stagger Resist for the level. Its combat pages have 1.5 times the usual point budget.</p>
<p class="tip"><strong>You can back out of preparation and keep the boss available.</strong> Starting the battle resets that level’s counter. Win or lose, you need another ten regular wins to trigger the next boss.</p>
<p>For help making room for the next reception, see <a href="#play-loot">Exploration rewards, sales and transfers</a>.</p>
`
  },
  {
    id: "play-loot",
    title: "Exploration rewards, sales and transfers",
    html: `
<p>Win a <a href="#play-exploration">Page Exploration Battle</a> to receive every guest’s key page and full deck, including copies they never played.</p>
<h2>Manage your collection</h2>
<p>Open the key page or combat page inventory in exploration. Check the selection in the confirmation dialog before choosing Yes.</p>
<table>
<thead><tr><th scope="col">Control</th><th scope="col">Result</th></tr></thead>
<tbody>
<tr><th scope="row">Hover and press <kbd>Z</kbd></th><td>Move one copy to the campaign. Equip it there or use it for <a href="#play-inscription">inscription</a> or <a href="#play-fusion">key page fusion</a>.</td></tr>
<tr><th scope="row">Hover and press <kbd>Ctrl</kbd></th><td>Sell one copy for PP.</td></tr>
<tr><th scope="row">Filter the list and press <kbd>Shift</kbd> + <kbd>Ctrl</kbd></th><td>Sell all eligible matches, including those off screen. Check the total number of copies and PP before confirming.</td></tr>
</tbody>
</table>
<p class="tip"><strong>Transfers are one-way.</strong> Your exploration inventory loses one copy and you cannot move it back. Enable Page Exploration Battle, Additional dice and Additional keywords to use these pages in the campaign. Crafting also requires Page inscription and fusion. If you disable exploration, transferred pages temporarily appear as <a href="#play-start">Blank Pages or Broken Pages</a>.</p>
<p>Starting key pages, basic combat pages, equipped key pages and combat pages in decks are protected. Moving or selling a key page returns its deck to the exploration inventory.</p>
<figure><a href="assets/play/exploration-transfer.png"><img src="assets/play/exploration-transfer.png" width="1600" height="900" loading="lazy" alt="Japanese confirmation dialog after pressing Z over a key page in exploration."></a><figcaption>To bring the combat pages from that deck along, transfer them separately from the combat page list.</figcaption></figure>
<h2>Capacity and PP</h2>
<p>You can hold <strong>1,000 key pages and 1,000 combat pages</strong> in exploration. Equipped finds count toward the limits. Starting equipment is exempt. The results show how many excess rewards you lost. Leave space for three key pages and 27 combat pages before a boss battle to keep every reward.</p>
<p>Exploration Key Pages and Combat Pages use the <a href="#play-shop">shop price table</a>. If the shop is disabled, you receive pending sale proceeds the next time you enter exploration after enabling it.</p>
<p>With the shop enabled, you also earn PP for exploration victories. Count every copy in all guests’ decks at 1 point for Paperback, 2 for Hardcover, 5 for Limited and 10 for Objet d’art. Multiply by the exploration threat level (1–7). At Urban Legend, a total of 40 points earns you 120 PP in addition to the pages.</p>
<h2>Which pages should I keep?</h2>
<p>Higher threat levels, Light costs and rarities allow more points for dice and abilities. A guest can carry up to three copies of a Paperback or Hardcover, two of a Limited page and one of an Objet d'art page.</p>
<ul>
<li><strong>Limited and above</strong> add 100 possible dice, 50 conditional abilities such as Singleton and 50 abilities with <a href="#play-keywords">Reminiscence</a>. To activate Singleton, build a deck with no duplicate combat pages.</li>
<li><strong>Objet d'art</strong> adds another 100 dice and 50 special effects, including destroying an opposing die or reusing an attack die that hit. Each special effect can trigger once per play.</li>
</ul>
<p>These options depend on the combat page’s own rarity. Threat level, range and point limits still apply. Pages collected from a boss keep their rolled dice and effects.</p>
`
  },
  {
    id: "play-shop",
    title: "Shop and Accessories",
    html: `
<p>Sell spare Combat Pages and accessories for PP to spend on new equipment. After clearing the Rats’ reception, press <kbd>N</kbd> in the Library and open <strong>Shop</strong>. Your available PP appears at the top right.</p>
<h2>Earn PP by winning regular receptions</h2>
<p>With the shop enabled, win a regular reception to earn PP for guests defeated across all Acts. Losing or leaving early earns no PP. Raids, sparring and exploration are excluded.</p>
<p>Each defeated guest earns you <strong>3 × (maximum HP + maximum Stagger Resist) + the sale value of every Combat Page in their deck</strong>. Count duplicate copies separately. A guest with 40 HP, 20 Stagger Resist and a deck worth 30 PP earns you 210 PP.</p>
<p>To see your earnings, switch <strong>Reception PP alerts</strong> to <strong>ON</strong> at the bottom right of the shop’s Buy tab before the reception. On victory the amount appears in the same dialog as book rewards. Alerts default to <strong>OFF</strong>. You still receive the PP with alerts off.</p>
<h2>Earn PP by selling pages</h2>
<p>On the Sell tab, select an unequipped Combat Page or accessory. Enter a quantity or adjust it with + and −, then select <strong>Sell for</strong> the displayed PP total at the bottom right. The shop does not accept basic pages or Key Pages. To sell a Key Page you found in exploration, use the <a href="#play-loot">exploration inventory</a> before transferring it.</p>
<table>
<thead><tr><th scope="col">Page or accessory threat level</th><th scope="col">Paperback</th><th scope="col">Hardcover</th><th scope="col">Limited</th><th scope="col">Objet d’art</th></tr></thead>
<tbody>
<tr><th scope="row">Canard, Urban Myth or undefined</th><td>1 PP</td><td>2 PP</td><td>5 PP</td><td>10 PP</td></tr>
<tr><th scope="row">Urban Legend or Urban Plague</th><td>2 PP</td><td>4 PP</td><td>10 PP</td><td>20 PP</td></tr>
<tr><th scope="row">Urban Nightmare or Star of the City</th><td>3 PP</td><td>6 PP</td><td>20 PP</td><td>50 PP</td></tr>
<tr><th scope="row">Impuritas Civitatis</th><td>5 PP</td><td>10 PP</td><td>30 PP</td><td>100 PP</td></tr>
</tbody>
</table>
<p>Single and bulk sales use each page or accessory’s own threat level and rarity to price each copy.</p>
<p>For a bulk sale, filter by name or effect, threat level, or source mod. Choose <strong>Sell all matching pages</strong> to include every matching copy, even those off screen. <strong>With no filters, this includes everything you can sell.</strong> Check the number of copies and total PP before choosing Yes.</p>
<h2>Unlock and buy items</h2>
<ol>
<li>On the Buy tab, hover over an item to read its effect. More items appear as the Library progresses. You can filter purchases by name, effect or threat level and choose <strong>Reset</strong> to clear the filters.</li>
<li>Select a greyed-out item to see the required Combat Pages at the bottom. Sell one copy of each listed page in this shop to unlock the item.</li>
<li>Select an item and choose <strong>Buy one</strong>. For example, Backstreet Grip costs 50 PP. Choose Back to close the shop and save the trades from this visit.</li>
</ol>
<p><strong>Sold out</strong> means the shop has no more stock. A page can also reach its ownership limit while stock remains. Enabling the shop increases the campaign limit for Combat Pages normally capped at 150 to 99,999 copies of each, including equipped copies. <a href="#play-loot">Exploration inventory limits</a> are separate.</p>
<p>If the game cannot find an offer or the item it sells when you load a save, the shop resets the purchase count for that offer only. This can happen after disabling a content mod. Sold-out and locked offers keep their counts. You keep your shop inventory and sales history, but spent PP is not refunded.</p>
<figure><a href="assets/play/Shop.png"><img src="assets/play/Shop.png" width="1600" height="900" loading="lazy" alt="The Buy tab with the PP balance at the top right and Reception PP alerts at the bottom right."></a><figcaption>Each item’s price appears below it. The Japanese interface shows Reception PP alerts at the bottom right, set to OFF by default.</figcaption></figure>
<h2>Unlock a Battle Symbol for all librarians</h2>
<p>When the shop and <a href="#play-symbols">custom battle symbols</a> are enabled, the <strong>Battle Symbols</strong> tab appears if a compatible mod has an offer visible at your current progress. Filter by source mod, name or effect. Select a symbol, choose <strong>Unlock for all librarians</strong> and close the shop with <strong>Back</strong> to complete the purchase.</p>
<p>One purchase makes the symbol available to every current and future librarian. Existing owners keep their equipment. You cannot buy the same symbol twice or sell it.</p>
<figure><a href="assets/play/symbol-shop.png"><img src="assets/play/symbol-shop.png" width="1600" height="900" loading="lazy" alt="The Battle Symbols tab with effects and price for Stargazer’s Eye and the unlock button in the lower right."></a><figcaption>Hover over an item to check its slot and effects. This Japanese screenshot shows a mod that offers Stargazer’s Eye. The selection and prices depend on the mod.</figcaption></figure>
<h2>Equip an accessory</h2>
<p>Open a librarian’s Combat Pages and click the + at the bottom right of the deck. Choose an accessory for the equipped Key Page. Each Key Page has one accessory slot in addition to its nine Combat Pages. Click the occupied slot to swap accessories or choose <strong>Unequip</strong> to return one to your inventory.</p>
<p>Accessories activate automatically when their conditions are met. During a reception, select a librarian or guest and hover over their accessory beside the Abnormality Pages to check its effect and conditions.</p>
`
  },
  {
    id: "play-inscription",
    title: "Page Inscription",
    html: `
<p>Combine two Combat Pages into one that carries both page effects. After clearing the Rats’ reception, press <kbd>N</kbd> in the Library or click the ellipsis below Credenza. Choose <strong>Page Inscription</strong> from the extra menu.</p>
<h2>Choose the base and material</h2>
<p>Type part of a page name to filter the list on the right. To replace the base or material, select <strong>Change</strong> on the left.</p>
<ol>
<li>On the Create tab, select the base and then the material from the list on the right. The result keeps the base’s Light cost. The material’s original cost must be no higher than the base’s.</li>
<li>Choose how to handle the dice. To change a die, select one die from each page.</li>
<li>Check the preview in the center and select <strong>Consume 2 pages and create</strong>. Leave the name blank to generate one automatically.</li>
</ol>
<table>
<thead><tr><th scope="col">Option</th><th scope="col">Dice on the finished page</th></tr></thead>
<tbody>
<tr><td>Keep dice</td><td>Keep all the base dice and their effects.</td></tr>
<tr><td>Replace die</td><td>Replace the selected base die with the material die, including its effects.</td></tr>
<tr><td>Add effect</td><td>Add the material die’s effect to the base die. The base die keeps its type and roll range.</td></tr>
</tbody>
</table>
<p>Choose pages that have never been inscribed and remove them from your decks first. Using the same page twice takes two copies. After the true ending, check <strong>Forbidden Page (unrestricted)</strong> to use a higher-cost material and create a Forbidden Page.</p>
<p>Ordinary basic pages are ineligible. With <strong>Additional keywords</strong> enabled, some basic pages with abilities such as Choice or Incineration may appear with <strong>Owned ∞</strong>. Creating or duplicating a page leaves that ingredient unlimited. It cannot serve as a <a href="#play-fusion">legacy in Key Page Fusion</a>.</p>
<p>In the preview, hold <kbd>Tab</kbd> to see the <a href="#play-keywords">other Choice face or the evolution</a>. When both are available, hold <kbd>Tab</kbd> for the evolution or <kbd>Shift</kbd> + <kbd>Tab</kbd> for the other face.</p>
<figure><a href="assets/play/PageAppend-English.png"><img src="assets/play/PageAppend-English.png" width="1600" height="900" loading="lazy" alt="Inscription screen with the ingredients on the left and available pages on the right."></a><figcaption>Check the dice and inherited effects in the central preview before spending the pages.</figcaption></figure>
<h2>Duplicate or delete an inscription</h2>
<p>The Created tab holds up to 100 designs. Select <strong>Consume original pages to duplicate</strong> to spend the same two ingredients for another copy. The design stays on the list even if you have no copies left.</p>
<p><strong>Delete this page → Confirm deletion removes every copy.</strong> This includes duplicates in your inventory, equipped decks and saved decks. Deleting a design frees one slot. You do not get the ingredients back.</p>
`
  },
  {
    id: "play-key-inspector",
    title: "Key Page details and passive abilities",
    html: `
<p>With <strong>Page inscription and fusion</strong> enabled, hover over a Key Page in the Library or during reception preparation and press <kbd>P</kbd>. You can inspect that copy without changing equipment, including donor pages on the attribution screen.</p>
<ul>
<li><strong>Base Stats</strong> on the left shows HP, Stagger Resist, the range and number of Speed dice, starting and maximum Light, starting hand size, and resistance ratings and multipliers for Slash, Pierce and Blunt.</li>
<li>Click <strong>View Passive Abilities</strong> in the center to separate Key Page Passives, Attributed Passives and <a href="#play-fusion">Extended Attributed Passives</a> into three columns. Each column scrolls independently.</li>
<li><strong>Combat Pages</strong> on the right shows each deck and pages gained at specific Emotion Levels. For an equipped Key Page, you can also check the librarian’s equipped <strong>Battle Symbols</strong> below, including <a href="#play-symbols">custom symbols</a>.</li>
</ul>
<p>Choose <strong>Back</strong> or press <kbd>Esc</kbd> to return from the passive list to the overview. Press <kbd>Esc</kbd> again to close it. Pressing <kbd>P</kbd> closes either screen directly.</p>
`
  },
  {
    id: "play-fusion",
    title: "Key Page Fusion and Extended Attribution",
    html: `
<p>Fuse two Key Pages to choose which innate passives to keep and transfer one resistance. After the true ending, Extended Attribution gives you a separate allowance for extra passives alongside standard attribution.</p>
<h2>Fuse two Key Pages</h2>
<ol>
<li>After clearing the Rats’ reception, press <kbd>N</kbd> in the Library and open <strong>Key Page Fusion</strong>. Choose the base on the left and a material in the center. Unequip and unlock both pages and remove any attributions involving them.</li>
<li>For an optional legacy, select a Combat Page with a page effect on the right. The legacy adds that effect to every Combat Page the wearer uses. Select <strong>Next</strong> to continue with or without a legacy.</li>
<li>To transfer a resistance, select one of the six slots on the left. Select it again to undo the choice. Switch between Base and Material in the center to choose the innate passives you want to keep.</li>
<li>Check the result and its name on the right, then select <strong>Fuse</strong> and confirm.</li>
</ol>
<p>Standard fusion gives you <strong>30 points</strong> for passives and the legacy combined. A legacy costs twice the Combat Page’s original Light cost plus two. A 3-cost page takes 8 points, leaving 22 for passives.</p>
<p>Standard fusion adds 10% of the material’s combined HP and Stagger Resist to the base’s HP. After the true ending, <strong>Forbidden Page (unrestricted)</strong> adds half the material’s HP and half its Stagger Resist to the matching stats instead. It also removes the point limit and lets you use <a href="#play-inscription">inscribed Combat Pages</a> for legacies.</p>
<figure><a href="assets/play/CorePageFusion-English.png"><img src="assets/play/CorePageFusion-English.png" width="1600" height="900" loading="lazy" alt="Key Page Fusion showing the resistance choices and innate passives."></a><figcaption>The preview on the right shows the selected resistance and passive abilities.</figcaption></figure>
<h2>Recover both Key Pages</h2>
<p>Unequip the fused page and remove any standard or extended attributions involving it. Open <strong>Book → Key Page → Fused Pages</strong> and select it. Check both names and choose Yes to recover the base and the material. <strong>The Combat Page spent on a legacy is lost.</strong></p>
<p class="tip"><strong>To restore a Broken Fused Page, keep the fusion intact.</strong> Enable Page inscription and fusion and the mods that supply its ingredients. For materials from exploration, enable Page Exploration Battle too. Restore the <a href="#play-start">matching save and external files</a> and reload.</p>
<p>To recover only the available materials, enable Page inscription and fusion and follow the dismantling steps above. If exploration is disabled, its materials remain as Broken Pages. Once you dismantle the fusion, you cannot recover missing materials from other mods or the Combat Page spent on the legacy.</p>
<h2>Use Extended Attribution</h2>
<p>Open the attribution menu on the receiving Key Page and choose <strong>Extended Attribution</strong>. Add up to four donors on the right, select passives in the center, then choose Confirm. The limit is 12 points plus any attribution bonuses from equipped <a href="#play-symbols">custom Battle Symbols</a>. You cannot select duplicate passives or passives that conflict with one of the same type.</p>
<p>The extra passives activate when the wearer reaches <strong>Emotion Level 3</strong> in a reception. To equip a donor again, click the × beside its name here and confirm.</p>
<p>After confirming, hover over the recipient Key Page and press <kbd>P</kbd>. Open the <a href="#play-key-inspector">passive list</a> to compare standard and extended attributions.</p>
`
  },
  {
    id: "play-chain",
    title: "Endless Inscriptions",
    html: `
<p>See how many Acts one floor can survive against guests wielding inscribed Combat Pages. This challenge costs no invitation books.</p>
<h2>Start from the invitation map</h2>
<ol>
<li>Enable <strong>Inscribed receptions</strong> in the feature settings. This also enables <a href="#play-inscription">Page Inscription</a>. Restart the game if you change the settings.</li>
<li>Once you reach Chapter 7, Impuritas Civitatis, open the invitation map. Select <strong>Endless Inscriptions</strong> to the right of the Hana Association and send the invitation. The challenge is unavailable during the Reverberation Ensemble’s first assault on the individual floors.</li>
<li>Choose one floor and up to five librarians, then start the reception. After each win, the survivors carry their Emotion Levels into the next Act.</li>
</ol>
<h2>How the opposition grows</h2>
<table>
<thead><tr><th scope="col">Acts</th><th scope="col">Guests</th></tr></thead>
<tbody>
<tr><td>1–4</td><td>1</td></tr>
<tr><td>5–9</td><td>2</td></tr>
<tr><td>10–19</td><td>3</td></tr>
<tr><td>20–29</td><td>4</td></tr>
<tr><td>30 onward</td><td>5</td></tr>
</tbody>
</table>
<p>In Act 1, the guest starts with 200 base HP and 100 Stagger Resist. Each stat grows by 5 per Act. Guests with Speed III appear from Act 3 onward. Their decks can include copies of your own inscriptions. You keep the originals.</p>
<h2>Track your streak</h2>
<p>If both sides fall in the same Act, it does not count as a win. Guests drop no books. At the end of the run, you’ll see your wins and personal best. Each new attempt starts at Act 1.</p>
`
  },
  {
    id: "play-raid",
    title: "Raid Battles",
    html: `
<p>Bring up to five librarians from each of two floors into the same battle, for a team of up to ten. After clearing the Rats’ reception, press <kbd>N</kbd> in the Library and open <strong>Raid Battles</strong>. You spend no invitation books.</p>
<figure><a href="assets/play/RaidList.png"><img src="assets/play/RaidList.png" width="1450" height="700" loading="lazy" alt="Raid list with one available battle and two locked entries."></a><figcaption>Choose a locked entry to see its prerequisites. The example shows the Japanese interface.</figcaption></figure>
<h2>Choose the main and sub floors</h2>
<ol>
<li>Pick a reception from the list. Use the up and down arrows and <kbd>Enter</kbd> to choose a raid, or scroll through a long list with <kbd>Page Up</kbd> and <kbd>Page Down</kbd>. If a raid is locked, clear the prerequisites listed in its row. You need two eligible floors to deploy.</li>
<li>In the center of the preparation screen, left-click an emblem to set the main floor and right-click one to set the sub floor. Choosing the emblem assigned to the other role swaps the two.</li>
<li>The main floor’s librarians appear in the upper row on the right, with the sub floor’s below. Select a portrait to check equipment and decks, then start the reception at the top of the screen.</li>
</ol>
<p>Assign Combat Pages to both teams on the main floor’s stage. If the HP bars on the right cover a back-row Speed die, hover over the bars to move them aside.</p>
<h2>Emotion Coins and page choices</h2>
<p>Each raid sets the extra Emotion Coins that surviving librarians receive at the start of a Scene and how you choose Abnormality and E.G.O pages. The table shows the included raids. The usual Emotion Coin cap applies.</p>
<table>
<thead><tr><th scope="col">Raid</th><th scope="col">Extra coins per librarian</th><th scope="col">When offered a page</th></tr></thead>
<tbody>
<tr><td>Xiao, Distorted Yan</td><td>1</td><td>Use Switch above Hide to compare the floors’ offers. Pick one page in total.</td></tr>
<tr><td>The Black Silence</td><td>2</td><td>Pick one page from the main floor, then one from the sub floor. If only one floor has candidates, take one from that floor.</td></tr>
</tbody>
</table>
<p>Both floors share the E.G.O pages you acquire. Survivors from the same two floors continue to the next Act. Winning the final Act marks the raid as Cleared on the list.</p>
<p>Raid Battles temporarily disappears from the extra menu during the Reverberation Ensemble’s first assault on the individual floors.</p>
<p>If Raid Battles disappears after moving a save, check <code>B.E.P Fairy Tech Util/Raid/</code> in the <a href="#play-start">matching backup</a>. When neither the clear history nor its backup can be read, raids stay unavailable to preserve the original record.</p>
`
  },
  {
    id: "play-sparring",
    title: "Floor Sparring",
    html: `
<p>In the Library, press <kbd>N</kbd> and open <strong>Floor Sparring</strong> to test a formation against your own librarians. Sparring costs no books and grants no rewards or reception clears.</p>
<h2>Face one of your floors</h2>
<ol>
<li>Set up the opposing floor in the Library. Equip any shop accessories before opening Floor Sparring. You can inspect them during preparation.</li>
<li>Click the <strong>opposing floor</strong> or use the arrow keys and <kbd>Enter</kbd>. The number beside each floor counts the librarians who can participate. Your opponents keep the lineup they had at the moment you chose them.</li>
<li>In reception preparation, select your own floor and librarians, then click <strong>Begin Stageplay</strong>. You can pick the same floor to face a copy of your own team.</li>
</ol>
<p>Opponents have access to the Abnormality and E.G.O pages their floor has unlocked. Enable <strong>Page inscription and fusion</strong> to include fused pages and extended attributions. With <strong>Library shop</strong> enabled, equipped accessories apply to both sides. Equipment used by opponents leaves your inventory untouched.</p>
<h2>Fight a formation shared by another player</h2>
<ul>
<li><strong>To share a formation,</strong> choose <strong>Export</strong>, pick a floor and review the required mods and features. Add any other mods with <strong>+</strong>, then click <strong>Save as…</strong>. Send the formation file (<code>*.lorformation.xml</code>) together with the list copied to your clipboard.</li>
<li><strong>To face a shared formation,</strong> enable the listed mods and features and restart the game. Open <strong>Floor Sparring</strong> → <strong>Import</strong> and select the file. The imported pages and equipment are available only to the opponents in that match.</li>
</ul>
<h2>Why a second process starts during sparring</h2>
<p>Before playing a page, the opponent can consider Incineration and <a href="#api-sparring">hand actions supported by other mods</a>. A second process may start automatically to compare the outcomes. You can keep playing without switching windows.</p>
<p>If the comparison times out, your opponent continues choosing pages as usual. For troubleshooting, logs are in <code>%TEMP%/BEPFTU.SimulationBattle/Sessions</code> and the cache is in <code>%LOCALAPPDATA%/BEPFTU.SimulationBattle/Runtime</code>.</p>
`
  },
  {
    id: "play-duel",
    title: "RuinaDuel compatibility",
    html: `
<p>RuinaDuel matches with another player support pages collected in exploration, inscribed and fused pages, and accessories. To face an AI opponent using a formation file from another player, use <a href="#play-sparring">Floor Sparring</a>.</p>
<ol>
<li>Both players should enable RuinaDuel and use the same version of B.E.P Fairy Tech Util. The included patch loads automatically. It needs no separate installation or switch in Feature settings.</li>
<li>Press <kbd>N</kbd> in the Library, open <strong>Feature settings</strong> and match your selections with the other player’s. Both players should also enable the mods that supply pages or materials in either formation. Restart after making changes.</li>
<li>You can play pages from <a href="#play-hands">extra hands</a> and use <a href="#play-dice">additional dice</a>. <a href="#play-keywords">Choice, Incineration and Group Combat</a> and <a href="#play-targets">sub-target selection</a> use the same controls as regular receptions. Wait for Incineration to finish before confirming your actions.</li>
</ol>
<p>If you see <code>B.E.P Fairy Tech Util features differ</code> when loading a formation, compare the <code>Local</code> and <code>Peer</code> lists, match the differing settings and restart.</p>
`
  },
  {
    id: "play-symbols",
    title: "Custom battle symbols",
    html: `
<p>Custom battle symbols are enabled by default. Enable a mod that adds symbols, then meet its conditions to earn them. The screenshots below show a mod that uses the bundled examples. Installing Util alone does not make these symbols available.</p>
<h2>Earn symbols in a reception</h2>
<p>Participation rewards go to librarians who fought in the specified reception, even on defeat. Victory rewards require winning the whole reception. Both include fallen librarians and exclude reserves who never fought. Abandoning a reception, sparring and exploration do not grant reception rewards.</p>
<p>If the condition is “Land three hits in one reception,” use the same librarian for all three hits. Hits carry over between Acts and reset at the next reception. A librarian who already owns the symbol cannot earn it again, even if it is unequipped.</p>
<p>The results screen lists new symbols beside each librarian on the right. You can equip them later. Some symbols are available as <a href="#play-shop">library-wide purchases in the shop</a>.</p>
<figure><a href="assets/play/symbol-result.png"><img src="assets/play/symbol-result.png" width="1600" height="900" loading="lazy" alt="Two librarians and their new Battle Symbols appear on the right of the results screen."></a><figcaption>Both participants earned Dawn Earring on defeat. The fallen librarian also earned Stargazer’s Eye. The example shows the Japanese interface.</figcaption></figure>
<h2>Equip a symbol and check its effects</h2>
<ol>
<li>In the Library, select the librarian who earned the symbol and open their information tab.</li>
<li>Under <strong>Battle Symbols</strong> in the lower right, select a slot such as the eyes or ears, then choose a symbol from the list. Check its name and description because it can look like a base game symbol with different effects. Each slot holds one symbol.</li>
<li>Turn off the slot’s visibility to hide the symbol while keeping its effects. To remove the effects too, open the slot and choose <strong>Unequip</strong>.</li>
</ol>
<figure><a href="assets/play/symbol-equipment.png"><img src="assets/play/symbol-equipment.png" width="1600" height="900" loading="lazy" alt="The star-patterned glasses of Stargazer’s Eye appear on the librarian’s face and in the eye slot."></a><figcaption>The equipped symbol appears at the top. The star-patterned glasses in this example use custom artwork from the mod.</figcaption></figure>
<p>Some mods use different images for the front view, side view and icon. If the front image is missing, the game uses a base game symbol’s appearance for that slot. The effects stay the same.</p>
<p>Symbols can change HP, Stagger Resist, Speed, the number of Speed dice, starting hand size, starting Light and starting maximum Light. Some effects trigger at the start of a Scene, at the start of combat or when rolling dice.</p>
<p>Resistances to HP and Stagger damage change independently. A +1 raises a resistance by one rank and a −1 lowers it by one rank. The librarian’s stats show <strong>improved resistances in blue and reduced resistances in red</strong>.</p>
<figure><a href="assets/play/symbol-stats.png"><img src="assets/play/symbol-stats.png" width="1600" height="900" loading="lazy" alt="Librarian stats on the right show the Slash resistance for HP in blue and the Pierce resistance for Stagger in red."></a><figcaption>This librarian takes less HP damage from Slash attacks and more Stagger damage from Pierce attacks.</figcaption></figure>
<h2>Increase attribution limits</h2>
<p>Attribution bonuses from equipped symbols add up and increase the limits for standard and <a href="#play-fusion">Extended Attribution</a> separately. If both limits are 12, a +2 symbol gives you <strong>14 standard points and 14 extended points</strong>. Extended Attribution still accepts up to four donors.</p>
<p>If removing or replacing a symbol or Key Page would put you over either limit, the game blocks the change. Reduce the cost of the affected passives first. If you still cannot remove a symbol, check the librarian’s starter Key Page for attributed passives too.</p>
<h2>Swapping librarians and saving progress</h2>
<p>When you <a href="#play-swap-librarian">swap assistant librarians</a>, each assistant keeps their earned symbols, equipped symbols and visibility settings, even across floors.</p>
<p>Earned symbols, equipped slots and visibility settings are saved in <code>B.E.P Fairy Tech Util/CustomBattleSymbol/</code>. If you disable the feature or the mod that supplies a symbol, its slot shows the previous base game symbol or stays empty if none was equipped.</p>
<p>Before disabling a symbol’s source mod or the feature, bring both standard and extended attributions within their limits without the bonus. Loading over the limit can remove attributed passives. When moving to another PC, <a href="#play-start">copy your save and external files together</a>.</p>
<p>For a closer look at these examples, see the <a href="#xml-symbols">sample Battle Symbol settings</a> and <a href="#api-symbols">unlock conditions and equipment effects</a>. The <a href="symbol-editor/index.html?lang=en">Battle Symbol editor</a> lets you preview where an image sits when equipped.</p>
`
  },
  {
    id: "play-favorite-folder",
    title: "Favorite folders",
    html: `
<p>Keep frequently used pages at the top of the list. Favorite folders are enabled by default.</p>
<ol>
<li>In the Library or before a reception, hover over a Key Page or Combat Page and press <kbd>F</kbd>.</li>
<li>Choose a number from <strong>1 to 10</strong>. Click the field beside any number to enter a folder name of up to 24 characters. Clear the field to restore the default name, “Favorites”.</li>
<li>Choose <strong>Save</strong> to apply the number and names together. Save a different number to move the page, or choose <strong>No folder</strong> and save to remove it. Press <kbd>Esc</kbd> or right-click to discard edits.</li>
</ol>
<figure><a href="assets/play/favorite-picker.png"><img src="assets/play/favorite-picker.png" width="1600" height="900" loading="lazy" alt="Folder 01 selected in turquoise in the Japanese picker with a custom name entered beside it."></a><figcaption>The turquoise number shows the destination. You can edit other names without changing the selected number.</figcaption></figure>
<h2>Open Combat Page folders</h2>
<p>Copies of a Combat Page stay together. Click a folder at the top of the list to open or close it. You can add pages to your deck directly from an open folder.</p>
<figure><a href="assets/play/favorite-combat.png"><img src="assets/play/favorite-combat.png" width="1600" height="900" loading="lazy" alt="Combat Page folders 01 and 10 open at the same time."></a><figcaption>Each page shows its folder number at the lower right. The folder counts distinct pages, regardless of how many copies you own.</figcaption></figure>
<h2>Organize Key Pages</h2>
<p>Each Key Page gets its own assignment under a folder heading. You can separate copies with different decks or attributed passives. A librarian’s default Key Page cannot be assigned.</p>
<figure><a href="assets/play/favorite-keys.png"><img src="assets/play/favorite-keys.png" width="1600" height="900" loading="lazy" alt="Two favorite headings above the regular reception groups in the Key Page list."></a><figcaption>Two copies of the same Key Page appear separately under 01 and 10. The heading shows the number of matching copies in parentheses.</figcaption></figure>
<p>Both lists share folder names. Searching or filtering shows only folders with matching pages. Each <a href="#xml-features">save slot</a> keeps separate names and assignments for the campaign and exploration.</p>
`
  },
  {
    id: "play-swap-librarian",
    title: "Swap assistant librarians",
    html: `
<p>Use the upper-right roster on the Library floor or equipment screen to swap two assistants on the same floor or across floors. This feature is enabled by default.</p>
<ol>
<li><strong>Hold the right mouse button</strong> over an assistant for about 0.35 seconds. Start dragging when their portrait and name appear.</li>
<li>To switch floors, keep holding the button and hover over a floor icon above the roster. On the floor screen you can also hover over a floor on the central map.</li>
<li>Hover over another assistant. When their name appears in turquoise, <strong>release the right button</strong> to swap and save. Press <kbd>Esc</kbd> or release away from a valid target to cancel.</li>
</ol>
<p>Names, appearance settings, projections, equipped Key Pages, decks, passive attributions and gifts travel with each assistant. Starter Key Pages match the destination floor. Patron librarians, locked librarians and empty slots are excluded. Swapping is unavailable during reception preparation and Page Exploration Battles.</p>
`
  },
  {
    id: "play-formations",
    title: "Battle formations",
    html: `
<p>In the Library, press <kbd>N</kbd> and open <strong>Battle Formations</strong> to save a floor’s Key Pages, Combat Page decks and passive attributions together. All floors share 100 slots.</p>
<p>For Key Pages with multiple decks, the formation records each deck and which one is active. Enable <strong>Page inscription and fusion</strong> to save fused Key Pages and <a href="#play-fusion">extended attributions</a>. To move a librarian together with their appearance and equipment, use <a href="#play-swap-librarian">Swap assistant librarians</a>.</p>
<h2>Save and load a formation</h2>
<ol>
<li>Select the floor on the left and check the librarians at the top. Each screen shows five slots. Use <strong>Previous</strong> and <strong>Next</strong> or <kbd>Page Up</kbd> and <kbd>Page Down</kbd> to move between screens.</li>
<li>Enter a name in an empty slot and click <strong>Save</strong>. Names can be up to 64 characters. Leave the name blank in a new slot to use the floor name. The game asks before overwriting a formation.</li>
<li>Select the destination floor on the left and click <strong>Load</strong> beside the saved formation. Equipment goes to librarians in roster order, even when you choose a different floor.</li>
</ol>
<p><strong>Save any lineup you want to keep in another slot before loading.</strong> Loading takes effect immediately and can move a Key Page from another floor. If you lack pages or a librarian’s equipment is locked, the completion message identifies the librarians whose equipment could not be changed.</p>
<p>Each Library’s formations are stored in <code>B.E.P Fairy Tech Util/BattleFormation/</code>. When importing an older save, an existing external preset takes priority over the copy in the same slot in the save. To use your formations on another PC, <a href="#play-start">move the folder with your campaign save</a>.</p>
<h2>Unequip several librarians at once</h2>
<p>Choose <strong>Unequip this floor</strong> or <strong>Unequip all floors</strong> and confirm the selection. For eligible librarians, this removes attributions, empties editable decks and restores default Key Pages. Your saved formations remain available.</p>
`
  },
  {
    id: "play-receptions",
    title: "Reception list and custom reception storylines",
    html: `
<p>Open <strong>Invitation</strong> in the Library to choose a reception by name. If a mod adds a custom storyline, you can also open its map from a chapter heading.</p>
<h2>Send an invitation from the list</h2>
<ol>
<li>On the regular story map, press <kbd>Tab</kbd> or click the invitation icon near the upper right to open <strong>Reception List</strong>. Press <kbd>Tab</kbd> again to close it.</li>
<li>Use the search box at the top to find part of a reception name, chapter title, mod title or package ID. Search ignores capitalization.</li>
<li>Hover over a danger level icon to see its name and click to filter by that level. The result count reflects both the text and the danger level. Click the same icon again to clear just the danger level, or choose <strong>Reset</strong> to clear both filters.</li>
<li>Expand a chapter or mod name and pick a reception. Each base game chapter groups its entries under Story and General invitations.</li>
<li>Picking a story reception selects it on the map. For a general invitation, the game finds a matching set of books in your inventory and fills the slots. Check the addressee and books before choosing <strong>Send Invitation</strong>.</li>
</ol>
<p>A listed reception may require books you don’t have. If the game can’t fill the slots, check the message for missing books or a problem with the combination.</p>
<p>If a reception is still missing after a reset, check its unlock conditions and the mod that adds it. A mod can <a href="#xml-reception-list">hide a reception from the list</a>, including search results. Follow the mod’s invitation method, such as a map entry or a particular combination of books.</p>
<h2>Follow a custom storyline</h2>
<p>A switch appears beside the chapter heading once you reach the required chapter and meet the mod’s conditions. These can include obtaining a particular book or clearing another reception.</p>
<ol>
<li>Click the switch to open the custom map. Expand a reception icon and select a stage. With <strong>Reception list</strong> enabled, you can also choose unlocked stages that the mod has made visible in the list.</li>
<li>Use the button on the right, usually labeled <strong>Start reception</strong>, to enter preparation. Starting from a custom map costs no invitation books.</li>
<li>Click the chapter switch to return to the regular map. You can also cancel once to close an expanded stage list and again to return.</li>
</ol>
<p>Each storyline tracks its own victories, even when the same reception appears elsewhere. To unlock the next stage, beat the previous one on that map and meet any additional requirements.</p>
`
  },
  {
    id: "play-page-size",
    title: "Combat Page description size",
    html: `
<p>Adjust the space for effects and dice when you open a Combat Page’s details in the Library or hover over it in your hand during battle. The feature starts enabled at the original size, <strong>1.0×</strong>. For long effects, try 1.5× first.</p>
<ol>
<li>Press <kbd>N</kbd> in the Library and select <strong>Combat Page description size</strong> from the extra menu.</li>
<li>Watch the preview as you drag the slider, click <strong>−</strong> or <strong>+</strong>, or press <kbd>←</kbd> or <kbd>→</kbd>. The scale ranges from <strong>1.0× to 2.0×</strong> in steps of 0.1×.</li>
<li>Select <strong>Save</strong> or press <kbd>Enter</kbd>. The new scale takes effect the next time you view a page. You can keep playing without restarting the game.</li>
</ol>
<p>Choose <strong>Cancel</strong> to discard changes. To return to 1.0×, select <strong>Reset to default</strong> and then <strong>Save</strong>. All save slots share this setting. Updating the mod preserves a previously saved scale.</p>
<p>The shop and Page Inscription screens use their own preview sizes. For the explanations beside a page, see <a href="#play-ui">Interface and keyword descriptions</a>.</p>
`
  },
  {
    id: "play-ui",
    title: "Interface and keyword descriptions",
    html: `
<p>Open a Combat Page’s details in the Library or hover over a page in your hand during battle. Keyword descriptions appear beside the page.</p>
<h2>Read a page’s effects</h2>
<ul>
<li><strong>Interface</strong> shows keywords for special page effects added by mods.</li>
<li><strong>Keyword description fix</strong> gathers keywords from the page and its dice, showing each entry once. On inscribed pages, you can also check effects that share a single die.</li>
</ul>
<p>When there are five or more entries, the descriptions form columns of four. Near a screen edge, they can move to the other side of the page or shrink to fit.</p>
<h2>If an explanation is missing</h2>
<p>In the Library, press <kbd>N</kbd>, open <strong>Feature settings</strong>, enable both features above and restart the game. Some entries may still be missing if the mod that adds the effect supplies no description.</p>
`
  },
  {
    id: "play-targets",
    title: "Sub-target selection",
    html: `
<p>After selecting a Mass Attack (Summation or Individual), you can pick secondary Speed dice before choosing your main target. This feature is on by default.</p>
<ol>
<li>Hold <kbd>Shift</kbd> and left-click a Speed die on each secondary target. Arrows show your choices. You can mark one die per unit.</li>
<li>Hold <kbd>Shift</kbd> and left-click another die on the same unit to switch, or the same die again to clear it. Cancelling the page selection clears all marks.</li>
<li>Release <kbd>Shift</kbd> and click the main target’s die. That unit leaves the secondary list. The page still determines which units it hits, and unmarked dice are chosen as usual.</li>
</ol>
<p>With Additional Keywords enabled, you can also use these controls for <a href="#play-keywords">[Group Combat X]</a>. Marking more than X opponents replaces the oldest choice first. Any remaining places fill automatically. After assigning the page, press <kbd>Tab</kbd> to cycle targets.</p>
`
  },
  {
    id: "play-hands",
    title: "Extra hands",
    html: `
<p>During a reception, click the <strong>hexagon above the E.G.O toggle</strong> to see pages stored outside your librarian’s normal hand. The button appears only when the librarian you’re viewing has at least one page in an extra hand.</p>
<h2>Switch hands</h2>
<ol>
<li>Select a librarian and click the hexagon. The number at the bottom right of each icon is the number of pages in that hand. Scroll up or down to see more hands.</li>
<li>Click an icon to open that hand. A gold outline marks the current hand. If its pages don’t all fit on screen, use the ‹ and › arrows to browse them.</li>
<li>To return to your normal hand, open the hexagon and click the same icon again. Switching hands while aiming a page cancels the current targeting selection.</li>
</ol>
<figure><a href="assets/play/ExtendedHands.png"><img src="assets/play/ExtendedHands.png" width="620" height="565" loading="lazy" alt="Hexagonal hand selector with page counts above the E.G.O button."></a><figcaption>Check the number at the bottom right of each icon. All three hands in this example contain one page each.</figcaption></figure>
<h2>Playable and waiting pages</h2>
<p>Assign playable pages to Speed dice as usual. Cancelling an assignment returns the page to its original hand. Each hand has its own rules for playing pages, switching faces with Choice, and using Incineration.</p>
<p>For example, with Additional keywords enabled, a page with [Reminiscence] moves to the Reminiscence hand after use. A 2 on the hand icon means two pages are waiting. The number above each page shows how many Scenes remain until it returns. While waiting, pages cannot be played, flipped or burned.</p>
`
  },
  {
    id: "play-dice",
    title: "Additional dice",
    html: `
<p>Enable Additional dice to use special dice on compatible Combat Pages. In <a href="#play-exploration">Page Exploration Battle</a>, you can find them from Urban Plague onward. Clash against a high roll with a Guaranteed Win die, or use a one-sided attack to keep a Subtractive die’s full roll.</p>
<h2>Identify the included dice</h2>
<p>The table shows the standard colors and effects in Util. Mods may use different colors or animations. Hover over the page to check its <a href="#play-ui">keyword descriptions</a> if you’re unsure.</p>
<table>
<thead><tr><th scope="col">Appearance</th><th scope="col">How it works</th></tr></thead>
<tbody>
<tr><th scope="row">Green Retained die</th><td>Win a clash or land a hit to keep this die after use. It joins the end of its owner’s dice queue the next time they clash or receive a one-sided attack this Scene. Making a one-sided attack keeps it in reserve. You lose it if it’s destroyed or the Scene ends.</td></tr>
<tr><th scope="row">Sparkling gold Guaranteed Win die</th><td>This die wins regardless of the rolls. A Slash roll of 2 beats an ordinary attack die’s 9 and hits with 2. Mass Attacks and clashes between two Guaranteed Win dice follow the usual rules.</td></tr>
<tr><th scope="row">Gray Linked die</th><td>Win or lose, this die passes its abilities to allied Linked dice rolled later this Scene. The original triggers still apply. Identical abilities stack, but rerolling the same die adds no extra copy.</td></tr>
<tr><th scope="row">Purple Subtractive die</th><td>A 7 beats a 4 and hits with the difference, 3. The reduced roll is at least 1. Subtract only once against Block. A one-sided attack keeps the full 7.</td></tr>
<tr><th scope="row">Void die fading from white to gray</th><td>Always rolls 1 on attack or defense, even with Power or roll modifiers. It loses its die abilities and cannot gain new ones, even from passives. Page and unit effects still trigger.</td></tr>
</tbody>
</table>
<p>When an effect changes a die’s type in battle, that die briefly flashes white. For example, if a Slash die with a range of 3–5 becomes a Void die, its last roll stands and its next roll will be 1. The change lasts for the rest of the reception, even if you draw that page again. Other copies of the same page are unaffected.</p>
<h2>Read a red Coin</h2>
<p>A Coin starts from the preceding die’s roll on the same page before buffs or Power modifiers. A missing or negative roll counts as 0. With [Base Power X], the first Coin on the page always starts at X.</p>
<p>Heads applies the printed modifier. Tails adds zero. The Coin’s own Power applies either way. With a previous natural roll of 7 and 3 Strength, a +2 attack Coin rolls 12 on heads or 10 on tails. Changes to minimum and maximum rolls have no effect. Rerolls use the same starting value.</p>
<p>Heads starts at 50%. Each excess Positive Emotion Coin on the user adds 4 percentage points, and each excess Negative subtracts 4, within 10–90%. When a page with at least one flip finishes, count all flips, including rerolls. Gain one Positive Emotion Coin if heads tie or win, or one Negative if tails win.</p>
<figure><a href="assets/play/Coin.png"><img src="assets/play/Coin.png" width="345" height="277" loading="lazy" alt="A Combat Page with red Coins and gold Resonance Coins."></a><figcaption>The signed number beside a Coin applies on heads.</figcaption></figure>
<h2>Resonance and gold Coins</h2>
<p>The two numbers below the Emotion gauge are shared by your side. Both reset at the start of each Scene.</p>
<ul>
<li><strong>Yellow (Resonance)</strong> counts heads this Scene. [Resonance X] checks for at least X heads, including the current flip. Tails can trigger it if you’ve already reached X. A timing such as On Use or On Hit checks the count at that moment.</li>
<li><strong>Red</strong> stores positive modifiers from normal Coin heads. A +3 adds 3. A −1 still adds one to yellow but leaves red unchanged. On heads, a gold Resonance Coin adds its own modifier and spends the entire red total to boost the roll. Tails saves the total for later.</li>
</ul>
`
  },
  {
    id: "play-record",
    title: "Battle recording and screenshots",
    html: `
<p>Battle recording starts disabled. Press <kbd>N</kbd> in the Library, open <strong>Feature settings</strong>, enable <strong>Battle recording</strong> and restart the game.</p>
<h2>Record and save a reception</h2>
<ol>
<li>Choose <strong>Begin Stageplay</strong> in preparation for a regular reception. The blinking <strong>●REC</strong> in the upper right appears only on your game screen. Recording continues across floors and stops when the results open.</li>
<li>On the results screen, choose <strong>Save recording</strong> below the button that ends the reception. Wait for <strong>Saved</strong> before leaving. Leaving without saving discards the recording.</li>
</ol>
<p>Stay on the results screen while the button reads <strong>Preparing recording…</strong>. If you see <strong>Save failed · retry</strong>, press the same button to try again before leaving. You can’t save Abnormality battles or special endings without the button that ends the reception.</p>
<p>The recorder checks the destination drive before starting and every three seconds during recording. It needs at least 100 GB free to start. If free space drops below 100 GB, it stops and discards the current recording. Earlier recordings stay saved.</p>
<h2>Play a recording and save a frame</h2>
<p>Press <kbd>N</kbd> in the Library and open <strong>Recordings</strong>. Select a thumbnail on the left and press <strong>Play</strong> on the right. Drag the playback bar to a scene and use <strong>Next frame</strong> to advance one frame at a time. <strong>Save screenshot</strong> exports the current video frame as a PNG at the recording’s original resolution.</p>
<h2>Files and recording format</h2>
<p>Open your Windows Videos folder and go to <code>B.E.P Fairy Tech Util/Record</code> for MP4 videos and JPEG thumbnails. The <code>Screenshots</code> subfolder holds the PNGs. All save slots share these files. Copy this folder separately when moving your recordings to another PC.</p>
<p>The recorder uses Windows Media Foundation to encode H.264 video at up to 1280×720 and 30 fps. It captures game audio in AAC when the game outputs 44.1 or 48 kHz. Other sample rates produce silent video.</p>
`
  },
  {
    id: "play-animation",
    title: "Dice attack animation editor",
    html: `
<p>Use the included examples to preview attacks and sounds in the game. The editor starts disabled. In the Library, press <kbd>N</kbd>, open <strong>Feature settings</strong> and enable <strong>Dice attack animation editor</strong>. Restart the game, return to the Library, press <kbd>N</kbd> and choose <strong>Dice attack animation editor</strong>.</p>
<p>On Windows, the editor opens in a separate window. The game shows its own character sprites on the Floor of General Works (Keter). Choose <strong>Show editor</strong> in the top right of the game to bring the controls back to the front. To close both views, choose <strong>Close</strong> in the game or × in the editor.</p>
<h2>Create and preview an attack</h2>
<ol>
<li>Start with <strong>New</strong> or choose <strong>Examples</strong> to try Golden Arc, Azure Flurry, Azure Ray, Starfall or Fade comparison. To adapt a base game attack, choose <strong>Vanilla</strong>.</li>
<li>Use the button at the top left to choose <strong>Single target</strong>, <strong>Ranged</strong>, <strong>Mass · Summation</strong> or <strong>Mass · Individual</strong>. Select a step on the left. Adjust its pose, movement and duration under <strong>Motion</strong>. You can add, copy or delete steps. Use <strong>Move up</strong> and <strong>Move down</strong> to reorder them.</li>
<li>On the <strong>Impact</strong> tab, set one hit at the start or end of a step. You can time an effect separately with <strong>Trigger</strong>. Each animation can have up to 64 steps and last up to 60 seconds. For mass attacks, allow up to 4.9 seconds before impact and 14.9 seconds after it.</li>
<li>Use <strong>Image</strong>, <strong>Style</strong>, <strong>Fade</strong> and <strong>Sound</strong> to customize each step. Hold <kbd>Shift</kbd> while pressing + or − to multiply the adjustment by ten.</li>
<li>Use <strong>Play</strong> and <strong>Pause</strong> below the game preview or press <kbd>Space</kbd>. <strong>Stop</strong> returns the characters to their ready stance at the beginning. Drag the time bar, toggle looping or change the speed between 1×, 0.5× and 0.25×.</li>
<li>To resume editing later, choose <strong>Save</strong> and enter a name such as <code>AzureSlash.cs</code>. Use <strong>Open</strong> to reopen an exported <code>.cs</code> file, including one from an earlier version. Keep the original file and images together with their names and contents unchanged. <strong>Export C#</strong> saves a new copy and puts the <a href="#xml-animation">attribute for the attack die</a> on the clipboard.</li>
</ol>
<p>The preview shows one die hitting one target for a melee or ranged attack, or three for a mass attack. It supports basic effects such as <code>Dawn_H</code>. In a reception, special animations and the units’ positions can change how the attack looks and how far the attacker moves.</p>
<h2>Ranged attacks and knockback</h2>
<p>Choose <strong>Examples</strong> → <strong>Ranged　Azure Ray</strong>. In the top right of the game, use <strong>Distance</strong> to preview the shot from 7, 14, 28 or 42 world units away. The defaults are 28 for ranged, 7 for melee and 14 for mass attacks. This affects only the preview. In a reception, the positions of both units determine the distance.</p>
<p>Under <strong>Image</strong>, set <strong>Anchor</strong> to <strong>Attacker → Target</strong> to move the image between them over its lifetime. <strong>Follow actor</strong> tracks a moving target. <strong>Lock at spawn</strong> aims at the target’s initial position. Azure Ray charges for 0.4 seconds, travels for 0.5 seconds and hits at the start of step three.</p>
<p>On the impact step, choose <strong>Game default</strong> or <strong>Fixed distance</strong> under <strong>Impact</strong> → <strong>Knockback</strong>. Set 0 to disable pushback or increase the distance in steps of 0.5 up to 30. Choose <strong>Show recoil</strong> to see the final position. Mass attacks push only targets that take damage. Walls can stop a target early.</p>
<h2>Position an image and add sound</h2>
<p>Each step takes one image, up to 4,096 pixels per side and 8 MiB per file. The entire animation can use up to 32 megapixels and 24 MiB of images. Choose <strong>Images</strong> to reuse an image in another step.</p>
<ul>
<li>Choose <strong>Image</strong> → <strong>Import</strong> for a PNG or JPEG. Anchor it to <strong>Attacker</strong> to show it once or <strong>Target</strong> to show it on each victim. <strong>Follow actor</strong> moves the anchor with the character. <strong>Lock at spawn</strong> keeps the original anchor.</li>
<li>Use <strong>Start</strong> and <strong>End</strong> to set X, Y, size, angle and opacity. One image unit equals 4.5 world units on Keter. Positive X points forward from the attacker and positive Y points up. For a stationary image, lock the attacker or target anchor and match the start and end values.</li>
<li>Under <strong>Style</strong>, red, green and blue multiply the original color. Set all three to 1 to restore it. Each step adds one random offset between <strong>Min offset °</strong> and <strong>Max offset °</strong> to both angles. Set both offsets to 0 for no variation.</li>
<li>Choose <strong>Sound</strong> → <strong>Vanilla sounds</strong> to search 638 effects by name. Check the result with <strong>Listen</strong>. A sound plays once at the start of its step. Set a pitch between 0.1 and 3, with 1 for the original pitch. Equal limits give a fixed pitch. Different limits give a random pitch in that range each time.</li>
</ul>
<h2>Choose how an image disappears</h2>
<p>Choose <strong>Examples</strong> → <strong>Single target　Fade comparison</strong> and press <strong>Play</strong> to see Uniform, Wipe and Particles in sequence. At 0°, the wipe moves from the original image’s top edge to its bottom edge and the particles drift toward the top edge.</p>
<p>Select a step with an image and open <strong>Fade</strong> to preview the image midway through the fade. <strong>Hold (s)</strong> controls when the fade starts. <strong>Fade out (s)</strong> controls how long it takes, up to 5 seconds. A shorter time gives a faster fade. Set it to 0 for an instant cut. Set both times to 0 to display the image for the duration of the step. The <strong>Style</strong> tab shares these two settings.</p>
<ul>
<li><strong>Uniform</strong> fades the entire image evenly. This is the default for new steps and C# files from older versions.</li>
<li><strong>Wipe</strong> erases the image behind a glowing edge in the color you choose.</li>
<li><strong>Particles</strong> releases flecks of light from the edge in the opposite direction to the wipe.</li>
</ul>
<p><strong>In image (°)</strong> follows the original image. Choose 0° for top to bottom, 90° for left to right, 180° for bottom to top or 270° for right to left. Both the wipe and the particles rotate and flip with the image. Transparent pixels show no edge and emit no particles. Under <strong>Edge color</strong>, set each channel from 0 to 1. The defaults are red 1, green 0.7 and blue 0.2.</p>
<p>Particle <strong>Size (%)</strong> ranges from 0.5% to 20% of the image’s longer side and defaults to 2.5%. <strong>Speed (%/s)</strong> ranges from 0 to 500 and defaults to 60. At 100, particles travel at the rate of one image length per second.</p>
<p>Switching to Wipe or Particles with a fade time of 0 sets a fade of up to 0.25 seconds. If the hold and fade times together exceed the step duration, the image can overlap later steps. Allow time for the last image to disappear before the attack ends.</p>
<h2>Try Azure Flurry</h2>
<p>Choose <strong>Examples</strong> → <strong>Single target　Azure Flurry</strong> and press <strong>Play</strong> in the game. Five blue slashes appear on the target at 0.3-second intervals. Each uses a white image tinted with red 0.15, green 0.65 and blue 1. It stays in place for 0.5 seconds, then fades over 0.25 seconds. Each strike adds a random angle from −85° to 85° and plays <code>MotionSound/Sword_Hori</code> at a random pitch from 0.85 to 1.15.</p>
<p>The first four steps last 0.3 seconds each. The last lasts 0.75 seconds, giving 1.95 seconds total. The die hits once, as the fifth strike starts, and pushes the target back 4.5 world units.</p>
<p>To change only the last slash, choose <strong>Fade</strong> → <strong>Particles</strong> on step five. Set <strong>In image (°)</strong> to 90 and play at 0.25×. The wipe moves from the original image’s left edge to its right edge. The particles drift toward its left edge, following the length of the slash at any angle.</p>
<h2>Copy an attack from Vanilla</h2>
<p>With the selector open, type a page name, ID or ActionScript to filter the list. Use the mouse wheel or <kbd>Page Up</kbd> / <kbd>Page Down</kbd> to change pages. For example, search for <code>403002</code> or <code>dawnAction</code> and select the third die (#3) of Flash of Sunup. You can edit its half-second dash without changing the original page or animation.</p>
<p>Imports cover ordinary melee and ranged attacks and 44 special scripts. Search for <code>[Far]</code> to see ranged attacks. For special scripts, the editor imports the attacker’s moves for a maximum roll that wins against a melee opponent.</p>
<p>Search for <code>[FarArea]</code> for Summation or <code>[FarAreaEach]</code> for Individual. The editor keeps the mass attack type, the die’s basic pose and its effect. The starting sequence has a one-second windup and half a second of recovery.</p>
<p>Entries marked <code>[Motion]</code> import the attacker’s basic pose and effect. The preview leaves out special reactions from the target, unique mass attack sequences and actions triggered by conditions in combat.</p>
`
  },
  {
    id: "play-keywords",
    title: "Additional keywords",
    html: `
<p>Look for [Choice] or [Incineration] on pages in your hand before assigning them. By default, if the current face has both, press <kbd>Tab</kbd> to burn the page or <kbd>Shift</kbd>+<kbd>Tab</kbd> to switch faces.</p>
<p>Some mods assign different keys. If the tooltip shows <kbd>A</kbd> or <kbd>Shift</kbd>, select or hover over the page in hand and press that key on its own. If another page is selected, cancel that selection first.</p>
<h2>Default hand and deck controls</h2>
<table>
<thead><tr><th scope="col">Context</th><th scope="col">Controls and results</th></tr></thead>
<tbody>
<tr><th scope="row">Choice</th><td>During page assignment, hover over a page in hand and press <kbd>Tab</kbd> to switch to the next face’s abilities and dice. Cost changes and applied effects carry over.</td></tr>
<tr><th scope="row">Incineration X</th><td>Select or hover over the page in hand and press <kbd>Tab</kbd> to spend X Light, discard the page and trigger its effect. Light reserved for other pages is unavailable. If you cannot pay, the page stays in hand. Playing it normally or discarding it another way won’t trigger Incineration.</td></tr>
<tr><th scope="row">Deck building</th><td>View a page’s details and hold <kbd>Tab</kbd> to preview its alternate face or evolution. If it has both, hold <kbd>Tab</kbd> for Evolution or <kbd>Shift</kbd>+<kbd>Tab</kbd> for Choice.</td></tr>
</tbody>
</table>
<p>A red frame marks a <strong>Banned</strong> page. You can equip one per deck across all titles. Remove it before equipping another. Loading a preset with two or more Banned pages leaves your current deck intact.</p>
<h2>When does a page return?</h2>
<ul>
<li><strong>Reminiscence X</strong> returns the same copy to your hand X Scenes later. Play [Reminiscence 2] in Scene 1 to get it back at the start of Scene 3. The librarian’s status counts waiting pages. With Extra hands enabled, click the hexagon and open Reminiscence to see each countdown.</li>
<li><strong>Evolution X</strong> gives you the evolved page at the start of the next Scene after you play the same copy X times. Each copy tracks uses separately. Discards and cancelled assignments don’t count. Your original deck returns after the reception.</li>
</ul>
<figure><a href="assets/play/Reminiscence.png"><img src="assets/play/Reminiscence.png" width="710" height="396" loading="lazy" alt="A page with Reminiscence 2 and a Japanese tooltip explaining when it returns."></a><figcaption>The number above the page shows the Scenes remaining. Use <a href="#play-hands">Extra hands</a> to inspect waiting pages.</figcaption></figure>
<h2>Engage several opponents with Group Combat</h2>
<p>With <a href="#play-targets">Sub-target selection</a> enabled, hold <kbd>Shift</kbd> and left-click secondary Speed dice before choosing the main target.</p>
<p>[Group Combat X] targets your main opponent and one Speed die on each of up to X others. Select or hover over your librarian’s assigned Speed die and press <kbd>Tab</kbd> to cycle the secondary targets marked by dashed lines. The portrait at the bottom right of each opposing page identifies its owner.</p>
<p>Your librarian rolls each die once before the opponents roll. That result applies to the main target first, then each secondary target. When an opponent runs out of dice, further attacks against them are one-sided.</p>
<h2>Status effects on dice</h2>
<ul>
<li><strong>Instant X</strong> adds one cyan Speed die for the Scene. Assign a page with a current cost of X or less. Two stacks of Instant 1 let you assign a page costing up to 2 to that single extra die.</li>
<li><strong>Poison X</strong> lowers each offensive or defensive die’s minimum by X, down to 1. Each roll deals X damage to the user, then halves Poison, rounding down. With 5 stacks, take 5, 2 and 1 damage before Poison wears off. Speed dice are unaffected. Remaining stacks carry over to the next Scene.</li>
</ul>
`
  }
];
