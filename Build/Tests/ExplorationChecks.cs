using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using BEPFTU.PageExplorationBattle;
using BEPKeywordSet;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

internal static class ExplorationChecks
{
    internal static void Run(string package)
    {
        var directory = Path.Combine(package, "BEPFTU.PageExplorationBattle");
        ExplorationGenerator.Initialize();
        ExplorationFilterChecks.Run();
        var harmony = new Harmony("bep.fairytechutil.exploration.tests");
        try
        {
            // Exercise the real script factories without booting Unity or opening a library.
            var assembly = typeof(ExplorationGenerator).Assembly;
            foreach (var type in assembly.GetTypes().Where(t => t.DeclaringType == typeof(ExplorationScripts) ||
                t.DeclaringType == typeof(ExplorationPassives) || t.DeclaringType == typeof(ExplorationCardCatalog)))
                if (type.IsDefined(typeof(HarmonyPatch), false)) harmony.CreateClassProcessor(type).Patch();
            AccessTools.Method(typeof(AssemblyManager), "LoadTypesFromAssembly")
                .Invoke(Singleton<AssemblyManager>.Instance, new object[] { assembly });
            harmony.CreateClassProcessor(AccessTools.Inner(typeof(Recollection_Runtime), "Patch_OnPlay")).Patch();
            harmony.CreateClassProcessor(AccessTools.Inner(typeof(KeywordSet_Initializer), "Patch_PageTooltips")).Patch();
            harmony.Patch(AccessTools.Method(typeof(UnityEngine.Debug), "LogWarning", new[] { typeof(object) }),
                prefix: new HarmonyMethod(typeof(ExplorationChecks), nameof(ShowWarning)));
            // A headless battle has no story stage for the gift progress checks.
            harmony.Patch(AccessTools.Method(typeof(BattleUnitBufListDetail), "CheckGift"),
                prefix: new HarmonyMethod(typeof(ExplorationChecks), nameof(SkipGift)));
            CheckTables(directory);
            CheckRarityTables(directory);
            CheckKeyPages();
            CheckGeneration();
            CheckRewards();
            CheckBossBattles();
            CheckTransfers();
            CheckInventory(harmony);
            ExplorationFloorChecks.Run(harmony);
            CheckArtwork(harmony);
        }
        finally { harmony.UnpatchSelf(); }
        Console.WriteLine("PASS exploration tables, 750 page and 300 die effects, weights, rarity gates, paired effects, Incineration, Singleton, Recollection, unique effects, 7 danger levels, native Speed passives, equipped ranges, boss cycles, copy limits, budgets, transfers, independent saves, PP and capacities.");
    }

    private static bool ShowWarning(object __0) => throw new InvalidOperationException(__0.ToString());
    private static bool SkipGift() => false;

    private static string requestedArtwork;
    private static UnityEngine.Sprite bundleSprite;

    // Stand in for the Unity asset bundle, leaving the game's Workshop lookup intact.
    private static bool LoadSprite(string name, ref UnityEngine.Sprite __result)
    {
        requestedArtwork = name;
        __result = bundleSprite;
        return false;
    }

