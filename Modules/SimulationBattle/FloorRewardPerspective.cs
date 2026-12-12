using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPFTU.SimulationBattle
{
    // Some base-game floor effects use an explicit player/enemy list in place of the
    // owner's faction. Adapt those lookups only when a sparring guest owns the ability.
    [HarmonyPatch]
    internal static class FloorRewardPerspective
    {
        private static readonly FieldInfo Emotion = AccessTools.Field(typeof(EmotionCardAbilityBase), "_emotionCard");
        private static readonly FieldInfo BufOwner = AccessTools.Field(typeof(BattleUnitBuf), "_owner");

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(EmotionCardAbility_bossbird6), "GetAliveCreature");
            yield return AccessTools.Method(typeof(EmotionCardAbility_bluestar2), "OnRoundEndTheLast");
            yield return AccessTools.Method(typeof(EmotionCardAbility_snowwhite1), "OnRoundStart");
            yield return AccessTools.Method(typeof(EmotionCardAbility_alriune3), "OnRoundStart");
            yield return AccessTools.Method(typeof(EmotionCardAbility_servantofwrath2), "OnKill");
            yield return AccessTools.Method(typeof(EmotionCardAbility_servantofwrath2), "GetAliveFriend");
            yield return AccessTools.Method(typeof(EmotionCardAbility_servantofwrath3), "OnSelectEmotion");
            yield return AccessTools.Method(typeof(EmotionCardAbility_servantofwrath3), "OnRoundStart");
            yield return AccessTools.Method(typeof(EmotionCardAbility_freischutz1), "GetAliveTarget");
            yield return AccessTools.Method(typeof(EmotionCardAbility_freischutz3), "OnRoundStart");
            yield return AccessTools.Method(typeof(EmotionCardAbility_singingMachine2.BattleUnitBuf_Emotion_SingingMachine_Rhythm), "Ability");
            yield return AccessTools.Method(typeof(DiceCardAbility_scarecrowEgoDice), "BeforeRollDice");
            yield return AccessTools.Method(typeof(DiceCardAbility_homeEgo), "OnSucceedAttack");
            yield return AccessTools.Method(typeof(DiceCardAbility_ozmaEgoDice), "OnSucceedAttack");
            yield return AccessTools.Method(typeof(DiceCardSelfAbility_wizardEgoDice), "OnUseCard");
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
            if (effect is EmotionCardAbilityBase ability) owner = (Emotion.GetValue(ability) as BattleEmotionCardModel)?.Owner;
            else if (effect is DiceCardAbilityBase dice) owner = dice.card?.owner;
            else if (effect is DiceCardSelfAbilityBase page) owner = page.card?.owner;
            else if (effect is BattleUnitBuf buf) owner = (BattleUnitModel)BufOwner.GetValue(buf);
            return Reception.IsOpponent(owner) ? (side == Faction.Player ? Faction.Enemy : Faction.Player) : side;
        }
    }
}
