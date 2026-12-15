using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    public enum ExtraDieType { Normal, Retained, Linked, Guaranteed, Subtractive, Coin, Void }

    public static partial class DiceUtilities
    {
        public static bool IsVoidDie(BattleDiceBehavior die) => Void_Die.IsVoid(die?.behaviourInCard);

        /// <summary>Replace the type of one printed die (zero-based) or all dice (-1) on this card for the reception.</summary>
        public static bool TryChangeDieType(BattlePlayingCardDataInUnitModel page, int diceIndex, ExtraDieType type,
            int coinPower = 0, bool resonance = false) =>
            DieChange.Apply(page, diceIndex, type, coinPower, resonance);
    }

    internal static class DieChange
    {
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> Original =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardXmlInfo>("_originalXmlData");
        private static readonly ConditionalWeakTable<BattleDiceBehavior, DiceBehaviour> NextRoll =
            new ConditionalWeakTable<BattleDiceBehavior, DiceBehaviour>();

        internal static DiceBehaviour Replace(DiceBehaviour source, DieDefinition definition, int power)
        {
            var die = source.Copy();
            DieDefinitions.Clear(die);
            if (definition != null) DieDefinitions.Bind(die, definition, power);
            return die;
        }

        private static void SetLive(BattleDiceBehavior die, DiceBehaviour next)
        {
            bool restore = DiceUtilities.IsVoidDie(die) && !Void_Die.IsVoid(next);
            die.behaviourInCard = next;
            if (Void_Die.IsVoid(next)) BEPExtraDice_Void.ClearAbilities(die);
            else if (restore && !string.IsNullOrEmpty(next.Script))
            {
                var ability = Singleton<AssemblyManager>.Instance.CreateInstance_DiceCardAbility(next.Script);
                if (ability != null) die.AddAbility(ability);
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.BeforeRollDice))]
        private static class Patch_ReusedDie
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleDiceBehavior __instance)
            {
                if (!NextRoll.TryGetValue(__instance, out var next)) return;
                NextRoll.Remove(__instance);
                SetLive(__instance, next);
            }
        }

        internal static bool Apply(BattlePlayingCardDataInUnitModel page, int index, ExtraDieType type,
            int power = 0, bool resonance = false, BattleCardTotalResult hit = null)
        {
            var model = page?.card;
            var printed = model?.GetBehaviourList();
            if (printed == null || page.isDestroyed || page.isKeepedCard || printed.Count == 0 ||
                index < -1 || index >= printed.Count || (uint)type > (uint)ExtraDieType.Void ||
                (resonance && type != ExtraDieType.Coin)) return false;

            var definition = type == ExtraDieType.Normal ? null :
                DieDefinitions.Catalog.Find(resonance ? "BEPResonanceCoin" : "BEP" + type);
            if (type != ExtraDieType.Normal && definition == null) return false;
            var before = new List<DiceBehaviour>(printed);
            var after = new List<DiceBehaviour>(printed);
            bool changed = false;
            for (int i = 0; i < printed.Count; ++i)
            {
                if (index >= 0 && i != index) continue;
                var die = printed[i];
                if (die == null || (definition != null && !definition.Accepts(die))) return false;
                before[i] = Coin_PageOverrides.EffectiveDie(page, i, die);
                if (definition?.Effect is BEPExtraDice_Void && DieDefinitions.Find<BEPExtraDice_Void>(die)?.Definition == definition) continue;
                after[i] = Replace(die, definition, power);
                changed = true;
            }
            if (!changed) return true;

            // A card starts with a shallow XML copy. Replace the list, never edit
            // the catalog's dice or a sibling card with the same LorId.
            var action = hit == null && page.currentBehavior?.isUsed == true && Coin_Scene.IsLivePage(page)
                ? page.owner.battleCardResultLog : null;
            if (hit != null || action != null) DieChange_Presentation.Defer(page, index, before);
            DieChange_Deck.Remember(model, index, definition, power);
            model.XmlData.DiceBehaviourList = after;
            var original = Original(model);
            if (original != null && original != model.XmlData)
            {
                // CopySelf/ResetToOriginalData can temporarily swap in a modified page.
                var reset = new List<DiceBehaviour>(original.DiceBehaviourList);
                for (int i = 0; i < reset.Count; i++)
                    if ((index == -1 || i == index) && reset[i] != null)
                        reset[i] = Replace(reset[i], definition, power);
                original.DiceBehaviourList = reset;
            }

            var live = page.GetDiceBehaviorList();
            Coin_PageOverrides.ClearConversions(page, index, live);
            foreach (var die in live)
            {
                if (die?.behaviourInCard == null || (index >= 0 && die.Index != index)) continue;
                var next = Replace(die.behaviourInCard, definition, power);
                NextRoll.Remove(die);
                if (die.isUsed && die == page.currentBehavior)
                {
                    // EndAction still needs the face and result of the completed roll.
                    if (Void_Die.IsVoid(next)) BEPExtraDice_Void.ClearAbilities(die);
                    NextRoll.Add(die, next);
                }
                else SetLive(die, next);
            }

            if (hit != null) hit.SetSucceedAtkEvent(() => DieChange_Presentation.Play(page, index, after));
            else if (action != null) action.SetAfterActionEvent(() => DieChange_Presentation.Play(page, index, after));
            else DieChange_Presentation.Play(page, index, after);
            return true;
        }
    }
}
