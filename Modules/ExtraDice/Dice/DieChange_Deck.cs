using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    // Between Acts Ruina recreates the battle card models. UnitBattleDataModel
    // survives for this reception only, and deck order is stable before Shuffle.
    [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.Init))]
    internal static class DieChange_Deck
    {
        private sealed class Slot
        {
            internal Dictionary<int, Func<DiceBehaviour, DiceBehaviour>> Changes;
        }

        private static readonly ConditionalWeakTable<UnitBattleDataModel, Dictionary<Tuple<int, LorId>, Slot>> Decks =
            new ConditionalWeakTable<UnitBattleDataModel, Dictionary<Tuple<int, LorId>, Slot>>();
        private static readonly ConditionalWeakTable<BattleDiceCardModel, Slot> Cards =
            new ConditionalWeakTable<BattleDiceCardModel, Slot>();

        internal static void Remember(BattleDiceCardModel model, int index, DieDefinition definition, int power)
        {
            if (!Cards.TryGetValue(model, out var slot)) return;
            if (slot.Changes == null) slot.Changes = new Dictionary<int, Func<DiceBehaviour, DiceBehaviour>>();
            for (int i = 0; i < model.GetBehaviourList().Count; i++)
                if (index == -1 || index == i)
                    slot.Changes[i] = die => DieChange.Replace(die, definition, power);
        }

        private static void Bind(BattleAllyCardDetail detail)
        {
            var cards = DeckExtension.Deck(detail);
            if (cards.Count == 0) return;
            var owner = cards[0].owner;
            // Temporary replacement decks are initialized before they are equipped.
            if (owner?.UnitData == null || owner.allyCardDetail != detail) return;
            var slots = Decks.GetOrCreateValue(owner.UnitData);
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var key = Tuple.Create(i, card.GetID());
                if (!slots.TryGetValue(key, out var slot)) slots.Add(key, slot = new Slot());
                Cards.Add(card, slot);
                if (slot.Changes == null) continue;
                var dice = new List<DiceBehaviour>(card.GetBehaviourList());
                foreach (var change in slot.Changes)
                    if (change.Key < dice.Count && dice[change.Key] != null)
                        dice[change.Key] = change.Value(dice[change.Key]);
                card.XmlData.DiceBehaviourList = dice;
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var shuffle = typeof(BattleAllyCardDetail).Method(nameof(BattleAllyCardDetail.Shuffle));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(shuffle))
                {
                    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Dup);
                    yield return CodeInstruction.Call(typeof(DieChange_Deck), nameof(Bind));
                }
                yield return instruction;
            }
        }
    }
}
