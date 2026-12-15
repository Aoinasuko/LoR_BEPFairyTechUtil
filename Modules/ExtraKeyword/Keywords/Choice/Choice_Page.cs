using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Choice_Page
    {
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> LiveData =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardXmlInfo>("_xmlData");
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> OriginalData =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardXmlInfo>("_originalXmlData");
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardSelfAbilityBase> HandAbility =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardSelfAbilityBase>("_script");

        // Keep the return path on this physical card. Other copies of a vanilla or
        // third-party destination still behave exactly as their author configured them.
        private sealed class Choice_FlipState
        {
            internal LorId ActiveId;
            internal LorId PreviousId;
            internal bool GeneratedCycle;
            internal readonly Dictionary<LorId, Choice_InactiveFace> Faces = new Dictionary<LorId, Choice_InactiveFace>();
        }

        private sealed class Choice_InactiveFace
        {
            internal DiceCardSelfAbilityBase Ability;
            internal DiceCardXmlInfo Data;
            internal DiceCardXmlInfo Original;
            internal Choice_LoreFace Lore;
        }

        // The decorated hand script and XML can both store per-face battle state.
        // Only the same wearer's same Legacy can resume them.
        private sealed class Choice_LoreFace
        {
            internal BattleUnitModel Owner;
            internal BookXmlInfo Book;
            internal DiceCardXmlInfo Plain, Live;
            internal DiceCardSelfAbilityBase Ability;

            internal bool Matches(Choice_LoreFace current, DiceCardXmlInfo plain)
            {
                if (!ReferenceEquals(Owner, current.Owner) || !ReferenceEquals(Book, current.Book)) return false;
                return ReferenceEquals(plain, Plain) || (plain.id == Plain.id && plain.Spec == Plain.Spec &&
                    plain.DiceBehaviourList == Plain.DiceBehaviourList && plain.Priority == Plain.Priority &&
                    plain.Script == Plain.Script && plain.optionList.SequenceEqual(Plain.optionList));
            }
        }

        private static readonly ConditionalWeakTable<BattleDiceCardModel, Choice_FlipState> FlippedCards =
            new ConditionalWeakTable<BattleDiceCardModel, Choice_FlipState>();

        internal static bool IsChoice(BattleDiceCardModel card)
        {
            return card != null && TryGetOtherFace(card, out _, out _);
        }

        private static bool TryGetOtherFace(BattleDiceCardModel card, out LorId target, out Choice_FlipState state)
        {
            LorId active = card.GetID();
            if (FlippedCards.TryGetValue(card, out state) && state.ActiveId == active)
            {
                if (state.GeneratedCycle && Page_Keywords.TryGetNextGeneratedFace(active, out target)) return true;
                target = state.PreviousId;
                return true;
            }
            state = null;
            return Page_Keywords.TryGetChoiceTarget(active, out target);
        }

        internal static bool TryFlip(BattleDiceCardModel card)
        {
            if (card == null || !BattleFeatureHooks.CanChoose(card) || !TryGetOtherFace(card, out var target, out var state)) return false;

            var id = card.GetID();
            if (id == target) return false;
            var catalog = ItemXmlDataList.instance;
            var activePrint = catalog.GetCardItem(id, true);
            var nextPrint = catalog.GetCardItem(target, true);
            if (activePrint == null || nextPrint == null) return false;

            Choice_InactiveFace saved = null;
            state?.Faces.TryGetValue(target, out saved);
            var current = PageInscription_Effects.LoreOwner(card);
            Choice_LoreFace leaving = null;
            if (current != null)
            {
                leaving = new Choice_LoreFace { Owner = current, Book = current.equipment?.book?.ClassInfo,
                    Live = card.XmlData, Ability = HandAbility(card) };
                PageInscription_Effects.BindLore(card, null);
                leaving.Plain = card.XmlData;
            }
            var resume = leaving;
            try
            {
                SwitchFace(card, id, target, activePrint, nextPrint, state, leaving, saved);
                resume = saved?.Lore;
            }
            finally
            {
                if (leaving != null)
                {
                    var plain = card.XmlData;
                    PageInscription_Effects.BindLore(card, current);
                    if (resume != null && resume.Matches(leaving, plain) &&
                        PageInscription_Effects.SameLoreSource(card.XmlData, resume.Live))
                    {
                        LiveData(card) = resume.Live;
                        HandAbility(card) = resume.Ability;
                    }
                }
            }
            ExtendedHand_CardPiles.NormalizeFlipped(card);
            return true;
        }

        private static void SwitchFace(BattleDiceCardModel card, LorId id, LorId target, DiceCardXmlInfo activePrint,
            DiceCardXmlInfo nextPrint, Choice_FlipState state, Choice_LoreFace lore, Choice_InactiveFace saved)
        {
            var currentData = card.XmlData;
            var original = OriginalData(card);
            bool firstFlip = state == null;
            if (firstFlip)
                state = new Choice_FlipState { GeneratedCycle = Page_Keywords.TryGetNextGeneratedFace(id, out _) };

            // A generated face may consume one of its own scripts or alter its own dice.
            // Retain its actual hand XML, including state attached by its author via a weak table.
            var nextData = state.GeneratedCycle ? saved?.Data ?? CopyPrint(nextPrint)
                                                : WithFace(currentData, activePrint, nextPrint);
            var nextOriginal = state.GeneratedCycle ? saved?.Original
                : original == null ? null : WithFace(original, activePrint, nextPrint);
            int cost = card.CurCost + (nextData.Spec.Cost - card.GetOriginCost());

            var activeAbility = HandAbility(card);
            LiveData(card) = nextData;
            DiceCardSelfAbilityBase nextAbility;
            try
            {
                // Use the game's card-level factory so modded wrappers see the destination XML.
                // A saved null is an already initialized, scriptless face.
                nextAbility = saved == null ? card.CreateDiceCardSelfAbilityScript() : saved.Ability;
            }
            catch
            {
                LiveData(card) = currentData;
                throw;
            }
            OriginalData(card) = nextOriginal;
            HandAbility(card) = nextAbility;
            card.SetCurrentCost(cost);
            if (firstFlip)
            {
                FlippedCards.Remove(card);
                FlippedCards.Add(card, state);
            }
            state.Faces.Remove(target);
            state.Faces[id] = new Choice_InactiveFace { Ability = activeAbility, Data = currentData, Original = original, Lore = lore };
            state.ActiveId = target;
            state.PreviousId = id;
        }

        private static DiceCardXmlInfo CopyPrint(DiceCardXmlInfo nextPrint)
        {
            var next = nextPrint.Copy();
            // Ruina's Copy omits these printed fields even when making a normal hand card.
            next.Keywords = new List<string>(nextPrint.Keywords);
            // A destination with its own Choice binding supplies the correct tooltip (including its key).
            if (!Page_Keywords.TryGetChoiceTarget(next.id, out _) && !next.Keywords.Contains("ChangePageChoice"))
                next.Keywords.Add("ChangePageChoice");
            next.EgoMaxCooltimeValue = nextPrint.EgoMaxCooltimeValue;
            next.MaxNum = nextPrint.MaxNum;
            return next;
        }

        private static DiceCardXmlInfo WithFace(DiceCardXmlInfo live, DiceCardXmlInfo activePrint, DiceCardXmlInfo nextPrint)
        {
            var next = CopyPrint(nextPrint);
            // The Scarecrow's drain sets the copy's XML priority in addition to its current cost.
            next.Priority += live.Priority - activePrint.Priority;

            // A normal playing card shares these with its print. Effects such as Myo's melee
            // conversion replace them with per-card versions, which follow the physical page.
            if (!ReferenceEquals(live.DiceBehaviourList, activePrint.DiceBehaviourList))
                next.DiceBehaviourList = live.DiceBehaviourList;
            if (!ReferenceEquals(live.Spec, activePrint.Spec))
                next.Spec = live.Spec;
            foreach (var option in activePrint.optionList)
            {
                if (!live.optionList.Contains(option)) next.optionList.Remove(option);
            }
            foreach (var option in live.optionList)
            {
                if (!activePrint.optionList.Contains(option) && !next.optionList.Contains(option))
                    next.optionList.Add(option);
            }
            return next;
        }
    }
}
