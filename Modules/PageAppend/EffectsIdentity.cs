using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    internal static partial class Effects
    {
        internal static bool HasPageSource(DiceCardXmlInfo page, LorId sourceId)
        {
            if (page == null || ReferenceEquals(sourceId, null)) return false;
            if (page.id == sourceId) return true;
            return Pages.TryGetValue(page, out var sources) && sources.Any(source => source.id == sourceId);
        }

        private static bool MatchesVanillaPage(BattleDiceCardModel card, int id)
        {
            return HasPageSource(card?.XmlData, new LorId(id));
        }

        // Keep native counting, self-exclusion, random selection and effect timing.
        // Only these page abilities and the matching enemy AI recognise their ingredients.
        [HarmonyPatch]
        private static class RelatedPages
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var predicates = new Dictionary<Type, string>
                {
                    { typeof(DiceCardSelfAbility_costdown), "OnEnterCardPhase" },
                    { typeof(DiceCardSelfAbility_kaliNormalAttackJ), "Activate" },
                    { typeof(DiceCardSelfAbility_kaliNormalAttackZ), "Activate" },
                    { typeof(DiceCardSelfAbility_kaliNormalAttackH), "Activate" },
                    { typeof(DiceCardSelfAbility_fireIlsum), "OnUseCard" },
                    { typeof(DiceCardPriority_ilsumAi), "GetPriorityBonus" }
                };
                foreach (var pair in predicates)
                {
                    // The C# compiler places each List<T> predicate on the ability or its closure.
                    foreach (var type in new[] { pair.Key }.Concat(pair.Key.GetNestedTypes(AccessTools.all)))
                        foreach (var method in AccessTools.GetDeclaredMethods(type))
                            if (method.Name.StartsWith("<" + pair.Value + ">", StringComparison.Ordinal) &&
                                method.ReturnType == typeof(bool) && method.GetParameters().Length == 1 &&
                                method.GetParameters()[0].ParameterType == typeof(BattleDiceCardModel))
                                yield return method;
                }
                yield return AccessTools.DeclaredMethod(typeof(DiceCardSelfAbility_reBurnAttackCard), "OnUseCard");
                yield return AccessTools.DeclaredMethod(typeof(DiceCardPriority_ilsumAi), "GetPriorityBonus");
            }

            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var code = instructions.ToList();
                var getId = AccessTools.DeclaredMethod(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.GetID));
                var equals = AccessTools.DeclaredMethod(typeof(LorId), "op_Equality", new[] { typeof(LorId), typeof(int) });
                var matches = AccessTools.DeclaredMethod(typeof(Effects), nameof(MatchesVanillaPage));
                for (int i = 0; i + 2 < code.Count; i++)
                {
                    if (!code[i].Calls(getId) || code[i + 1].opcode != OpCodes.Ldc_I4 || !code[i + 2].Calls(equals))
                        continue;
                    // Leave the card on the stack for the new predicate. Keep original branch labels.
                    code[i].opcode = OpCodes.Nop;
                    code[i].operand = null;
                    code[i + 2].operand = matches;
                }
                return code;
            }
        }

        [HarmonyPatch(typeof(DiceCardSelfAbility_nicolaiCard2), nameof(DiceCardSelfAbility_nicolaiCard2.OnEndBattle))]
        private static class RecreateDisposal
        {
            private static BattleDiceCardModel AddPage(BattleAllyCardDetail deck, int id, bool front,
                DiceCardSelfAbility_nicolaiCard2 ability)
            {
                var original = new LorId(id);
                var played = ability.card?.card;
                var result = HasPageSource(played?.XmlData, original) ? played.GetID() : original;
                return deck.AddNewCard(result, front);
            }

            private static void ApplyDiscount(BattleDiceCardModel card, int amount)
            {
                // A full hand or the other ingredient's BeforeAddToHand can reject the new copy.
                card?.AddCost(amount);
            }

            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var addCard = AccessTools.DeclaredMethod(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.AddNewCard),
                    new[] { typeof(int), typeof(bool) });
                var addCost = AccessTools.DeclaredMethod(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.AddCost));
                var result = new List<CodeInstruction>();
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(addCard))
                    {
                        instruction.opcode = OpCodes.Ldarg_0;
                        instruction.operand = null;
                        result.Add(instruction);
                        result.Add(new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(RecreateDisposal), nameof(AddPage))));
                    }
                    else
                    {
                        if (instruction.Calls(addCost))
                        {
                            instruction.opcode = OpCodes.Call;
                            instruction.operand = AccessTools.DeclaredMethod(typeof(RecreateDisposal), nameof(ApplyDiscount));
                        }
                        result.Add(instruction);
                    }
                }
                return result;
            }
        }
    }
}
