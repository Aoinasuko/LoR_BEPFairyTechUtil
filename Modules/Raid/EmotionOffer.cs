using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace BEPRaidBattle
{
    // The main floor owns the battle team and its credit. Each earned reward keeps the two
    // original draws until the last pick, including while a librarian is being targeted.
    internal sealed class EmotionOffer<T> where T : class
    {
        private static readonly ConditionalWeakTable<StageLibraryFloorModel, EmotionOffer<T>> pairs =
            new ConditionalWeakTable<StageLibraryFloorModel, EmotionOffer<T>>();

        internal readonly StageLibraryFloorModel Owner;
        internal readonly List<T> Main;
        internal readonly List<T> Sub;
        internal readonly bool PerFloor;
        internal bool ShowingSub { get; private set; }
        internal List<T> Current => ShowingSub ? Sub : Main;
        internal bool HasBoth => Main.Count > 0 && Sub.Count > 0;

        private readonly int earnedLevel;
        private bool claimed;
        private bool awaitingSub;
        private T acceptedCard;

        private EmotionOffer(StageLibraryFloorModel owner, bool perFloor, int level, List<T> main, List<T> sub)
        {
            Owner = owner;
            PerFloor = perFloor;
            earnedLevel = level;
            Main = main;
            Sub = sub;
            ShowingSub = main.Count == 0;
        }

        internal static EmotionOffer<T> Open(StageLibraryFloorModel floor, bool perFloor, int level,
            Func<List<T>> drawMain, Func<List<T>> drawSub)
        {
            if (perFloor && pairs.TryGetValue(floor, out var previous) && previous.earnedLevel == level)
            {
                if (previous.awaitingSub)
                {
                    previous.ShowingSub = true;
                    previous.claimed = false;
                    previous.acceptedCard = null;
                    previous.awaitingSub = false;
                }
                return previous;
            }

            var offer = new EmotionOffer<T>(floor, perFloor, level, drawMain(), drawSub());
            if (perFloor)
            {
                pairs.Remove(floor);
                pairs.Add(floor, offer);
            }
            return offer;
        }

        internal bool CanPick(T card) => !claimed && Current.Contains(card);
        internal bool Accepted(T card) => acceptedCard != null && ReferenceEquals(acceptedCard, card);

        internal bool Claim(T card)
        {
            if (!CanPick(card)) return false;
            claimed = true;
            return true;
        }

        // Returns the change to the amount spent: refund the first debit, charge the last once.
        // A prefix from another mod can handle (or cancel) the native grant. Inspect the actual
        // history and credit before advancing. A canceled grant leaves the same candidates available.
        internal int Finish(T card, bool charged, bool received)
        {
            if (!charged && !received)
            {
                claimed = false;
                return 0;
            }
            acceptedCard = card;
            awaitingSub = !ShowingSub && Sub.Count > 0;
            if (awaitingSub) return charged ? -1 : 0;
            return charged ? 0 : 1;
        }
    }

    // Route only the native UI's grants. Direct model calls from another mod must retain
    // their own point accounting, even while this stage has a pending/completed pair.
    [HarmonyPatch]
    internal static class EmotionPickerGrant
    {
        private static readonly AccessTools.FieldRef<StageLibraryFloorModel, List<EmotionCardXmlInfo>> pickedAbnormalities =
            AccessTools.FieldRefAccess<StageLibraryFloorModel, List<EmotionCardXmlInfo>>("_selectedList");
        private static readonly AccessTools.FieldRef<StageLibraryFloorModel, List<EmotionEgoXmlInfo>> pickedEgos =
            AccessTools.FieldRefAccess<StageLibraryFloorModel, List<EmotionEgoXmlInfo>>("_selectedEgoList");

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(LevelUpUI), nameof(LevelUpUI.OnSelectPassive));
            yield return AccessTools.Method(typeof(LevelUpUI), nameof(LevelUpUI.OnClickTargetUnit));
            yield return AccessTools.Method(typeof(LevelUpUI), nameof(LevelUpUI.OnSelectEgo));
            yield return AccessTools.Method(typeof(LevelUpUI), nameof(LevelUpUI.OnSelectEgoCard));
        }

        private static void PickAbnormality(StageLibraryFloorModel floor, EmotionCardXmlInfo card, BattleUnitModel target)
        {
            var offer = EmotionSwitchView.CurrentPair<EmotionCardXmlInfo>();
            if (offer == null || offer.Owner != floor)
            {
                floor.OnPickPassiveCard(card, target);
                return;
            }
            if (card == null || (card.TargetType == EmotionTargetType.SelectOne && target == null) || !offer.Claim(card)) return;
            var picked = pickedAbnormalities(floor);
            int previousCount = picked.Count;
            int previousLevel = floor.team.currentSelectEmotionLevel;
            try { floor.OnPickPassiveCard(card, target); }
            finally
            {
                bool charged = floor.team.currentSelectEmotionLevel > previousLevel;
                bool received = picked.Count > previousCount && picked.Contains(card);
                floor.team.currentSelectEmotionLevel += offer.Finish(card, charged, received);
            }
        }

        private static void PickEgo(StageLibraryFloorModel floor, EmotionEgoXmlInfo card)
        {
            var offer = EmotionSwitchView.CurrentPair<EmotionEgoXmlInfo>();
            if (offer == null || offer.Owner != floor)
            {
                floor.OnPickEgoCard(card);
                return;
            }
            int previousPoints = floor.team.egoSelectionPoint;
            if (previousPoints <= 0 || !offer.Claim(card)) return;
            var picked = pickedEgos(floor);
            int previousCount = picked.Count;
            try { floor.OnPickEgoCard(card); }
            finally
            {
                bool charged = floor.team.egoSelectionPoint < previousPoints;
                bool received = picked.Count > previousCount && picked.Contains(card);
                floor.team.egoSelectionPoint -= offer.Finish(card, charged, received);
            }
        }

        private static void ApplyToWave(StageWaveModel wave, EmotionCardXmlInfo card)
        {
            var offer = EmotionSwitchView.CurrentPair<EmotionCardXmlInfo>();
            if (offer == null || offer.Accepted(card)) wave.ApplyEmotionCard(card);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var replacements = new Dictionary<MethodInfo, MethodInfo>
            {
                { AccessTools.Method(typeof(StageLibraryFloorModel), nameof(StageLibraryFloorModel.OnPickPassiveCard)),
                  AccessTools.Method(typeof(EmotionPickerGrant), nameof(PickAbnormality)) },
                { AccessTools.Method(typeof(StageLibraryFloorModel), nameof(StageLibraryFloorModel.OnPickEgoCard)),
                  AccessTools.Method(typeof(EmotionPickerGrant), nameof(PickEgo)) },
                { AccessTools.Method(typeof(StageWaveModel), nameof(StageWaveModel.ApplyEmotionCard)),
                  AccessTools.Method(typeof(EmotionPickerGrant), nameof(ApplyToWave)) }
            };
            foreach (var instruction in instructions)
            {
                if (instruction.operand is MethodInfo target && replacements.TryGetValue(target, out var replacement))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                }
                yield return instruction;
            }
        }
    }

    // Reject a repeated click before the additional enemy-wave effect in OnSelectPassive runs.
    [HarmonyPatch(typeof(LevelUpUI), nameof(LevelUpUI.OnSelectPassive))]
    internal static class EmotionPerFloorAbnormalityClick
    {
        private static bool Prefix(EmotionPassiveCardUI picked)
        {
            var offer = EmotionSwitchView.CurrentPair<EmotionCardXmlInfo>();
            return offer == null || (picked != null && offer.CanPick(picked.Card));
        }
    }
}
