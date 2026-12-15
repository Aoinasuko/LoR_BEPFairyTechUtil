using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPFTU.SimulationBattle
{
    // Some base-game floor effects use an explicit player/enemy list in place of the
    // owner's faction. Adapt those lookups only when a sparring guest owns the ability.
    [HarmonyPatch]
    internal static class FloorRewardPerspective
    {
        private static readonly AccessTools.FieldRef<EmotionCardAbilityBase, BattleEmotionCardModel> Emotion =
            typeof(EmotionCardAbilityBase).FieldRefAccess<BattleEmotionCardModel>("_emotionCard");

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return typeof(EmotionCardAbility_bossbird6).Method("GetAliveCreature");
            yield return typeof(EmotionCardAbility_bluestar2).Method("OnRoundEndTheLast");
            yield return typeof(EmotionCardAbility_snowwhite1).Method("OnRoundStart");
            yield return typeof(EmotionCardAbility_alriune3).Method("OnRoundStart");
            yield return typeof(EmotionCardAbility_servantofwrath2).Method("OnKill");
            yield return typeof(EmotionCardAbility_servantofwrath2).Method("GetAliveFriend");
            yield return typeof(EmotionCardAbility_servantofwrath3).Method("OnSelectEmotion");
            yield return typeof(EmotionCardAbility_servantofwrath3).Method("OnRoundStart");
            yield return typeof(EmotionCardAbility_freischutz1).Method("GetAliveTarget");
            yield return typeof(EmotionCardAbility_freischutz3).Method("OnRoundStart");
            yield return typeof(EmotionCardAbility_singingMachine2.BattleUnitBuf_Emotion_SingingMachine_Rhythm).Method("Ability");
            yield return typeof(DiceCardAbility_scarecrowEgoDice).Method("BeforeRollDice");
            yield return typeof(DiceCardAbility_homeEgo).Method("OnSucceedAttack");
            yield return typeof(DiceCardAbility_ozmaEgoDice).Method("OnSucceedAttack");
            yield return typeof(DiceCardSelfAbility_wizardEgoDice).Method("OnUseCard");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var body = instructions.ToList();
            var manager = AccessTools.PropertyGetter(typeof(BattleObjectManager), "instance");
            for (int i = 0; i < body.Count; i++)
            {
                yield return body[i];
                if (i == 0 || !body[i - 1].Calls(manager) ||
                    body[i].opcode != OpCodes.Ldc_I4_0 && body[i].opcode != OpCodes.Ldc_I4_1) continue;
                // GetAliveList also has a bool overload; its flag must stay exactly as written.
                int callIndex = i + 1;
                if (callIndex < body.Count && body[callIndex].opcode == OpCodes.Ldc_I4_1) callIndex++;
                if (callIndex >= body.Count || !(body[callIndex].operand is MethodInfo lookup) ||
                    lookup.DeclaringType != typeof(BattleObjectManager) || lookup.GetParameters().FirstOrDefault()?.ParameterType != typeof(Faction)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return CodeInstruction.Call(typeof(FloorRewardPerspective), nameof(Relative));
            }
        }

        private static Faction Relative(Faction side, object effect)
        {
            if (!Reception.Active) return side;
            BattleUnitModel owner = null;
            if (effect is EmotionCardAbilityBase ability) owner = Emotion(ability)?.Owner;
            else if (effect is DiceCardAbilityBase dice) owner = dice.card?.owner;
            else if (effect is DiceCardSelfAbilityBase page) owner = page.card?.owner;
            // C# 7.3 calls the Hermes extension property's getter directly.
            else if (effect is BattleUnitBuf buf) owner = System.Extension.get_Owner(buf);
            return Reception.IsOpponent(owner) ? side.FaceTo() : side;
        }
    }
}