    private static void CheckArtwork(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(AssetBundleManagerRemake), nameof(AssetBundleManagerRemake.LoadCardSprite)),
            prefix: new HarmonyMethod(typeof(ExplorationChecks), nameof(LoadSprite)));
        harmony.CreateClassProcessor(AccessTools.Inner(typeof(ExplorationUI), "CardArtwork")).Patch();
        CheckBattleArtwork();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckBattleArtwork()
    {
        var loader = new CustomizingCardArtworkLoader();
        var active = AccessTools.Property(typeof(BEPFTU.Base.ExplorationServices), "Active");
        var random = new Random(576);
        int sequence = 0;
        bundleSprite = (UnityEngine.Sprite)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(UnityEngine.Sprite));
        try
        {
            for (int danger = 1; danger <= 7; danger++)
            foreach (var page in ExplorationGenerator.Create(danger, random, () => ++sequence).Cards)
            {
                var card = BattleDiceCardModel.CreatePlayingCard(page.ToXml());
                foreach (bool exploring in new[] { true, false })
                {
                    active.SetValue(null, exploring);
                    requestedArtwork = null;
                    var sprite = loader.GetSpecificArtworkSprite(card.XmlData.workshopID, card.GetArtworkSrc());
                    Program.Require(ReferenceEquals(sprite, bundleSprite) && !string.IsNullOrEmpty(requestedArtwork) &&
                        requestedArtwork == page.Artwork, "Battle artwork differs from the generated card.");
                }
            }
            requestedArtwork = null;
            loader.GetSpecificArtworkSprite("other.mod", "Iron1");
            loader.GetSpecificArtworkSprite(ExplorationGenerator.PackageId, "");
            loader.GetSpecificArtworkSprite(ExplorationGenerator.PackageId, "../Iron1");
            Program.Require(requestedArtwork == null, "An unrelated artwork lookup reached the exploration fallback.");
        }
        finally
        {
            active.SetValue(null, false);
            bundleSprite = null;
        }
        Console.WriteLine("PASS generated battle artwork in all tiers, transferred pages and Workshop isolation.");
    }

    private static List<DiceCardItemModel> visibleCards;

    // Stand in for a mod that supplies unlimited pages after Util has initialized.
    private static bool SupplyBasicCards(ref List<DiceCardXmlInfo> __result)
    {
        __result = new List<DiceCardXmlInfo> {
            new DiceCardXmlInfo(new LorId(101)), new DiceCardXmlInfo(new LorId("test.supplement", 101))
        };
        foreach (var card in __result) card.optionList.Add(CardOption.Basic);
        return false;
    }

    private static bool CaptureCards(List<DiceCardItemModel> cards)
    {
        visibleCards = cards;
        return false; // Stop before Unity renders the scroll view.
    }

    private static void CheckInventory(Harmony harmony)
    {
        harmony.CreateClassProcessor(AccessTools.Inner(typeof(Isolation), "VisibleCards")).Patch();
        // Mono can inline the basic-page getter when its caller is patched early.
        Program.Require(!harmony.GetPatchedMethods().Contains(AccessTools.Method(typeof(InventoryModel),
            nameof(InventoryModel.GetCardList))), "Exploration patched the shared card inventory.");
        harmony.Patch(AccessTools.Method(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetBasicCardList)),
            prefix: new HarmonyMethod(typeof(ExplorationChecks), nameof(SupplyBasicCards)));
        harmony.Patch(AccessTools.Method(typeof(UI.UIInvenCardListScroll), nameof(UI.UIInvenCardListScroll.SetData)),
            prefix: new HarmonyMethod(typeof(ExplorationChecks), nameof(CaptureCards)) { priority = -200 });
        CheckInventoryVisibility();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckInventoryVisibility()
    {
        var inventory = new InventoryModel();
        inventory.Init();
        var rows = inventory.GetCardList();
        var panel = (UI.UIInvenCardListScroll)System.Runtime.Serialization.FormatterServices
            .GetUninitializedObject(typeof(UI.UIInvenCardListScroll));
        var active = AccessTools.Property(typeof(BEPFTU.Base.ExplorationServices), "Active");
        try
        {
            foreach (bool exploring in new[] { false, true, false })
            {
                active.SetValue(null, exploring);
                visibleCards = null;
                panel.SetData(rows, null);
                Program.Require(rows.Count == 2 && rows.All(c => c.num == 99) &&
                    rows.Any(c => c.GetID() == new LorId("test.supplement", 101)), "Basic inventory changed.");
                Program.Require(exploring ? visibleCards.Single().GetID() == new LorId(101) :
                    ReferenceEquals(rows, visibleCards), "Exploration leaked into the library's battle page list.");
            }
        }
        finally
        {
            active.SetValue(null, false);
            visibleCards = null;
        }
        Console.WriteLine("PASS late mod basic pages and exploration inventory isolation.");
    }

    private static T[] Read<T>(string directory, string file, string root)
    {
        using (var input = File.OpenRead(Path.Combine(directory, file + ".xml")))
            return (T[])new XmlSerializer(typeof(T[]), new XmlRootAttribute(root)).Deserialize(input);
    }

    // Keep the patched game calls out of Run's JIT compilation, which precedes patching.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckTables(string directory)
    {
        var dice = Read<GeneratedDie>(directory, "Dice", "Dice");
        Program.Require(dice.Length == 400 && dice.Select(d => (d.Trait, d.Detail, d.Min, d.Max, d.CoinPower))
            .Distinct().Count() == 400, "Duplicate or missing exploration dice.");
        foreach (var rank in new[] { Rarity.Common, Rarity.Rare, Rarity.Unique })
        {
            var group = dice.Where(d => d.MinRarity == rank).ToArray();
            Program.Require(group.Length == (rank == Rarity.Common ? 200 : 100) &&
                group.Select(d => d.Trait).Distinct().Count() == Enum.GetValues(typeof(DieTrait)).Length,
                "Incorrect dice pool for " + rank);
        }
        var manager = Singleton<AssemblyManager>.Instance;
        var text = Singleton<BattleCardAbilityDescXmlList>.Instance;
        text.Init(new Dictionary<string, LOR_XML.BattleCardAbilityDesc>());
        foreach (bool page in new[] { true, false })
        {
            var effects = Read<ExplorationEffect>(directory, page ? "PageEffects" : "DiceEffects", "Effects");
            int total = page ? 750 : 300;
            Program.Require(effects.Length == total && effects.Select(x => x.Script(page)).Distinct().Count() == total,
                "Duplicate or missing exploration effects.");
            foreach (var effect in effects)
            {
                string key = effect.Script(page);
                Program.Require(page ? manager.CreateInstance_DiceCardSelfAbility(key) != null :
                    manager.CreateInstance_DiceCardAbility(key) != null, "Missing exploration script " + key);
                Program.Require(effect.Text.Length > 0 && text.GetAbilityDesc(key).Single() == effect.Text &&
                    text.GetAbilityKeywords_byScript(key).SequenceEqual(effect.Keywords), "Missing text for " + key);
            }
            Program.Require(effects.Any(x => x.Action == EffectAction.Poison) &&
                effects.Any(x => x.Action == EffectAction.Instant), "Extra keywords are absent.");
            if (page) CheckAdditionalEffects(effects);
        }
        var names = new HashSet<string>();
        for (int i = 1; i <= 50; i++)
        {
            var info = Singleton<PassiveXmlList>.Instance.GetData(new LorId(ExplorationGenerator.PackageId, i));
            Program.Require(info != null && names.Add(info.name) && !string.IsNullOrWhiteSpace(info.desc) &&
                manager.CreateInstance_PassiveAbility(info.script) is PassiveAbility_BEPFTUExplore, "Invalid passive " + i);
        }
        Program.Require(Singleton<PassiveXmlList>.Instance.GetDataAll().Count == 0,
            "Private exploration passives leaked into the campaign.");
    }

    private static void CheckAdditionalEffects(ExplorationEffect[] effects)
    {
        ExplorationBehaviorChecks.Run(effects);
        var conditions = effects.Where(e => e.Condition != EffectCondition.None).ToArray();
        var waits = effects.Where(e => e.Recollection > 0).ToArray();
        var specials = effects.Where(e => e.Special != SpecialAction.None).ToArray();
        var pairs = effects.Where(e => e.Then != EffectAction.None).ToArray();
        var burns = effects.Where(e => e.When == Trigger.Incinerate).ToArray();
        Program.Require(pairs.Length == 200 && pairs.Count(e => e.MinRarity == Rarity.Rare) == 100 &&
            pairs.Count(e => e.MinRarity == Rarity.Unique) == 100 &&
            pairs.Select(e => e.Action < e.Then ? (e.Action, e.Then) : (e.Then, e.Action)).Distinct().Count() == 200 &&
            pairs.Any(e => e.Text == "[使用時] ページを1枚引き、光を1回復") &&
            pairs.Any(e => e.Text == "[戦闘開始] 保護2とシールドを20獲得") &&
            pairs.Any(e => e.Text == "[使用時] 次の幕にパワーと忍耐を1獲得") &&
            pairs.Any(e => e.Keywords.Contains("LimbufOfHermes_ClashPowerUp")), "Missing compound page effects.");
        Program.Require(burns.Length == 100 && burns.Count(e => e.MinRarity == Rarity.Common) == 50 &&
            burns.Count(e => e.MinRarity == Rarity.Rare) == 30 && burns.Count(e => e.MinRarity == Rarity.Unique) == 20 &&
            burns.Average(e => e.Points) < effects.Where(e => e.When != Trigger.Incinerate).Average(e => e.Points) &&
            burns.All(e => e.Text.StartsWith("[焼却 " + e.Incineration + "] ") && e.Keywords.Contains("BEPIncineration")),
            "Incorrect Incineration costs, rarity gates or descriptions.");
        Program.Require(conditions.Length == 50 && waits.Length == 50 && specials.Length == 50 &&
            conditions.Concat(waits).All(e => e.MinRarity == Rarity.Rare) &&
            specials.All(e => e.MinRarity == Rarity.Unique) && specials.Select(e => e.Special).Distinct().Count() == 50 &&
            effects.Count(e => e.MinRarity == Rarity.Common) == 350, "Incorrect rarity or effect totals.");
        Program.Require(effects.Select(e => e.Text).Distinct().Count() == effects.Length, "Repeated effect description.");
        foreach (var e in effects)
        {
            var page = new GeneratedCard { Range = CardRange.Near, Rarity = e.MinRarity };
            Program.Require(e.FitsPage(page, e.Points) && !e.FitsPage(page, e.Points - 1) &&
                e.Points <= ExplorationGenerator.Budget(7, e.MinRarity, 3) - 3,
                "Unreachable exploration page effect: " + e.Text);
        }
        var singleton = conditions.First(e => e.Condition == EffectCondition.Singleton);
        var owner = new BattleUnitModel(1) { faction = Faction.Enemy };
        owner.allyCardDetail.Init(new List<DiceCardXmlInfo>());
        var play = new BattlePlayingCardDataInUnitModel { owner = owner };
        var card = new GeneratedCard { Id = 1, Rarity = Rarity.Rare, Effect = singleton,
            Dice = new[] { new GeneratedDie { Detail = BehaviourDetail.Slash, Min = 1, Max = 3 } } };
        var xml = card.ToXml();
        owner.allyCardDetail.AddCardToHand(BattleDiceCardModel.CreatePlayingCard(xml));
        Program.Require(singleton.Matches(singleton.When, play, null), "Singleton ignored a distinct deck.");
        owner.allyCardDetail.AddCardToDeck(new List<BattleDiceCardModel> { BattleDiceCardModel.CreatePlayingCard(xml) });
        Program.Require(!singleton.Matches(singleton.When, play, null), "Singleton ignored a duplicate in another pile.");

        var inventory = new ExplorationCardCatalog();
        var added = new Dictionary<int, ExplorationEffect>();
        foreach (var effect in conditions.Concat(waits).Concat(specials).Concat(pairs).Concat(burns))
        {
            card.Id++;
            card.Effect = effect;
            card.Rarity = effect.MinRarity;
            added.Add(card.Id, effect);
            inventory.Add(card);
            CampaignCatalog.Register(null, card);
        }
        string catalogFolder = TempCatalog();
        var save = new SaveData();
        CampaignCatalog.Save(save, 1, catalogFolder);
        CampaignCatalog.Reset();
        var print = inventory[added.First(p => p.Value.When == Trigger.Hit && p.Value.Recollection >= 2).Key];
        Program.Require(Page_Keywords.TryGetRecollectionWait(print.id, out int wait) && wait >= 2,
            "Loss of the campaign copy disabled the exploration copy.");
        var burn = inventory[added.First(p => p.Value.When == Trigger.Incinerate).Key].id;
        Program.Require(Page_Keywords.HasIncineration(burn), "Lost the manual burn on the second copy.");
        try { Program.Require(CampaignCatalog.Restore(save, catalogFolder) == null, "Cannot read campaign file."); }
        finally { Directory.Delete(catalogFolder, true); }
        inventory.Clear();
        foreach (var pair in added)
        {
            var loaded = CampaignCatalog.Cards[pair.Key];
            var e = pair.Value;
            bool waiting = Page_Keywords.TryGetRecollectionWait(loaded.id, out int turns);
            bool burning = Page_Keywords.TryGetIncinerationCost(loaded.id, out int cost);
            Program.Require(loaded.ScriptDesc == e.Text && loaded.Script == (burning ? "" : e.Script(true)) &&
                burning == (e.When == Trigger.Incinerate) && (!burning || cost == e.Incineration) && loaded.Rarity == e.MinRarity &&
                waiting == (e.Recollection > 0) && turns == e.Recollection && e.Keywords.Contains("BEPReturnCard") == waiting,
                "Effect changed on campaign transfer and reload: " + e.Text);
        }
        CheckIncineration(added);
        CheckReturnToHand(owner, CampaignCatalog.Cards[print.id.id], wait);
        CampaignCatalog.Reset();
        Program.Require(!Page_Keywords.TryGetRecollectionWait(print.id, out _), "Recollection leaked to another save.");
        Program.Require(!Page_Keywords.HasIncineration(burn), "Incineration leaked to another save.");
    }

    private static void CheckIncineration(Dictionary<int, ExplorationEffect> added)
    {
        var owner = new BattleUnitModel(1) { faction = Faction.Player };
        var ally = new BattleUnitModel(2) { faction = Faction.Player };
        var enemy = new BattleUnitModel(3) { faction = Faction.Enemy };
        foreach (var unit in new[] { owner, ally, enemy }) ExplorationBehaviorChecks.InitializeUnit(unit);
        var units = BattleObjectManager.instance.GetList();
        units.Add(owner);
        units.Add(ally);
        units.Add(enemy);
        var scripts = typeof(Incineration_Ability).Assembly.GetType("BEPKeywordSet.Incineration_Scripts");
        var activate = AccessTools.Method(scripts, "Activate");
        void Burn(EffectAction action, bool all)
        {
            var entry = added.First(p => p.Value.When == Trigger.Incinerate && p.Value.Action == action &&
                p.Value.Amount == 1 && p.Value.All == all);
            var xml = CampaignCatalog.Cards[entry.Key];
            var page = BattleDiceCardModel.CreatePlayingCard(xml);
            var text = Singleton<BattleCardAbilityDescXmlList>.Instance;
            Program.Require(page.CreateDiceCardSelfAbilityScript() == null && Keyword_Utilities.IsIncinerationPage(page) &&
                text.GetAbilityDesc(xml).Contains(entry.Value.Text) && !entry.Value.Keywords.Except(text.GetAbilityKeywords(xml)).Any(),
                "Incineration is a normal play or lost its search description or keyword.");
            activate.Invoke(null, new object[] { owner, page, xml.id });
        }
        try
        {
            Burn(EffectAction.Strength, false);
            Burn(EffectAction.Protection, true);
            Burn(EffectAction.Weak, true);
            Program.Require(owner.bufListDetail.GetReadyBuf(KeywordBuf.Strength)?.stack == 1 &&
                ally.bufListDetail.GetReadyBuf(KeywordBuf.Strength) == null &&
                owner.bufListDetail.GetReadyBuf(KeywordBuf.Protection)?.stack == 1 &&
                ally.bufListDetail.GetReadyBuf(KeywordBuf.Protection)?.stack == 1 &&
                enemy.bufListDetail.GetReadyBuf(KeywordBuf.Protection) == null &&
                enemy.bufListDetail.GetReadyBuf(KeywordBuf.Weak)?.stack == 1 &&
                owner.bufListDetail.GetReadyBuf(KeywordBuf.Weak) == null, "Burn effects targeted the wrong units.");
        }
        finally
        {
            units.Remove(owner);
            units.Remove(ally);
            units.Remove(enemy);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckReturnToHand(BattleUnitModel owner, DiceCardXmlInfo xml, int wait)
    {
        var card = BattleDiceCardModel.CreatePlayingCard(xml);
        card.owner = owner;
        owner.allyCardDetail.AddCardToHand(card);
        var play = new BattlePlayingCardDataInUnitModel { owner = owner, card = card,
            cardAbility = card.CreateDiceCardSelfAbilityScript() };
        play.cardAbility.card = play;
        play.OnUseCard();
        var buff = Recollection_Runtime.Get(owner);
        for (int remaining = wait; remaining > 0; remaining--)
        {
            Program.Require(buff != null && buff.Waiting[card] == remaining && !owner.allyCardDetail.GetAllDeck().Contains(card),
                "Incorrect Recollection countdown or page still in deck.");
            buff.AdvanceWaitingPages();
        }
        Program.Require(owner.allyCardDetail.GetHand().Count(c => c == card) == 1 &&
            !buff.Waiting.ContainsKey(card), "The waiting page did not return exactly once.");
    }

    private static void CheckRarityTables(string directory)
    {
        // Exercise the XML loader and the actual selection paths with only
        // gated candidates, including the case of no available die effects.
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
        try
        {
            File.Copy(Path.Combine(directory, "Dice.xml"), Path.Combine(folder, "Dice.xml"));
            File.WriteAllText(Path.Combine(folder, "PageEffects.xml"),
                "<Effects><Effect When=\"Use\" Action=\"Light\" Amount=\"1\" Points=\"1\" MinRarity=\"Uncommon\" /></Effects>");
            File.WriteAllText(Path.Combine(folder, "DiceEffects.xml"),
                "<Effects><Effect When=\"Hit\" Action=\"Burn\" Amount=\"1\" Points=\"1\" MinRarity=\"Unique\" /></Effects>");
            ExplorationGenerator.Load(folder);
            var random = new Random(163);
            int id = 0;
            var pageRanks = new HashSet<Rarity>();
            var dieRanks = new HashSet<Rarity>();
            for (int i = 0; i < 100; i++)
            foreach (var page in ExplorationGenerator.Create(5, random, () => ++id).Cards)
            {
                if (page.Effect != null) pageRanks.Add(page.Rarity);
                if (page.Dice.Any(d => d.Effect != null)) dieRanks.Add(page.Rarity);
            }
            Program.Require(pageRanks.SetEquals(new[] { Rarity.Uncommon, Rarity.Rare, Rarity.Unique }) &&
                dieRanks.SetEquals(new[] { Rarity.Unique }), "Custom MinRarity was ignored.");

            // Test reachability with the gate open on every page. Low-frequency
            // burns would otherwise need hundreds of thousands of random guests.
            var effects = new System.Xml.XmlDocument();
            effects.Load(Path.Combine(directory, "PageEffects.xml"));
            Program.Require(effects.DocumentElement.GetAttribute("IncinerationChance") == "0.05",
                "Expected the shipped Incineration gate to be 5%.");
            effects.DocumentElement.SetAttribute("IncinerationChance", "1");
            effects.Save(Path.Combine(folder, "PageEffects.xml"));
            File.Copy(Path.Combine(directory, "DiceEffects.xml"), Path.Combine(folder, "DiceEffects.xml"), true);
            ExplorationGenerator.Load(folder);
            CheckReachableRolls();
            CheckWeights(folder);
        }
        finally
        {
            foreach (var file in new[] { "Dice.xml", "PageEffects.xml", "DiceEffects.xml" })
                File.Delete(Path.Combine(folder, file));
            Directory.Delete(folder);
            ExplorationGenerator.Load(directory);
        }
    }

    private static void CheckWeights(string folder)
    {
        File.WriteAllText(Path.Combine(folder, "Dice.xml"), "<Dice>" +
            "<Die Detail='Slash' Trait='Normal' Min='1' Max='3' Points='3' />" +
            "<Die Detail='Hit' Trait='Normal' Min='1' Max='3' Points='3' Weight='3' />" +
            "<Die Detail='Penetrate' Trait='Normal' Min='1' Max='3' Points='1' Weight='0' /></Dice>");
        File.WriteAllText(Path.Combine(folder, "DiceEffects.xml"), "<Effects>" +
            "<Effect When='Hit' Action='Burn' Amount='1' Points='1' Weight='0.5' />" +
            "<Effect When='Hit' Action='Burn' Amount='2' Points='1' />" +
            "<Effect When='Hit' Action='Burn' Amount='3' Points='1' Weight='0' /></Effects>");
        // Normal candidates have a combined weight of four, the same as the
        // two burn candidates. Passing the gate therefore gives a 50% burn roll.
        const string table =
            "<Effect When='Use' Action='Heal' Amount='1' Points='1' />" +
            "<Effect When='Use' Action='Heal' Amount='2' Points='1' Weight='3' />" +
            "<Effect When='Use' Action='Heal' Amount='3' Points='1' Weight='0' />" +
            "<Effect When='Incinerate' Incineration='0' Action='Draw' Amount='1' Points='1' Weight='2' />" +
            "<Effect When='Incinerate' Incineration='1' Action='Draw' Amount='2' Points='1' Weight='2' /></Effects>";
        var file = Path.Combine(folder, "PageEffects.xml");
        foreach (var chance in new[] { "", "0", "1" })
        {
            File.WriteAllText(file, (chance == "" ? "<Effects>" : $"<Effects IncinerationChance='{chance}'>") + table);
            ExplorationGenerator.Load(folder);
            var random = new Random(498);
            int id = 0;
            var rolls = Enumerable.Range(0, 2200).SelectMany(_ =>
                ExplorationGenerator.Create(1, random, () => ++id).Cards).ToArray();
            var dice = rolls.SelectMany(c => c.Dice).ToArray();
            var attacks = dice.Where(d => d.Effect != null).ToArray();
            var effects = rolls.Where(c => c.Effect != null).Select(c => c.Effect).ToArray();
            var regular = effects.Where(e => e.When == Trigger.Use).ToArray();
            double burns = (effects.Length - regular.Length) / (double)effects.Length;
            Program.Require(chance == "0" ? burns == 0 : chance == "1" ? Math.Abs(burns - 0.5) < 0.02 :
                Math.Abs(burns - 0.025) < 0.006, $"Wrong burn fraction {burns:P2} at gate '{chance}'.");
            if (chance == "") Console.WriteLine("PASS default 5% gate with equal weights: {0}/{1} ({2:P2}) burns.",
                effects.Length - regular.Length, effects.Length, burns);
            Program.Require(dice.All(d => d.Detail != BehaviourDetail.Penetrate) &&
                attacks.All(d => d.Effect.Amount != 3) && regular.All(e => e.Amount != 3) &&
                Math.Abs(dice.Average(d => d.Detail == BehaviourDetail.Slash ? 1d : 0) - 0.25) < 0.02 &&
                Math.Abs(attacks.Average(d => d.Effect.Amount == 1 ? 1d : 0) - 1d / 3) < 0.02 &&
                Math.Abs(regular.Average(e => e.Amount == 1 ? 1d : 0) - 0.25) < 0.025, "Invalid candidate weights.");
        }
        foreach (var invalid in new[] { "<Effects IncinerationChance='1.1'>" + table,
            "<Effects>" + table.Replace("Weight='3'", "Weight='-1'"),
            "<Effects>" + table.Replace("Weight='3'", "Weight='NaN'"),
            "<Effects>" + table.Replace("Incineration='0'", "Incineration='-1'"),
            "<Effects>" + table.Replace("Action='Heal'", "Action='Heal' Then='Light'") })
        {
            File.WriteAllText(file, invalid);
            try { ExplorationGenerator.Load(folder); }
            catch (InvalidDataException) { continue; }
            throw new InvalidDataException("Accepted an invalid exploration table: " + invalid);
        }
    }

    private static void CheckKeyPages()
    {
        var data = new ExplorationData { Version = 1 };
        var starter = ExplorationGenerator.Starter(new Random(32), data.NextId);
        Program.Require(starter.SpeedDice == 1 && starter.SpeedPassive == SpeedSkill.None &&
            starter.ToXml().RangeType == EquipRangeType.Melee, "Wrong starting key page.");

        // An older print contains a base speed count but neither of the new attributes.
        var format = new XmlSerializer(typeof(GeneratedBook));
        using (var old = new StringReader("<GeneratedBook SpeedDice='2' Danger='7'><Passive>46</Passive></GeneratedBook>"))
        {
            var legacy = ((GeneratedBook)format.Deserialize(old)).ToXml();
            Program.Require(legacy.speedDiceNumber == 2 && legacy.RangeType == EquipRangeType.Hybrid &&
                legacy.EquipEffect.PassiveList.Single() == new LorId(ExplorationGenerator.PackageId, 46),
                "An old key page gained another Speed effect or lost its Hybrid range.");
        }

        var owner = new BattleUnitModel(1);
        ExplorationBehaviorChecks.InitializeUnit(owner);
        foreach (var skill in new[] { SpeedSkill.Speed, SpeedSkill.Speed2, SpeedSkill.Speed3 })
        foreach (var range in new[] { EquipRangeType.Melee, EquipRangeType.Hybrid, EquipRangeType.Range })
            data.Books.Add(new KeyPage { Page = new GeneratedBook { Id = data.NextId(), Danger = 7,
                SpeedPassive = skill, RangeType = range, Passives = { 1 } } });
        var loaded = ExplorationSave.Decode(ExplorationSave.Encode(data));
        foreach (var saved in loaded.Books)
        {
            var original = data.Books.Single(b => b.Page.Id == saved.Page.Id).Page;
            var book = saved.Page.ToGuestXml();
            var ids = book.EquipEffect.PassiveList;
            Program.Require(book.speedDiceNumber == 1 && book.RangeType == original.RangeType &&
                ids.SequenceEqual(new[] { new LorId(ExplorationGenerator.PackageId, 1), new LorId((int)original.SpeedPassive) }) &&
                ids.SequenceEqual(book.EquipEffect._PassiveList.Select(p => LorId.MakeLorId(p, book.workshopID))),
                "Guest or saved key page lost a passive, its namespace or its range.");
            var type = typeof(PassiveAbilityBase).Assembly.GetType("PassiveAbility_" + ids.Last().id, true);
            var ability = (PassiveAbilityBase)Activator.CreateInstance(type);
            ability.Init(owner);
            owner.emotionDetail.SetEmotionLevel(2);
            int early = ability.SpeedDiceNumAdder();
            owner.emotionDetail.SetEmotionLevel(3);
            Program.Require(early == (original.SpeedPassive == SpeedSkill.Speed2 ? 2 : 1) &&
                ability.SpeedDiceNumAdder() == (original.SpeedPassive == SpeedSkill.Speed ? 1 : 2),
                "Incorrect native Speed bonus for " + original.SpeedPassive);
        }
    }

    private static bool CanEquip(EquipRangeType range, CardRange card) =>
        !(range == EquipRangeType.Melee && card == CardRange.Far || range == EquipRangeType.Range && card == CardRange.Near);

    private static void CheckGeneration()
    {
        var random = new Random(3245);
        int sequence = 0;
        var skills = new HashSet<int>();
        var ids = new HashSet<int>();
        var traits = new HashSet<DieTrait>();
        var limits = new[] { 3, 3, 2, 1 };
        var ranges = new HashSet<(int, CardRange)>();
        var bookRanges = new HashSet<(int, EquipRangeType)>();
        var speedSkills = new HashSet<(int, SpeedSkill)>();
        var counters = new HashSet<int>();
        var special = new HashSet<int>();
        var thresholds = new HashSet<(Rarity, Rarity)>();
        bool singleton = false, conditional = false, recollection = false, unique = false, burn = false, pair = false;
        var initialLight = new HashSet<(int, Rarity, int)>();
        var bonus = new[] { 1m, 1m, 1m, 1m, 1.2m, 1.5m, 2m };
        var sizes = new[] { (1, 3), (2, 3), (3, 4), (3, 5), (3, 5), (3, 5), (3, 5) };
        for (int danger = 1; danger <= 7; danger++)
        for (int test = 0; test < 100; test++)
        {
            Program.Require(ExplorationGenerator.GuestCount(danger) == sizes[danger - 1], "Incorrect guest count range.");
            var enemy = ExplorationGenerator.Create(danger, random, () => ++sequence);
            var battleBook = enemy.Book.ToGuestXml();
            var guest = battleBook.EquipEffect;
            var book = enemy.Book.ToXml();
            var original = book.EquipEffect;
            initialLight.Add((danger, book.Rarity, original.StartPlayPoint));
            Program.Require(guest.Hp == Math.Round(original.Hp * bonus[danger - 1], MidpointRounding.AwayFromZero) &&
                guest.Break == Math.Round(original.Break * bonus[danger - 1], MidpointRounding.AwayFromZero) &&
                original.Hp == enemy.Book.Hp && original.Break == enemy.Book.Break &&
                original.StartPlayPoint == guest.StartPlayPoint && original.MaxPlayPoint == original.StartPlayPoint &&
                (original.StartPlayPoint == 3 || (danger >= 6 && book.Rarity >= Rarity.Rare && original.StartPlayPoint == 4)),
                "Incorrect guest bonus, base stats or initial Light.");
            var speed = enemy.Book.SpeedPassive;
            bookRanges.Add((danger, book.RangeType));
            speedSkills.Add((danger, speed));
            Program.Require(battleBook.RangeType == book.RangeType && book.speedDiceNumber == 1 && battleBook.speedDiceNumber == 1 &&
                guest.PassiveList.SequenceEqual(original.PassiveList) &&
                original.PassiveList.Count(id => id.IsBasic()) == (speed == SpeedSkill.None ? 0 : 1) &&
                (speed == SpeedSkill.None || original.PassiveList.Contains(new LorId((int)speed))) &&
                (danger != 3 || book.Rarity >= Rarity.Rare || speed == SpeedSkill.None),
                "Invalid Speed roll, range or encounter-only passive.");
            Program.Require(ids.Add(book.id.id) &&
                book.Chapter == danger && book.EquipEffect.Hp > 0 &&
                book.EquipEffect.Break > 0 && !string.IsNullOrWhiteSpace(book.Name), "Invalid exploration key page.");
            skills.UnionWith(enemy.Book.Passives);
            Program.Require(enemy.Deck.Count == 9 && enemy.Deck.Distinct().Count() == enemy.Cards.Count,
                "Incomplete exploration deck.");
            foreach (var page in enemy.Cards)
            {
                int copies = enemy.Deck.Count(id => id == page.Id);
                Program.Require(ids.Add(page.Id) && copies > 0 && copies <= limits[(int)page.Rarity],
                    "Invalid exploration deck multiplicity.");
                int expected = 10 + (danger - 1) * 3 + (int)page.Rarity * 2 + page.Cost * 5;
                Program.Require(page.Budget == expected && page.Spent <= expected, "Exploration page exceeds its budget.");
                var xml = page.ToXml();
                if (page.Effect != null)
                {
                    var effect = page.Effect;
                    Program.Require(page.Rarity >= effect.MinRarity, "Page effect below its minimum rarity.");
                    conditional |= effect.Condition != EffectCondition.None;
                    recollection |= effect.Recollection > 0;
                    unique |= effect.Special != SpecialAction.None;
                    burn |= effect.When == Trigger.Incinerate;
                    pair |= effect.Then != EffectAction.None;
                    if (effect.Condition == EffectCondition.Singleton)
                    {
                        singleton = true;
                        Program.Require(enemy.Cards.Count == 9, "Guest Singleton effect cannot activate.");
                    }
                }
                ranges.Add((danger, xml.Spec.Ranged));
                Program.Require(CanEquip(book.RangeType, page.Range) && xml.Spec.Ranged == page.Range &&
                    (page.Effect == null || page.Effect.FitsRange(page.Range)),
                    "Invalid exploration range or page effect.");
                if (page.IsMass)
                    Program.Require(danger >= 5 && page.Rarity >= Rarity.Rare && xml.Spec.affection == CardAffection.Team &&
                        page.Dice.All(d => d.Trait == DieTrait.Normal && d.Attack) &&
                        (page.Range != CardRange.FarArea || page.Dice.Length == 1), "Invalid mass attack.");
                Program.Require(xml.Spec.Cost == page.Cost && xml.DiceBehaviourList.Any(d => d.Type == BehaviourType.Atk),
                    "An exploration page cannot attack.");
                var playing = BattleDiceCardModel.CreatePlayingCard(xml);
                bool ordinary = page.Effect != null && page.Effect.When != Trigger.Incinerate;
                Program.Require((playing.CreateDiceCardSelfAbilityScript() != null) == ordinary &&
                    playing.CreateDiceCardBehaviorList().Sum(x => x.abilityList.Count) == page.Dice.Count(d => d.Effect != null),
                    "A generated effect was lost when constructing a battle page.");
                foreach (var die in page.Dice)
                {
                    traits.Add(die.Trait);
                    thresholds.Add((die.MinRarity, page.Rarity));
                    Program.Require(die.MinRarity <= page.Rarity, "Die below its minimum rarity.");
                    if (die.Trait == DieTrait.Counter) counters.Add(danger);
                    else if (die.Trait != DieTrait.Normal) special.Add(danger);
                    Program.Require(die.Effect == null || (die.Effect.Fits(die) && die.Effect.FitsRange(page.Range) &&
                        page.Rarity >= die.Effect.MinRarity),
                        "Incompatible die effect.");
                }
            }
        }
        Program.Require(singleton && conditional && recollection && unique && burn && pair, "Missing new effects from generated decks.");
        Program.Require(thresholds.Count == 7, "Expected four base, two Rare+ and one Unique-only die pools.");
        Program.Require(skills.SetEquals(Enumerable.Range(1, 50)) &&
            traits.Count == Enum.GetValues(typeof(DieTrait)).Length, "An ability or die trait is unreachable.");
        Program.Require(counters.SetEquals(Enumerable.Range(1, 7)) && special.SetEquals(Enumerable.Range(4, 4)),
            "Incorrect threat levels for counter or special dice.");
        foreach (int tier in new[] { 6, 7 })
        foreach (var rarity in new[] { Rarity.Rare, Rarity.Unique })
            Program.Require(initialLight.Contains((tier, rarity, 3)) && initialLight.Contains((tier, rarity, 4)),
                "Both 3 and 4 Light should be available for high-rarity key pages at threat " + tier);
        for (int i = 1; i <= 7; i++)
        {
            Program.Require(bookRanges.Contains((i, EquipRangeType.Melee)) &&
                bookRanges.Contains((i, EquipRangeType.Hybrid)) == (i >= 3) &&
                bookRanges.Contains((i, EquipRangeType.Range)) == (i >= 3) &&
                speedSkills.Contains((i, SpeedSkill.None)) == (i < 5) &&
                speedSkills.Contains((i, SpeedSkill.Speed)) == (i >= 3) &&
                speedSkills.Contains((i, SpeedSkill.Speed2)) == (i >= 5) &&
                speedSkills.Contains((i, SpeedSkill.Speed3)) == (i >= 5), "Incorrect key page pool for threat " + i);
            Program.Require(ranges.Contains((i, CardRange.Near)) && ranges.Contains((i, CardRange.Far)) == (i >= 3) &&
                ranges.Contains((i, CardRange.FarArea)) == (i >= 5) && ranges.Contains((i, CardRange.FarAreaEach)) == (i >= 5),
                "Incorrect range availability for threat " + i);
        }
    }

    // Sampling checks the intersection of the budget, range, trait, placement
    // and rarity rules. A valid XML row alone does not guarantee it can roll.
    private static void CheckReachableRolls()
    {
        var dice = new HashSet<(DieTrait, BehaviourDetail, int, int, int)>();
        var pages = new HashSet<string>();
        var random = new Random(8302);
        int id = 0;
        for (int i = 0; i < 28000; i++)
        {
            int tier = i % 7 + 1;
            var guest = i % 5 == 0 ? ExplorationGenerator.CreateEncounter(tier, true, random, () => ++id)[0] :
                ExplorationGenerator.Create(tier, random, () => ++id);
            foreach (var page in guest.Cards)
            {
                Program.Require(CanEquip(guest.Book.RangeType, page.Range) && page.Spent <= page.Budget && page.Dice.Any(d => d.Attack) &&
                    (page.Effect == null || page.Effect.MinRarity <= page.Rarity) &&
                    page.Dice.All(d => d.MinRarity <= page.Rarity), "Illegal generated roll.");
                if (page.Effect != null) pages.Add(page.Effect.Script(true));
                foreach (var d in page.Dice) dice.Add((d.Trait, d.Detail, d.Min, d.Max, d.CoinPower));
            }
            if (dice.Count == 400 && pages.Count == 750) return;
        }
        Program.Require(false, $"Only {dice.Count}/400 dice and {pages.Count}/750 effects rolled.");
    }

    private static void CheckBossBattles()
    {
        // Existing saves predate per-tier counters.
        byte[] legacy;
        using (var bytes = new MemoryStream())
        {
            using (var gzip = new System.IO.Compression.GZipStream(bytes, System.IO.Compression.CompressionMode.Compress))
            using (var writer = new StreamWriter(gzip)) writer.Write("<Exploration Version='1' Sequence='42' />");
            legacy = bytes.ToArray();
        }
        var progress = ExplorationSave.Decode(legacy);
        Program.Require(progress.Sequence == 42 && progress.NormalWins.SequenceEqual(new int[7]), "Invalid legacy win counts.");
        var random = new Random(910);
        for (int tier = 1; tier <= 7; tier++)
        {
            var leader = ExplorationGenerator.CreateEncounter(tier, false, random, progress.NextId)[0];
            for (int i = 1; i <= 10; i++)
            {
                Program.Require(!leader.IsBoss && !progress.ConsumeBoss(leader) && !progress.BossReady(tier),
                    "Regular battle consumed a boss or unlocked one too early.");
                Program.Require(progress.RecordVictory(leader) == (i == 10) && progress.Wins(tier) == i,
                    "Boss battle should unlock on the tenth normal victory.");
            }
            if (tier < 7) Program.Require(progress.Wins(tier + 1) == 0, "Boss progress leaked to another tier.");
        }
        progress = ExplorationSave.Decode(ExplorationSave.Encode(progress));
        for (int tier = 1; tier <= 7; tier++)
        {
            Program.Require(progress.BossReady(tier), "Boss readiness was lost on reload or in another tier.");
            var party = ExplorationGenerator.CreateEncounter(tier, true, random, progress.NextId);
            var boss = party[0];
            Program.Require(progress.BossReady(tier) && party.Count == 3 && boss.IsBoss &&
                boss.Book.Rarity == Rarity.Unique && party.Skip(1).All(g => !g.IsBoss),
                "Boss preparation must preserve the pending battle and generate one boss plus two escorts.");
            foreach (var guest in party)
            {
                var info = guest.Book.ToGuestXml(guest.IsBoss).EquipEffect;
                int scale = new[] { 10, 10, 10, 10, 12, 15, 20 }[tier - 1] * (guest.IsBoss ? 2 : 1);
                Program.Require(info.Hp == (guest.Book.Hp * scale + 5) / 10 &&
                    info.Break == (guest.Book.Break * scale + 5) / 10 && guest.Deck.Count == 9,
                    "Wrong boss or escort stats.");
                foreach (var page in guest.Cards)
                {
                    int budget = ExplorationGenerator.Budget(tier, page.Rarity, page.Cost);
                    Program.Require(page.Budget == (guest.IsBoss ? budget * 3 / 2 : budget) && page.Spent <= page.Budget &&
                        page.Dice.All(d => d.MinRarity <= page.Rarity) && (page.Effect == null || page.Effect.MinRarity <= page.Rarity) &&
                        guest.Deck.Count(id => id == page.Id) <= ExplorationGenerator.CopyLimit(page.Rarity),
                        "Invalid boss or escort budget or duplicate count.");
                    Program.Require((tier >= 4 || page.Dice.All(d => d.Trait == DieTrait.Normal || d.Trait == DieTrait.Counter)) &&
                        (tier >= 3 || page.Range == CardRange.Near) && (!page.IsMass || tier >= 5 && page.Rarity >= Rarity.Rare),
                        "Boss pages bypassed danger restrictions.");
                }
            }
            Program.Require(progress.ConsumeBoss(boss) && !progress.ConsumeBoss(boss), "Boss was consumed twice.");
            progress = ExplorationSave.Decode(ExplorationSave.Encode(progress));
            Program.Require(progress.Wins(tier) == 0 && !progress.RecordVictory(boss) && progress.Wins(tier) == 0,
                "Boss victory or loss must leave the counter at zero.");
            progress.Award(party, tier, false, out _, out _);
            var reward = progress.Books.Single(x => x.Page.Id == boss.Book.Id).Page.ToXml().EquipEffect;
            Program.Require(reward.Hp == boss.Book.Hp && reward.Break == boss.Book.Break,
                "Boss battle modifiers leaked onto the reward.");
            for (int i = 1; i <= 10; i++)
            {
                progress.RecordVictory(party[1]);
                Program.Require(progress.BossReady(tier) == (i == 10), "Boss repeat cycle must take ten new wins.");
            }
        }
    }

    private static void CheckTransfers()
    {
        var data = new ExplorationData { Version = 1 };
        var guest = ExplorationGenerator.CreateEncounter(7, true, new Random(117), data.NextId)[0];
        data.Award(new[] { guest }, 7, false, out _, out _);
        var book = data.Books.Single();
        book.Deck.AddRange(guest.Deck);
        var card = data.Cards.First();
        data.Presets.Add(new DeckPreset { Name = "試験", Cards = new List<int> { card.Page.Id } });
        bool blocked = false;
        try { data.AfterTransfer(null, card); }
        catch (InvalidOperationException) { blocked = true; }
        Program.Require(blocked, "An equipped combat page could be transferred.");
        var next = data.AfterTransfer(book, null);
        Program.Require(next.Books.Count == 0 && next.Loose().Values.Sum() == 9 && data.Books.Count == 1 &&
            data.Loose().Values.Sum() == 0, "Key transfer should only release its deck after committing.");
        int count = card.Copies;
        for (int i = 1; i <= count; i++)
        {
            next = next.AfterTransfer(null, next.Cards.Single(c => c.Page.Id == card.Page.Id));
            Program.Require(next.TotalCards == 9 - i && next.Presets[0].Cards.Count == (i < count ? 1 : 0),
                "Partial transfer lost an extra copy or corrupted a preset.");
        }
        Program.Require(data.TotalCards == 9 && data.Presets[0].Cards.Count == 1, "Staged transfer modified the previous save.");

        CampaignCatalog.Reset();
        var undo = CampaignCatalog.Register(null, card.Page);
        undo();
        Program.Require(CampaignCatalog.Empty, "Failed transfer retained a definition.");
        CampaignCatalog.Register(book.Page, null);
        foreach (var row in data.Cards) CampaignCatalog.Register(null, row.Page);
        Program.Require(CampaignCatalog.Register(null, card.Page) == null, "Duplicate campaign definition.");
        CheckCampaignMigration();
        var key = CampaignCatalog.Books[book.Page.Id];
        Program.Require(key.EquipEffect.Hp == book.Page.Hp && key.EquipEffect.Break == book.Page.Break &&
            key.RangeType == book.Page.RangeType && key.speedDiceNumber == 1 &&
            key.EquipEffect.PassiveList.SequenceEqual(book.Page.ToXml().EquipEffect.PassiveList),
            "Transferred key page changed stats, range or passives.");
        foreach (var row in data.Cards)
        {
            var xml = CampaignCatalog.Cards[row.Page.Id];
            Program.Require(xml.Spec.Ranged == row.Page.Range && xml.Spec.Cost == row.Page.Cost &&
                xml.workshopName == row.Page.Name && xml.Script == row.Page.ToXml().Script &&
                xml.DiceBehaviourList.Select(d => d.Script).SequenceEqual(row.Page.Dice.Select(d => d.Effect?.Script(false) ?? "")),
                "Transferred combat page changed on reload.");
        }
        CampaignCatalog.Restore(new SaveData());
        Program.Require(CampaignCatalog.Empty, "Campaign definitions crossed save slots.");
    }

    private static string TempCatalog() =>
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BEP-Campaign-" + Guid.NewGuid().ToString("N"))).FullName;

    private static void CheckCampaignMigration()
    {
        var folder = TempCatalog();
        try
        {
            var old = new SaveData();
            old.AddData("other", new SaveData(13));
            var archive = (SaveData)AccessTools.Field(typeof(CampaignCatalog), "archive").GetValue(null);
            old.AddData(CampaignCatalog.LegacyKey, archive.Copy());
            Program.Require(CampaignCatalog.Restore(old, folder) == null, "Old campaign failed to load.");
            CampaignCatalog.Save(old, 2, folder);
            var token = old.GetString(CampaignCatalog.Key);
            Program.Require(token.StartsWith("1.2.") && old.GetData(CampaignCatalog.LegacyKey) == null &&
                old.GetInt("other") == 13 && old.GetDictionarySelf().Count == 2, "Campaign must save a reference only.");
            string file = Path.Combine(folder, "slot-2", token.Split('.')[2] + ".xml");
            var original = File.ReadAllBytes(file);
            File.WriteAllText(file, "broken");
            Program.Require(CampaignCatalog.Restore(old, folder) == null && !CampaignCatalog.Empty, "Campaign backup failed.");
            File.Delete(Path.ChangeExtension(file, "bak"));
            Program.Require(CampaignCatalog.Restore(old, folder) != null && CampaignCatalog.Empty &&
                CampaignCatalog.Unavailable, "Corrupt campaign must be isolated.");
            var blocked = false;
            try { CampaignCatalog.Register(null, new GeneratedCard { Id = 42 }); }
            catch (InvalidOperationException) { blocked = true; }
            var preserved = new SaveData();
            CampaignCatalog.Save(preserved, 2, folder);
            Program.Require(blocked && preserved.GetString(CampaignCatalog.Key) == token, "Unavailable catalog overwritten.");
            var malformed = new SaveData();
            malformed.AddData(CampaignCatalog.LegacyKey, new SaveData("corrupt"));
            Program.Require(CampaignCatalog.Restore(malformed, folder) != null, "Malformed legacy catalog accepted.");
            CampaignCatalog.Save(malformed, 2, folder);
            Program.Require(malformed.GetString(CampaignCatalog.LegacyKey) == "corrupt", "Lost invalid legacy catalog.");
            File.WriteAllBytes(file, original);
            Program.Require(CampaignCatalog.Restore(preserved, folder) == null, "Recovered campaign did not load.");
        }
        finally { Directory.Delete(folder, true); }
    }

    private static void CheckRewards()
    {
        var random = new Random(51);
        var data = new ExplorationData { Version = 1 };
        var starter = ExplorationGenerator.Starter(random, data.NextId);
        data.Roster.Add(new Librarian { Floor = SephirahType.Keter, Default = new KeyPage { Page = starter } });
        var guests = Enumerable.Range(0, 5).Select(_ => ExplorationGenerator.Create(6, random, data.NextId)).ToList();
        var rates = new[] { 1, 2, 5, 10 };
        int expected = 6 * guests.Sum(g => g.Deck.Sum(id => rates[(int)g.Cards.Single(c => c.Id == id).Rarity]));
        int points = data.Award(guests, 6, true, out int books, out int cards);
        Program.Require(points == expected && books == 0 && cards == 0 && data.Books.Count == 5 && data.TotalCards == 45,
            "Exploration victory must award full decks, including duplicate cards.");
        data.Books[0].Deck.AddRange(guests[0].Deck);
        data.Roster[0].Equipped = data.Books[0].Page.Id;
        data.Presets.Add(new DeckPreset { Name = "探索", Cards = guests[0].Deck.ToList() });
        data.PendingPoints = points;
        var encoded = ExplorationSave.Encode(data);
        var copy = ExplorationSave.Decode(encoded);
        Program.Require(copy.Loose().Values.Sum() == 36 && copy.PendingPoints == expected &&
            copy.Presets.Single().Cards.SequenceEqual(guests[0].Deck) &&
            copy.Cards.Select(c => c.Page.Range).SequenceEqual(data.Cards.Select(c => c.Page.Range)) &&
            copy.Roster[0].Equipped == copy.Books[0].Page.Id && encoded.SequenceEqual(ExplorationSave.Encode(copy)),
            "Exploration load changed the deck, generated definitions, equipment or PP.");

        var full = new ExplorationData { Version = 1 };
        for (int i = 0; i < 999; i++)
            full.Books.Add(new KeyPage { Page = ExplorationGenerator.Starter(random, full.NextId) });
        for (int i = 0; i < 111; i++)
        {
            var guest = ExplorationGenerator.Create(1, random, full.NextId);
            foreach (var group in guest.Deck.GroupBy(id => id))
                full.Cards.Add(new CombatPage { Page = guest.Cards.Single(c => c.Id == group.Key), Copies = group.Count() });
        }
        var last = Enumerable.Range(0, 3).Select(_ => ExplorationGenerator.Create(7, random, full.NextId)).ToList();
        points = full.Award(last, 7, false, out books, out cards);
        full.Validate();
        Program.Require(points == 0 && books == 2 && cards == 26 && full.Books.Count == 1000 && full.TotalCards == 1000,
            "Exploration capacity or shop-disabled rewards are incorrect.");
    }
}
