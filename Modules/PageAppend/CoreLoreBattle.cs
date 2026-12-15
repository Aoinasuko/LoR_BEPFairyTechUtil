using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    internal static class CoreLoreBattle
    {
        private sealed class Binding
        {
            internal BattleUnitModel Actor, PreviousOwner;
            internal DiceCardXmlInfo Source;
            internal DiceCardSelfAbilityBase PreviousScript;
        }

        private static readonly ConditionalWeakTable<BattleDiceCardModel, Binding> Bindings =
            new ConditionalWeakTable<BattleDiceCardModel, Binding>();
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> Xml =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardXmlInfo>("_xmlData");
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> Original =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardXmlInfo>("_originalXmlData");
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardSelfAbilityBase> Script =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardSelfAbilityBase>("_script");

        internal static void Bind(BattleDiceCardModel card, BattleUnitModel user)
        {
            if (card?.XmlData == null) return;
            var lore = CoreFusionLore.Source(user?.equipment?.book);
            if (Bindings.TryGetValue(card, out var previous))
            {
                if (previous.Actor == user && previous.Source == lore && Effects.HasLore(card.XmlData)) return;
                Xml(card) = Effects.WithoutLore(card.XmlData);
                var saved = Original(card);
                if (Effects.HasLore(saved)) Original(card) = Effects.WithoutLore(saved);
                Script(card) = previous.PreviousScript;
                card.owner = previous.PreviousOwner;
                Bindings.Remove(card);
            }
            if (lore == null) return;
            var binding = new Binding
            {
                Actor = user, PreviousOwner = card.owner, Source = lore,
                PreviousScript = Script(card)
            };
            Xml(card) = Effects.WithLore(card.XmlData, lore);
            card.owner = user;
            // The native hand uses its cached script for cost, targeting and hand callbacks.
            // The play slot makes a fresh script from the same XML when the page is assigned.
            Script(card) = card.CreateDiceCardSelfAbilityScript();
            Bindings.Add(card, binding);
        }

        [HarmonyPatch(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.CreatePlayingCard))]
        private static class NewPhysicalCard
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(ref DiceCardXmlInfo cardInfo) => cardInfo = Effects.WithoutLore(cardInfo);
        }

        // Wrap only owned card factories. Effects such as BeforeAddToHand run before
        // AddCardToHand, and personal E.G.O pages have their own creation path.
        [HarmonyPatch]
        private static class OwnedFactories
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var deck = typeof(BattleAllyCardDetail);
                yield return AccessTools.DeclaredMethod(deck, nameof(BattleAllyCardDetail.Init));
                yield return AccessTools.DeclaredMethod(deck, nameof(BattleAllyCardDetail.AddNewCard), new[] { typeof(LorId), typeof(bool) });
                yield return AccessTools.DeclaredMethod(deck, nameof(BattleAllyCardDetail.AddTempCard), new[] { typeof(LorId) });
                yield return AccessTools.DeclaredMethod(deck, nameof(BattleAllyCardDetail.AddNewCardToDeck), new[] { typeof(LorId), typeof(bool) });
                yield return AccessTools.DeclaredMethod(deck, nameof(BattleAllyCardDetail.AddNewCardToDiscarded), new[] { typeof(LorId) });
                yield return AccessTools.DeclaredMethod(typeof(BattlePersonalEgoCardDetail), nameof(BattlePersonalEgoCardDetail.AddCard), new[] { typeof(LorId) });
            }

            private static BattleDiceCardModel Create(DiceCardXmlInfo page, BattleUnitModel owner)
            {
                var card = BattleDiceCardModel.CreatePlayingCard(page);
                Bind(card, owner);
                return card;
            }

            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
            {
                var factory = AccessTools.DeclaredMethod(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.CreatePlayingCard));
                var owner = original.DeclaringType.Field("_self");
                var create = AccessTools.DeclaredMethod(typeof(OwnedFactories), nameof(Create));
                var code = new List<CodeInstruction>();
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(factory))
                    {
                        instruction.opcode = OpCodes.Ldarg_0;
                        instruction.operand = null;
                        code.Add(instruction);
                        code.Add(new CodeInstruction(OpCodes.Ldfld, owner));
                        code.Add(new CodeInstruction(OpCodes.Call, create));
                    }
                    else code.Add(instruction);
                }
                return code;
            }
        }

        [HarmonyPatch]
        private static class AdoptCard
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.AddCardToHand));
                yield return AccessTools.DeclaredMethod(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard));
            }
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleDiceCardModel card, BattleUnitModel ____self) => Bind(card, ____self);
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.AddCardToDeck))]
        private static class AdoptDeck
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(List<BattleDiceCardModel> cards, BattleUnitModel ____self)
            {
                foreach (var card in cards) Bind(card, ____self);
            }
        }

        [HarmonyPatch]
        private static class Availability
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckCardAvailable));
                yield return AccessTools.DeclaredMethod(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckCardAvailableForPlayer));
            }
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleDiceCardModel card, BattleUnitModel __instance) => Bind(card, __instance);
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.UpdateCardList))]
        private static class SharedEgoHand
        {
            private static List<BattleDiceCardModel> Hand(SpecialCardListModel floor, BattleUnitCardsInHandUI ui)
            {
                var hand = floor.GetHand();
                var viewer = ui.SelectedModel ?? ui.HOveredModel;
                foreach (var card in hand) Bind(card, viewer);
                return hand;
            }
            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var getHand = AccessTools.DeclaredMethod(typeof(SpecialCardListModel), nameof(SpecialCardListModel.GetHand));
                var hand = AccessTools.DeclaredMethod(typeof(SharedEgoHand), nameof(Hand));
                var code = new List<CodeInstruction>();
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(getHand))
                    {
                        instruction.opcode = OpCodes.Ldarg_0;
                        instruction.operand = null;
                        code.Add(instruction);
                        code.Add(new CodeInstruction(OpCodes.Call, hand));
                    }
                    else code.Add(instruction);
                }
                return code;
            }
        }
    }
}
