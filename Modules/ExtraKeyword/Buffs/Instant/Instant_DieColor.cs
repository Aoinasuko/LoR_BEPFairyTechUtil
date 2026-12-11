using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_BattleUnit_UI;
using LOR_DiceSystem;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Instant_DieColor : MonoBehaviour
    {
        private static readonly Color Cyan = new Color32(91, 244, 255, 255);
        private static readonly FieldInfo[] fields = System.Array.ConvertAll(new[]
        {
            "img_normalFrame", "img_tensNum", "img_unitsNum", "_txtSpeedRange", "_txtSpeedMax", "_rouletteImg",
            "img_breakedFrame", "img_lockedFrame"
        }, name => AccessTools.Field(typeof(SpeedDiceUI), name));
        private Graphic[] graphics;
        private Color[] original;
        private bool tinted;

        private void SetTint(SpeedDiceUI die, bool enabledTint)
        {
            if (tinted == enabledTint) return;
            if (graphics == null)
            {
                graphics = System.Array.ConvertAll(fields, field => (Graphic)field.GetValue(die));
                original = new Color[graphics.Length];
            }
            for (int i = 0; i < graphics.Length; i++)
            {
                var graphic = graphics[i];
                if (graphic == null) continue;
                if (enabledTint)
                {
                    original[i] = graphic.color;
                    graphic.color = new Color(Cyan.r, Cyan.g, Cyan.b, original[i].a);
                }
                else graphic.color = original[i];
            }
            tinted = enabledTint;
        }

        [HarmonyPatch(typeof(SpeedDiceUI), nameof(SpeedDiceUI.Init))]
        private static class Patch_ResetPooledDie
        {
            private static void Prefix(SpeedDiceUI __instance)
            {
                var tint = __instance.GetComponent<Instant_DieColor>();
                if (tint != null) tint.SetTint(__instance, false);
            }
        }

        [HarmonyPatch]
        private static class Patch_RefreshDice
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(SpeedDiceSetter), nameof(SpeedDiceSetter.SetSpeedDicesBeforeRoll));
                yield return AccessTools.Method(typeof(SpeedDiceSetter), nameof(SpeedDiceSetter.SetSpeedDicesAfterRoll));
            }

            private static void Postfix(List<SpeedDice> __0, List<SpeedDiceUI> ____speedDices, BattleUnitView ____view)
            {
                var owner = ____view.model;
                var buff = Instant_Buff.Active(owner);
                int slot = -1;
                if (buff != null)
                {
                    // Some pages refresh the preview after rolling with a newly constructed, unsorted rule.
                    slot = buff.rolledDie == null
                        ? __0.FindIndex(die => Instant_Buff.Source(die) == buff)
                        : owner.speedDiceResult.IndexOf(buff.rolledDie);
                }
                for (int i = 0; i < ____speedDices.Count; i++)
                {
                    var die = ____speedDices[i];
                    var tint = die.GetComponent<Instant_DieColor>();
                    if (i == slot && tint == null) tint = die.gameObject.AddComponent<Instant_DieColor>();
                    if (tint != null) tint.SetTint(die, i == slot);
                }
            }
        }
    }
}
