using System;
using System.Collections.Generic;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class CoreFusionWindow
    {
        private const int SkillsPerPage = 8;
        private const int PagerHeight = 49;
        private readonly List<PassiveXmlInfo>[] sourceSkills = new List<PassiveXmlInfo>[2];
        private readonly Dictionary<LorId, PassiveXmlInfo> skillsById = new Dictionary<LorId, PassiveXmlInfo>();
        private readonly HashSet<LorId> pickedSkills = new HashSet<LorId>();
        private long selectedPassiveCost;
        private PassiveXmlInfo legacySkill;
        private SkillView sourceView, resultView;

        private sealed class SkillView
        {
            internal ScrollRect Scroll;
            internal RectTransform Pager;
            internal TextMeshProUGUI Counter, Empty;
            internal Button Previous, Next;
            internal UILibrarianEquipInfoSlot Template;
            internal int Height;
            internal readonly List<SkillRow> Rows = new List<SkillRow>();
        }

        private sealed class SkillRow
        {
            internal UILibrarianEquipInfoSlot Slot;
            internal CanvasGroup Group;
            internal Button Button;
            internal PassiveXmlInfo Passive;
        }

        private void LoadEditorPassives()
        {
            sourceSkills[0] = CoreFusionStore.Passives(basis, null);
            sourceSkills[1] = CoreFusionStore.Passives(material, null);
            skillsById.Clear();
            foreach (var source in sourceSkills)
                foreach (var passive in source)
                    if (!skillsById.ContainsKey(passive.id)) skillsById.Add(passive.id, passive);

            pickedSkills.Clear();
            selected.RemoveAll(id => !skillsById.ContainsKey(id));
            selectedPassiveCost = 0;
            foreach (var id in selected)
            {
                pickedSkills.Add(id);
                selectedPassiveCost += CoreFusionStore.PassiveCost(skillsById[id]);
            }
            legacySkill = legacy == null ? null : Singleton<PassiveXmlList>.Instance.GetData(CoreFusionLore.PassiveId(legacy.id));
        }

        private SkillView CreateSkillView(RectTransform column, string name, int x, int y, int width, int height,
            UILibrarianEquipInfoSlot template, bool source)
        {
            var view = new SkillView
            {
                Scroll = KeyPageInspector.ScrollArea(column, name, x, y, width, height),
                Pager = Box(column, name + " pages", x, y + height - PagerHeight + 5, width, PagerHeight - 5),
                Template = template,
                Height = height
            };
            view.Previous = ActionButton(view.Pager, "UiPreviousPage", 0, 0, 122, 40, () => TurnSkillPage(source, -1));
            view.Next = ActionButton(view.Pager, "UiNextPage", width - 122, 0, 122, 40, () => TurnSkillPage(source, 1));
            view.Counter = Line(view.Pager, "", 125, 0, width - 250, 40, 21, gold, TextAlignmentOptions.Center);
            view.Empty = Line(view.Scroll.content, L10n.Get(source ? "InspectNoPassives" : "FusionNoPassives"),
                8, 4, view.Scroll.content.rect.width - 16, 58, 22, Muted);
            return view;
        }

        private void TurnSkillPage(bool source, int delta)
        {
            if (source)
            {
                int index = showMaterialSkills ? 1 : 0;
                sourcePages[index] += delta;
                sourcePositions[index] = 1f;
                RenderSourceSkills();
            }
            else
            {
                resultPage += delta;
                resultPosition = 1f;
                RenderResultSkills();
            }
        }

        private void RefreshSkills()
        {
            int legacyCost = CoreFusionLore.Cost(legacy);
            long used = Cost();
            bool inBudget = forbidden || used <= CoreFusionStore.CostLimit;
            budgetLabel.text = forbidden
                ? L10n.Format(legacy == null ? "FusionBudgetUnlimited" : "FusionBudgetUnlimitedLegacy", used, legacyCost)
                : L10n.Format(legacy == null ? "FusionBudget" : "FusionBudgetLegacy", used, CoreFusionStore.CostLimit, legacyCost);
            notice.text = CompositionPersistence.StorageWarning ?? (inBudget ? status : L10n.Get("FusionBudgetExceeded"));
            SetButtonEnabled(fuse, inBudget && CompositionPersistence.StorageWarning == null);
            RenderSourceSkills();
            RenderResultSkills();
        }

        private void RenderSourceSkills()
        {
            int index = showMaterialSkills ? 1 : 0;
            RenderSkillPage(sourceView, sourceSkills[index].Count, ref sourcePages[index], sourcePositions[index], true);
        }

        private void RenderResultSkills() =>
            RenderSkillPage(resultView, selected.Count + (legacySkill == null ? 0 : 1), ref resultPage, resultPosition, false);

        private void RenderSkillPage(SkillView view, int count, ref int page, float position, bool source)
        {
            int lastPage = count == 0 ? 0 : (count - 1) / SkillsPerPage;
            page = Mathf.Clamp(page, 0, lastPage);
            view.Pager.gameObject.SetActive(lastPage > 0);
            SetButtonEnabled(view.Previous, page > 0);
            SetButtonEnabled(view.Next, page < lastPage);
            view.Counter.text = (page + 1) + " / " + (lastPage + 1);
            int height = view.Height - (lastPage > 0 ? PagerHeight : 0);
            var scroll = view.Scroll;
            ((RectTransform)scroll.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            scroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            ((RectTransform)scroll.verticalScrollbar.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            view.Empty.gameObject.SetActive(count == 0);

            int first = page * SkillsPerPage;
            int visible = Math.Min(SkillsPerPage, count - first);
            float y = 0;
            for (int i = 0; i < visible; i++)
            {
                if (i == view.Rows.Count) view.Rows.Add(CreateSkillRow(view, source));
                int index = first + i;
                var passive = source ? sourceSkills[showMaterialSkills ? 1 : 0][index]
                    : index < selected.Count ? skillsById[selected[index]] : legacySkill;
                BindSkillRow(view.Rows[i], passive, source, !source && index == selected.Count, ref y);
            }
            for (int i = visible; i < view.Rows.Count; i++)
            {
                view.Rows[i].Slot.gameObject.SetActive(false);
                view.Rows[i].Button.gameObject.SetActive(false);
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(y, 66f));
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = position;
        }

        private SkillRow CreateSkillRow(SkillView view, bool source)
        {
            var content = view.Scroll.content;
            var row = new SkillRow { Slot = KeyPageInspector.CreateNativePassiveRow(content, view.Template, fonts) };
            row.Group = row.Slot.GetComponent<CanvasGroup>() ?? row.Slot.gameObject.AddComponent<CanvasGroup>();
            row.Button = ButtonArea(content, "Select", 0, 0, content.rect.width, 0, () => ChangeSkill(row.Passive, source));
            var colors = row.Button.colors;
            row.Button.targetGraphic.color = Color.white;
            colors.normalColor = Color.clear;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .86f, .56f, .16f);
            colors.pressedColor = new Color(1f, .88f, .6f, .28f);
            row.Button.colors = colors;
            return row;
        }

        private void BindSkillRow(SkillRow row, PassiveXmlInfo passive, bool source, bool isLegacy, ref float y)
        {
            row.Passive = passive;
            row.Slot.gameObject.SetActive(true);
            row.Slot.euipName.richText = (source ? sourceView : resultView).Template.euipName.richText &&
                !(isLegacy && CompositionStore.IsRegistered(legacy));
            float top = y;
            KeyPageInspector.BindNativePassiveRow(row.Slot, new BookPassiveInfo { passive = passive }, ref y);
            bool picked = source && pickedSkills.Contains(passive.id);
            bool affordable = !source || forbidden || Cost() + CoreFusionStore.PassiveCost(passive) <= CoreFusionStore.CostLimit;
            row.Group.alpha = picked ? .68f : affordable ? 1f : .42f;
            if (picked) row.Slot.euipName.text = L10n.Format("FusionEditPickedSkill", row.Slot.euipName.text);
            row.Button.name = "Select " + passive.id;
            row.Button.gameObject.SetActive(!isLegacy && !picked && affordable);
            var rect = (RectTransform)row.Button.transform;
            rect.anchoredPosition = new Vector2(0, -top);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y - top);
            y += 5;
        }

        private void ChangeSkill(PassiveXmlInfo passive, bool add)
        {
            if (confirming || passive == null) return;
            int cost = CoreFusionStore.PassiveCost(passive);
            if (add)
            {
                if ((!forbidden && Cost() + cost > CoreFusionStore.CostLimit) || !pickedSkills.Add(passive.id)) return;
                selected.Add(passive.id);
                selectedPassiveCost += cost;
            }
            else
            {
                if (!pickedSkills.Remove(passive.id)) return;
                selected.Remove(passive.id);
                selectedPassiveCost -= cost;
            }
            RememberScroll();
            status = "";
            RefreshSkills();
        }
    }
}
