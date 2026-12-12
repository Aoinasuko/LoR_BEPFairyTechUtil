using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPPageAppend
{
    internal static partial class Effects
    {
        // Keep source XML (including its package and localization ID) through the game's
        // shallow hand copies, deep battle copies and individual die copies.
        private static readonly ConditionalWeakTable<DiceCardXmlInfo, DiceCardXmlInfo[]> Pages =
            new ConditionalWeakTable<DiceCardXmlInfo, DiceCardXmlInfo[]>();
        private static readonly ConditionalWeakTable<DiceBehaviour, SourceDie[]> Dice =
            new ConditionalWeakTable<DiceBehaviour, SourceDie[]>();
        private const string ArtPrefix = "@" + Entry.PackageId + "/";
        private static readonly ConditionalWeakTable<DiceCardXmlInfo, object> ForbiddenPages =
            new ConditionalWeakTable<DiceCardXmlInfo, object>();
        private static readonly object ForbiddenMarker = new object();

        internal static bool IsForbidden(DiceCardXmlInfo page) =>
            page != null && ForbiddenPages.TryGetValue(page, out _);

        internal static void SetForbidden(DiceCardXmlInfo page, bool forbidden)
        {
            ForbiddenPages.Remove(page);
            if (forbidden) ForbiddenPages.Add(page, ForbiddenMarker);
        }

        internal static string AutomaticName(DiceCardXmlInfo page, int id) =>
            L10n.Format("CoreDefaultName", Sources(page)[0].Name, id);

        internal static DiceCardXmlInfo CopyInscription(DiceCardXmlInfo source)
        {
            // The native Copy patches below carry all underlying page and die abilities.
            var copy = source.Copy(true);
            copy.Spec = source.Spec.Copy();
            return copy;
        }

        private class PagePart
        {
            internal DiceCardXmlInfo Page;
            internal int PageSlot;
        }

        private sealed class SourceDie : PagePart
        {
            internal int Index;
            internal DiceBehaviour Die { get { return Page.DiceBehaviourList[Index]; } }
        }

        internal static DiceCardXmlInfo[] Sources(DiceCardXmlInfo page)
        {
            return Pages.TryGetValue(page, out var sources) ? sources : new[] { page };
        }

        private static SourceDie[] Sources(DiceCardXmlInfo page, int index)
        {
            return Dice.TryGetValue(page.DiceBehaviourList[index], out var sources)
                ? sources : new[] { new SourceDie { Page = page, Index = index } };
        }

        internal static DiceCardXmlInfo Compose(DiceCardXmlInfo basePage, DiceCardXmlInfo material,
            LorId resultId, int baseDie, int materialDie, bool effectOnly)
        {
            var attempt = resultId.packageId == Entry.PackageId ? CreationDiagnostic.Current : null;
            attempt?.Stage("compose.sourceDice");
            if (baseDie != -1 || materialDie != -1)
            {
                if (baseDie < 0 || baseDie >= basePage.DiceBehaviourList.Count ||
                    materialDie < 0 || materialDie >= material.DiceBehaviourList.Count)
                    throw new ArgumentOutOfRangeException("baseDie", L10n.Get("CoreDieMissing"));
            }

            var baseSources = Sources(basePage);
            var pages = baseSources.Concat(Sources(material)).ToArray();
            attempt?.Stage("compose.copyBase", typeof(DiceCardXmlInfo), nameof(DiceCardXmlInfo.Copy));
            var result = basePage.Copy();
            result._id = resultId.id;
            result.workshopID = resultId.packageId;
            result._textId = -1;
            var original = pages[0];
            attempt?.Stage("compose.name", typeof(DiceCardXmlInfo), "get_Name");
            result.workshopName = AutomaticName(original, resultId.id);
            result.Artwork = ArtPrefix + original._id.ToString(CultureInfo.InvariantCulture) + "/" + original.workshopID;
            attempt?.Stage("compose.copySpec", typeof(DiceCardSpec), nameof(DiceCardSpec.Copy));
            result.Spec = basePage.Spec.Copy();
            attempt?.Stage("compose.mergePageEffects");
            result.Keywords = basePage.Keywords.Union(material.Keywords).ToList();
            result.EgoMaxCooltimeValue = basePage.EgoMaxCooltimeValue;
            result.MaxNum = basePage.MaxNum;
            result.optionList.Remove(CardOption.Basic);
            if (material.IsExhaustOnUse() && !result.IsExhaustOnUse())
                result.optionList.Add(CardOption.ExhaustOnUse);
            result.Script = pages.Select(p => p.Script).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";

            result.DiceBehaviourList = new List<DiceBehaviour>(basePage.DiceBehaviourList.Count);
            for (int i = 0; i < basePage.DiceBehaviourList.Count; i++)
            {
                attempt?.Stage("compose.dieSources");
                attempt?.Detail("compose.die", i + 1);
                var die = basePage.DiceBehaviourList[i];
                var sources = Sources(basePage, i);
                if (i == baseDie)
                {
                    var donor = Sources(material, materialDie).Select(source => new SourceDie
                    {
                        Page = source.Page, Index = source.Index, PageSlot = baseSources.Length + source.PageSlot
                    }).ToArray();
                    if (effectOnly)
                        sources = sources.Concat(donor).ToArray();
                    else
                    {
                        sources = donor;
                        die = material.DiceBehaviourList[materialDie];
                    }
                }
                attempt?.Stage("compose.copyDie", typeof(DiceBehaviour), nameof(DiceBehaviour.Copy));
                var copy = die.Copy();
                attempt?.Stage("compose.mergeDieEffects");
                copy.Script = sources.Select(s => s.Die.Script).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
                Dice.Remove(copy);
                Dice.Add(copy, sources);
                result.DiceBehaviourList.Add(copy);
            }
            Pages.Remove(result);
            Pages.Add(result, pages);
            SetForbidden(result, resultId.packageId == Entry.PackageId && CompositionStore.RequiresForbiddenMode(basePage, material));
            return result;
        }

        [HarmonyPatch(typeof(DiceCardXmlInfo), nameof(DiceCardXmlInfo.Copy))]
        private static class CopyCard
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(DiceCardXmlInfo __instance, bool deepCopy, DiceCardXmlInfo __result)
            {
                if (Pages.TryGetValue(__instance, out var sources))
                {
                    // CustomRarityUtil keeps the rarity wrapper, but its Copy prefix always
                    // returns a shallow dice list, even for battle copies requested as deep.
                    if (deepCopy && ReferenceEquals(__result.DiceBehaviourList, __instance.DiceBehaviourList))
                        __result.DiceBehaviourList = __instance.DiceBehaviourList.Select(die => die.Copy()).ToList();
                    Pages.Add(__result, sources);
                    if (IsForbidden(__instance)) SetForbidden(__result, true);
                    if (BeforeLore.TryGetValue(__instance, out var original)) BeforeLore.Add(__result, original);
                    CopyConsumedAbilities(__instance, __result);
                    __result.Keywords = new List<string>(__instance.Keywords);
                    __result.EgoMaxCooltimeValue = __instance.EgoMaxCooltimeValue;
                    __result.MaxNum = __instance.MaxNum;
                }
            }
        }

        [HarmonyPatch(typeof(DiceBehaviour), nameof(DiceBehaviour.Copy))]
        private static class CopyDie
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(DiceBehaviour __instance, DiceBehaviour __result)
            {
                if (Dice.TryGetValue(__instance, out var sources))
                    Dice.Add(__result, sources);
            }
        }

        [HarmonyPatch(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.CreateDiceCardSelfAbilityScript))]
        private static class CreatePageEffects
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceCardModel __instance, ref DiceCardSelfAbilityBase __result)
            {
                var xml = __instance.XmlData;
                if (!Pages.TryGetValue(xml, out var sources)) return;
                int primary = FirstLiveScript(xml, sources);
                if (primary < 0 || xml.Script != sources[primary].Script) return;
                var children = new DiceCardSelfAbilityBase[sources.Length];
                int count = 0;
                int lastSlot = -1;
                DiceCardSelfAbilityBase last = null;
                for (int i = primary; i < sources.Length; i++)
                {
                    string script = sources[i].Script;
                    if (string.IsNullOrEmpty(script) || IsConsumed(xml, i)) continue;
                    var child = i == primary ? __result : Singleton<AssemblyManager>.Instance.CreateInstance_DiceCardSelfAbility(script);
                    if (child == null) continue;
                    children[i] = last = child;
                    lastSlot = i;
                    TrackRange(child, sources[i], xml);
                    count++;
                }
                __result = count > 1 || (last != null && (NeedsRangeAdapter(last) || last is DiceCardSelfAbility_bremenCard))
                    ? new CombinedPageAbility(children) : last;
                if (last != null && __result == last)
                    SinglePageSources.Add(last, new PagePart { Page = sources[lastSlot], PageSlot = lastSlot });
            }
        }

        [HarmonyPatch(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.CreateDiceCardBehaviorList))]
        private static class CreateDieEffects
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceCardModel __instance, List<BattleDiceBehavior> __result)
            {
                foreach (var rolledDie in __result)
                {
                    var xml = rolledDie.behaviourInCard;
                    if (xml == null || !Dice.TryGetValue(xml, out var sources)) continue;
                    var primary = sources.FirstOrDefault(s => !string.IsNullOrEmpty(s.Die.Script));
                    if (primary == null || xml.Script != primary.Die.Script) continue;
                    foreach (var source in sources)
                    {
                        string script = source.Die.Script;
                        if (string.IsNullOrEmpty(script)) continue;
                        var ability = source == primary ? rolledDie.abilityList.FirstOrDefault() :
                            Singleton<AssemblyManager>.Instance.CreateInstance_DiceCardAbility(script);
                        if (ability == null) continue;
                        if (source != primary) rolledDie.AddAbility(ability);
                        DieAbilitySources.Add(ability, source);
                        TrackDieRange(rolledDie, ability, source.Page, __instance.XmlData);
                    }
                }
            }
        }

        // Optional keyword mods can omit text for mechanics that only belong to the
        // physical source card, while retaining other mods' translations of its effects.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string LoreSourceText(DiceCardXmlInfo source, string printed) => printed;

        private static List<string> DescribePages(BattleCardAbilityDescXmlList descriptions, DiceCardXmlInfo card,
            DiceCardXmlInfo[] sources, bool allLore = false)
        {
            int firstLore = allLore ? 0 : BeforeLore.TryGetValue(card, out var original) ? Sources(original).Length : sources.Length;
            return DescribeSources(descriptions, card, sources, firstLore);
        }

        private static List<string> DescribeSources(BattleCardAbilityDescXmlList descriptions, DiceCardXmlInfo card,
            DiceCardXmlInfo[] sources, int firstLore)
        {
            var lines = new List<string>();
            for (int i = 0; i < sources.Length; i++)
            {
                if (IsConsumed(card, i)) continue;
                var source = sources[i];
                string text = Singleton<BattleCardDescXmlList>.Instance.GetAbilityDesc(source.id);
                if (i >= firstLore)
                {
                    if (string.IsNullOrEmpty(text)) text = string.Join("\n", descriptions.GetAbilityDesc(source.Script ?? ""));
                    text = LoreSourceText(source, text);
                    if (!string.IsNullOrEmpty(text)) lines.Add(text);
                }
                else if (!string.IsNullOrEmpty(text)) lines.Add(text);
                else lines.AddRange(descriptions.GetAbilityDesc(source.Script ?? ""));
            }
            return lines;
        }

        // The battle hand asks for text by catalog ID first, although two physical copies
        // of Chorus can have different abilities remaining this battle.
        [ThreadStatic] private static DiceCardXmlInfo handDescription;

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard))]
        private static class HandDescription
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleDiceCardModel cardModel, out DiceCardXmlInfo __state)
            {
                __state = handDescription;
                handDescription = cardModel?.XmlData;
            }

            [HarmonyPriority(Priority.Last)]
            private static void Finalizer(DiceCardXmlInfo __state) => handDescription = __state;
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class EquippedPageDescription
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(LorId cardID, ref string __result)
            {
                var page = handDescription != null && handDescription.id == cardID ? handDescription : null;
                if (!PageInscriptionApi.IsInscribed(cardID) && !HasLore(page)) return;
                if (page == null) page = ItemXmlDataList.instance.GetCardItem(cardID, true);
                if (page != null && Pages.TryGetValue(page, out _))
                    __result = PageEffectText(page);
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class PageDescription
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleCardAbilityDescXmlList __instance, DiceCardXmlInfo card, ref List<string> __result)
            {
                if (!Pages.TryGetValue(card, out var sources)) return;
                __result = DescribePages(__instance, card, sources);
                string defaults = __instance.GetDefaultAbilityDescString(card);
                if (!string.IsNullOrEmpty(defaults)) __result.Insert(0, defaults);
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceBehaviour))]
        private static class DieDescription
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleCardAbilityDescXmlList __instance, DiceBehaviour behaviour, ref string __result)
            {
                if (!Dice.TryGetValue(behaviour, out var sources)) return;
                __result = string.Join("\n", sources.Select(s =>
                {
                    string text = __instance.GetAbilityDesc(s.Die);
                    return string.IsNullOrEmpty(text)
                        ? Singleton<BattleCardDescXmlList>.Instance.GetBehaviourDesc(s.Page.id, s.Index) : text;
                }).Where(s => !string.IsNullOrEmpty(s)));
            }
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetBehaviourDesc))]
        private static class FocusDieDescription
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(LorId cardID, int behaviourIdx, ref string __result)
            {
                if (!PageInscriptionApi.IsInscribed(cardID)) return;
                var card = ItemXmlDataList.instance.GetCardItem(cardID, true);
                if (card != null && behaviourIdx >= 0 && behaviourIdx < card.DiceBehaviourList.Count)
                    __result = Singleton<BattleCardAbilityDescXmlList>.Instance.GetAbilityDesc(card.DiceBehaviourList[behaviourIdx]);
            }
        }

        internal static List<string> GetInscribedKeywords(DiceCardXmlInfo card, List<DiceBehaviour> dice)
        {
            if (card == null || !Pages.TryGetValue(card, out _)) return null;
            // The ordinary keyword pipeline supplies ExtraDice tooltips for
            // copied traits. PageKeywords below adds every inscription source.
            if (BEPKeywordSet.BattleFeatureHooks.Dice != null && (dice == null || ReferenceEquals(dice, card.DiceBehaviourList)))
                return Singleton<BattleCardAbilityDescXmlList>.Instance.GetAbilityKeywords(card);
            return SourceKeywords(card, dice ?? card.DiceBehaviourList);
        }

        private static List<string> SourceKeywords(DiceCardXmlInfo card, List<DiceBehaviour> dice)
        {
            if (!Pages.TryGetValue(card, out var pages)) return null;
            var keywords = new List<string>(card.Keywords);
            var range = card.Spec.Ranged;
            if (range == CardRange.FarArea || range == CardRange.FarAreaEach)
            {
                keywords.Add("AreaCard_Keyword");
                keywords.Add(range == CardRange.FarArea ? "AreaDiceAll_Keyword" : "AreaDiceEach_Keyword");
            }
            if (range == CardRange.Instance) keywords.Add("Instant_Keyword");
            if (card.IsExhaustOnUse()) keywords.Add("ExhaustOnUse_Keyword");
            var factory = Singleton<AssemblyManager>.Instance;
            foreach (var script in PageKeywordScripts(card, pages))
            {
                var ability = factory.CreateInstance_DiceCardSelfAbility(script);
                if (ability != null) keywords.AddRange(ability.Keywords);
            }
            foreach (var die in dice)
            {
                var scripts = Dice.TryGetValue(die, out var sources)
                    ? sources.Select(s => s.Die.Script).Where(s => !string.IsNullOrEmpty(s)).ToArray()
                    : Array.Empty<string>();
                if (scripts.Length == 0 || die.Script != scripts[0]) scripts = new[] { die.Script };
                foreach (var script in scripts)
                {
                    if (string.IsNullOrEmpty(script)) continue;
                    var ability = factory.CreateInstance_DiceCardAbility(script);
                    if (ability != null) keywords.AddRange(ability.Keywords);
                }
            }
            return keywords.Distinct().ToList();
        }

        private static IEnumerable<string> PageKeywordScripts(DiceCardXmlInfo card, DiceCardXmlInfo[] pages)
        {
            var first = FirstLiveScript(card, pages);
            if (first < 0 || card.Script != pages[first].Script)
            {
                if (!string.IsNullOrEmpty(card.Script)) yield return card.Script;
                yield break;
            }
            for (int i = first; i < pages.Length; i++)
                if (!IsConsumed(card, i) && !string.IsNullOrEmpty(pages[i].Script))
                    yield return pages[i].Script;
        }

        // Smoke Mastery and both inventory filters ask for the keywords of the whole page.
        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityKeywords))]
        private static class PageKeywords
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(DiceCardXmlInfo card, ref List<string> __result)
            {
                var keywords = SourceKeywords(card, card.DiceBehaviourList);
                if (keywords != null) __result = __result.Union(keywords).ToList();
            }
        }

        // Show both sources in the game's own keyword slots. The stock widget only
        // checks the per-source index when filling the slots, which can overflow for a combined card.
        [HarmonyPatch(typeof(KeywordListUI), nameof(KeywordListUI.Init))]
        private static class KeywordPanel
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(KeywordListUI __instance, DiceCardXmlInfo cardInfo,
                List<DiceBehaviour> behaviourList, bool ___isBattleHandUI)
            {
                var keywords = GetInscribedKeywords(cardInfo, behaviourList);
                if (keywords == null) return true;
                var slots = __instance.keywordList;
                var text = Singleton<BattleEffectTextsXmlList>.Instance;
                int count = 0;
                foreach (string keyword in keywords)
                {
                    if (count >= slots.Length) break;
                    string title = text.GetEffectTextName(keyword);
                    if (!string.IsNullOrEmpty(title)) slots[count++].Init(title, text.GetEffectTextDesc(keyword));
                }
                for (int i = count; i < slots.Length; i++) slots[i].gameObject.SetActive(false);
                if (___isBattleHandUI)
                {
                    var pos = __instance.transform.localPosition;
                    pos.y = count >= 4 ? 380f : 0f;
                    __instance.transform.localPosition = pos;
                }
                return false;
            }
        }

        // Route both the library thumbnail and the battle HUD to the original artwork
        // package. Workshop mods may use identical filenames for different sprites.
        private static bool ResolveArt(string name, ref Sprite sprite)
        {
            if (name == null || !name.StartsWith(ArtPrefix, StringComparison.Ordinal)) return true;
            int end = name.IndexOf('/', ArtPrefix.Length);
            if (end < 0 || !int.TryParse(name.Substring(ArtPrefix.Length, end - ArtPrefix.Length), out int pageId))
                return true;
            var id = new LorId(name.Substring(end + 1), pageId);
            var page = ItemXmlDataList.instance.GetCardItem(id, true);
            if (page == null) return false;
            if (id.IsWorkshop())
                sprite = Singleton<CustomizingCardArtworkLoader>.Instance.GetSpecificArtworkSprite(id.packageId, page.Artwork);
            if (sprite == null)
                sprite = Singleton<AssetBundleManagerRemake>.Instance.LoadCardSprite(page.Artwork);
            return false;
        }

        [HarmonyPatch(typeof(CustomizingCardArtworkLoader), nameof(CustomizingCardArtworkLoader.GetSpecificArtworkSprite))]
        private static class WorkshopArtwork
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(string id, string name, ref Sprite __result)
            {
                return !PageInscriptionApi.IsInscribedPackage(id) || ResolveArt(name, ref __result);
            }
        }

        [HarmonyPatch(typeof(AssetBundleManagerRemake), nameof(AssetBundleManagerRemake.LoadCardSprite))]
        private static class BundleArtwork
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(string name, ref Sprite __result) { return ResolveArt(name, ref __result); }
        }
    }
}
