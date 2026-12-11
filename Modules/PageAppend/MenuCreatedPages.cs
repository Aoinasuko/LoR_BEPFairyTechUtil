using System.Linq;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPPageAppend
{
    internal sealed partial class MenuWindow
    {
        private sealed class PageChoice
        {
            internal readonly DiceCardItemModel Model;
            internal readonly CreatedPage Created;
            internal string Name { get { return Created?.Name ?? Model.GetName(); } }

            internal PageChoice(DiceCardItemModel item) { Model = item; }
            internal PageChoice(CreatedPage page)
            {
                Created = page;
                if (page.Card != null) Model = new DiceCardItemModel(page.Card);
            }
        }

        private void DrawTabs()
        {
            Retire(tabs);
            tabs = Box(pageRoot, "Modes", 344, 94, 321, 47);
            ActionButton(tabs, "UiCreateTab", 0, 0, 151, 47, () => ChangeTab(false), true, !browsingCreated);
            ActionButton(tabs, "UiCreatedTab", 153, 0, 166, 47, () => ChangeTab(true), true, browsingCreated);
        }

        private void ChangeTab(bool archive)
        {
            if (archive == browsingCreated) return;
            confirmingDelete = false;
            browsingCreated = archive;
            nameArea.gameObject.SetActive(!archive);
            apply.gameObject.SetActive(!archive);
            notice.text = "";
            DrawTabs();
            if (archive)
                RefreshCreated();
            else
            {
                Recompose();
                ChangeTarget(selectingMaterial && basis != null);
            }
            if (UIControlManager.isControllerInput && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(At(0) != null ? tiles[0].gameObject : search.gameObject);
        }

        private void RefreshCapacity()
        {
            count.rectTransform.anchoredPosition = browsingCreated ? new Vector2(177, -960) : new Vector2(1277, -966);
            count.text = CompositionPersistence.StorageWarning == null ?
                L10n.Format("UiCapacity", CompositionStore.Limit - CompositionStore.Count, CompositionStore.Limit) :
                L10n.Get("UiCapacityUnavailable");
        }

        private void RefreshCreated(bool preserveList = false, bool keepSelection = false, bool focusDuplicate = false)
        {
            var rows = CompositionStore.GetCreated();
            available = rows.Select(row => new PageChoice(row)).ToList();
            if (selectedCreated != null)
                selectedCreated = rows.FirstOrDefault(row => row.Slot == selectedCreated.Slot);
            if (!preserveList)
            {
                changingTarget = true;
                search.text = "";
                changingTarget = false;
            }
            listTitle.text = L10n.Get("UiCreatedList");
            instruction.text = L10n.Get("UiCreatedListHint");
            Filter(search.text, preserveList ? page : 0, keepSelection);
            DrawCreatedSelection(focusDuplicate);
            DefaultPreview();
        }

        private void DrawCreatedSelection(bool focusDuplicate = false)
        {
            Retire(left);
            left = Box(pageRoot, "Created page management", 163, 148, 505, 817);
            Section(left, 0, 0, 505, 386);
            Label(left, L10n.Get("UiCreatedHeading"), 22, 12, 460, 52, 28, gold);
            RefreshCapacity();
            if (CompositionPersistence.StorageWarning != null) notice.text = CompositionPersistence.StorageWarning;
            if (selectedCreated == null)
            {
                Label(left, L10n.Get("UiChooseCreated"), 26, 132, 452, 109, 24, Muted, TextAlignmentOptions.Center);
                return;
            }

            var page = selectedCreated;
            if (page.Card != null)
            {
                var face = CardFace(left, 95, 180, 1.08f);
                NativeCardPreview.TitleOf(face).richText = false;
                face.SetData(new DiceCardItemModel(page.Card));
            }
            float nameX = page.Card == null ? 29 : 179;
            var title = Label(left, page.Name, nameX, 74, 475 - nameX, 116, 28, Paper);
            title.enableAutoSizing = true;
            title.fontSizeMin = 19;
            title.fontSizeMax = 28;
            title.overflowMode = TextOverflowModes.Ellipsis;
            Label(left, L10n.Format("UiUnequippedCopies", page.Stock),
                nameX, 191, 475 - nameX, 85, 22, gold);
            if (page.Card == null)
                Label(left, L10n.Get("UiMissingSource"), 29, 278, 449, 86, 20, Muted);

            Section(left, 0, 396, 505, 417);
            if (!confirmingDelete)
            {
                var ingredients = CompositionStore.CopyIngredients(page.Slot);
                bool canCopy = ingredients != null && CompositionPersistence.StorageWarning == null;
                if (ingredients != null)
                {
                    var inventory = Singleton<InventoryModel>.Instance;
                    string cost = string.Join("\n", ingredients.Select(pair => L10n.Format("UiCopyIngredient",
                        ItemXmlDataList.instance.GetCardItem(pair.Key, true).Name, pair.Value, inventory.GetCardCount(pair.Key))));
                    var label = Label(left, cost, 28, 410, 449, 134, 22, Paper);
                    label.fontSizeMin = 15;
                    label.fontSizeMax = label.fontSize;
                    label.enableAutoSizing = true;
                    label.overflowMode = TextOverflowModes.Ellipsis;
                    canCopy &= ingredients.All(pair => inventory.GetCardCount(pair.Key) >= pair.Value);
                }
                var duplicate = ActionButton(left, "UiDuplicatePage", 25, 555, 455, 63, () => DuplicateSelected(page.Slot), canCopy);
                if (focusDuplicate && UIControlManager.isControllerInput && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(canCopy ? duplicate.gameObject : search.gameObject);
                ActionButton(left, "UiDeletePage", 80, 704, 345, 63, () =>
                {
                    confirmingDelete = true;
                    notice.text = "";
                    DrawCreatedSelection();
                    DefaultPreview();
                }, CompositionPersistence.StorageWarning == null);
                return;
            }
            Label(left, L10n.Get("UiDeleteConfirmation"), 24, 417, 460, 52, 28, gold);
            var target = Label(left, page.Name, 26, 475, 450, 83, 25, Paper);
            target.enableAutoSizing = true;
            target.fontSizeMin = 17;
            target.fontSizeMax = 25;
            target.overflowMode = TextOverflowModes.Ellipsis;
            Label(left, L10n.Get("UiDeleteConsequences"),
                28, 564, 449, 129, 22, Paper);
            var cancel = ActionButton(left, "UiCancel", 17, 719, 222, 59, CancelDelete);
            ActionButton(left, "UiConfirmDelete", 248, 719, 240, 59, () => DeleteSelected(page.Slot));
            if (UIControlManager.isControllerInput && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(cancel.gameObject);
        }

        private void DuplicateSelected(int slot)
        {
            if (!browsingCreated || confirmingDelete || selectedCreated?.Slot != slot) return;
            var name = selectedCreated.Name;
            bool copied = CompositionStore.TryDuplicate(slot, out var error);
            var message = copied ? L10n.Format("UiDuplicatedNotice", name) : FailureNotice(error);
            RefreshCreated(true, true, true);
            notice.text = message;
        }

        private void CancelDelete()
        {
            confirmingDelete = false;
            DrawCreatedSelection();
            DefaultPreview();
        }

        private void DeleteSelected(int slot)
        {
            if (!browsingCreated || !confirmingDelete || selectedCreated == null || selectedCreated.Slot != slot) return;
            confirmingDelete = false;
            var name = selectedCreated.Name;
            string error;
            if (!CompositionStore.TryDelete(slot, out error))
            {
                DrawCreatedSelection();
                notice.text = error;
                return;
            }
            if (completed != null && completed.id == new LorId(Entry.PackageId, slot)) completed = null;
            selectedCreated = null;
            RefreshCreated(true);
            notice.text = L10n.Format("UiDeletedNotice", name);
        }

        internal static void HandleEscape()
        {
            if (!IsOpen) return;
            var selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
            var field = selected != null ? selected.GetComponent<TMP_InputField>() : null;
            if (field != null && field.transform.IsChildOf(current.transform))
            {
                if (string.IsNullOrEmpty(Input.compositionString))
                {
                    field.DeactivateInputField();
                    EventSystem.current.SetSelectedGameObject(null);
                }
                return;
            }
            if (current.confirmingDelete) current.CancelDelete();
            else CloseIfOpen();
        }
    }
}
