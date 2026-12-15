using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PassiveSlot = BattleUnitInformationUI_PassiveList.BattleUnitInformationPassiveSlot;

namespace BEPPageAppend
{
    internal static class ExtendedAttributionBattleUI
    {
        private const string FrameName = "PageAppend Extended Passive Frame";
        private static readonly AccessTools.FieldRef<BattleUnitInformationUI, BattleUnitModel> SelectedUnit =
            typeof(BattleUnitInformationUI).FieldRefAccess<BattleUnitModel>("_currentUnit");

        [HarmonyPatch(typeof(BattleUnitInformationUI_PassiveList), nameof(BattleUnitInformationUI_PassiveList.SetData))]
        private static class BattleRows
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleUnitInformationUI_PassiveList __instance, ref List<PassiveAbilityBase> passivelist,
                List<PassiveSlot> ___passiveSlotList)
            {
                var panel = __instance.GetComponentInParent<BattleUnitInformationUI>();
                if (panel != null && ExtendedAttributionBattle.TryGet(SelectedUnit(panel), out var state))
                    passivelist = state.Display(passivelist);
                if (passivelist.Count <= ___passiveSlotList.Count || ___passiveSlotList.Count == 0) return;

                // Vanilla checks the input index against its row pool, even for hidden
                // entries. Give it exactly the visible entries when a long list overflows.
                passivelist = passivelist.FindAll(passive => !passive.isHide);
                var template = ___passiveSlotList[0];
                while (___passiveSlotList.Count < passivelist.Count)
                {
                    var rect = Object.Instantiate(template.Rect, template.Rect.parent, false);
                    var images = rect.GetComponentsInChildren<Image>(true);
                    ___passiveSlotList.Add(new PassiveSlot
                    {
                        Rect = rect,
                        txt_PassiveDesc = rect.GetComponentInChildren<TextMeshProUGUI>(true),
                        img_Icon = images.FirstOrDefault(image => image.name == template.img_Icon?.name),
                        img_IconGlow = images.FirstOrDefault(image => image.name == template.img_IconGlow?.name)
                    });
                }
            }
        }

        [HarmonyPatch(typeof(PassiveSlot), nameof(PassiveSlot.SetData))]
        private static class Frame
        {
            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                // Keep the real rarity visible to other mods. Only the two native array
                // reads need a fallback if no custom renderer handles this rarity.
                var code = instructions.ToList();
                var rare = typeof(PassiveAbilityBase).Field(nameof(PassiveAbilityBase.rare));
                var color = typeof(ExtendedAttributionBattleUI).Method(nameof(NativeIconColor));
                for (int i = 0; i + 1 < code.Count; i++)
                {
                    if (code[i].opcode != OpCodes.Ldfld || !Equals(code[i].operand, rare) ||
                        code[i + 1].opcode != OpCodes.Ldelem || !Equals(code[i + 1].operand, typeof(Color))) continue;
                    code[i].opcode = OpCodes.Nop;
                    code[i].operand = null;
                    code[i + 1].opcode = OpCodes.Call;
                    code[i + 1].operand = color;
                }
                return code;
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(PassiveSlot __instance, PassiveAbilityBase passive)
            {
                bool show = passive is ExtendedAttributionBattle.DisplayRow;
                var rect = __instance.Rect;
                var frame = rect.Find(FrameName);
                if (frame != null) { frame.gameObject.SetActive(show); return; }
                if (!show) return;
                var outline = new GameObject(FrameName, typeof(RectTransform), typeof(LayoutElement));
                outline.GetComponent<LayoutElement>().ignoreLayout = true;
                var bounds = (RectTransform)outline.transform;
                bounds.SetParent(rect, false);
                bounds.anchorMin = Vector2.zero;
                bounds.anchorMax = Vector2.one;
                bounds.offsetMin = new Vector2(-5, -3);
                bounds.offsetMax = new Vector2(5, 3);
                Edge(bounds, "Top", new Vector2(0, 1), Vector2.one, new Vector2(0, -3), Vector2.zero);
                Edge(bounds, "Bottom", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 3));
                Edge(bounds, "Left", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(3, 0));
                Edge(bounds, "Right", new Vector2(1, 0), Vector2.one, new Vector2(-3, 0), Vector2.zero);
            }

            private static void Edge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
                Vector2 offsetMin, Vector2 offsetMax)
            {
                var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.raycastTarget = false;
                image.color = ExtendedAttributionStyle.FrameColor;
                var rect = image.rectTransform;
                rect.SetParent(parent, false);
                rect.anchorMin = anchorMin;
                rect.anchorMax = anchorMax;
                rect.offsetMin = offsetMin;
                rect.offsetMax = offsetMax;
            }
        }

        internal static Color NativeIconColor(Color[] palette, PassiveAbilityBase passive)
        {
            int index = (int)passive.rare;
            if ((uint)index >= (uint)palette.Length)
                return palette.Length > (int)Rarity.Common ? palette[(int)Rarity.Common] : Color.white;
            return palette[index];
        }
    }
}
