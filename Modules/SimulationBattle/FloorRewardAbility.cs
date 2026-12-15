using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPFTU.SimulationBattle
{
    // Ruina resolves "EmotionCardAbility_" + script via Type.GetType in the game assembly.
    // In a Harmony-generated constructor that lookup instead starts in the dynamic assembly.
    [HarmonyPatch(typeof(BattleUnitEmotionDetail), "ApplyEmotionCard")]
    internal static class FloorRewardAbility
    {
        private static readonly MethodInfo Copy = typeof(object).Method("MemberwiseClone");
        private static readonly AccessTools.FieldRef<BattleEmotionCardModel, EmotionCardXmlInfo> Xml =
            typeof(BattleEmotionCardModel).FieldRefAccess<EmotionCardXmlInfo>("_xmlInfo");
        private static readonly ConstructorInfo Constructor = typeof(BattleEmotionCardModel).Ctor(
            new[] { typeof(EmotionCardXmlInfo), typeof(BattleUnitModel) });

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var ins in instructions)
            {
                if (ins.opcode == OpCodes.Newobj && Equals(ins.operand, Constructor))
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = typeof(FloorRewardAbility).Method(nameof(Create));
                }
                yield return ins;
            }
        }

        internal static BattleEmotionCardModel Create(EmotionCardXmlInfo info, BattleUnitModel owner)
        {
            if (!Reception.Active || info?.Script == null) return new BattleEmotionCardModel(info, owner);
            var game = typeof(EmotionCardAbilityBase).Assembly;
            List<string> scripts = null;
            for (int i = 0; i < info.Script.Count; i++)
            {
                string script = info.Script[i];
                if (script == null || game.GetType("EmotionCardAbility_" + script.Trim(), false) == null) continue;
                if (scripts == null) scripts = new List<string>(info.Script);
                scripts[i] = script.Trim() + ", " + game.FullName;
            }
            // Leave mod-defined keys intact for the installed factory, e.g. DeviceOfHermes.
            if (scripts == null) return new BattleEmotionCardModel(info, owner);
            var constructorInfo = (EmotionCardXmlInfo)Copy.Invoke(info, null);
            constructorInfo.Script = scripts;
            var result = new BattleEmotionCardModel(constructorInfo, owner);
            // OnSelect callbacks and duplicate checks see the original catalog entry.
            Xml(result) = info;
            return result;
        }
    }
}
