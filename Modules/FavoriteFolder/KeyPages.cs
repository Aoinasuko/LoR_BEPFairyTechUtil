using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine.UI;

namespace BEPFTU.FavoriteFolder
{
    internal static class KeyPages
    {
        // Both lists use UIStoryKeyData by reference. The base values let the game
        // initialize a normal row before we bind its heading, without fake mod IDs.
        internal sealed class FolderKey : UIStoryKeyData
        {
            internal readonly int Number;
            internal FolderKey(int number) : base(1, UIStoryLine.Chapter1) { Number = number; }
        }

        // These are the temporary display groups built from the filtered inventory.
        // Move the existing BookModel references so equipping, passives, native
        // bookmarks and rarity sorting keep working on the original page copies.
        internal static bool Group(List<UIStoryKeyData> keys,
            Dictionary<UIStoryKeyData, List<BookModel>> groups, Func<BookModel, int> folder)
        {
            if (keys.Count == 0 || keys[0] is FolderKey) return false;
            var favorites = new List<BookModel>[Favorites.Count + 1];
            bool Move(BookModel book)
            {
                int number = folder(book);
                if (number < 1 || number > Favorites.Count) return false;
                if (favorites[number] == null) favorites[number] = new List<BookModel>();
                favorites[number].Add(book);
                return true;
            }

            keys.RemoveAll(key =>
            {
                var books = groups[key];
                if (books.RemoveAll(Move) == 0 || books.Count > 0) return false;
                groups.Remove(key);
                return true;
            });
            int inserted = 0;
            for (int number = 1; number <= Favorites.Count; number++)
            {
                if (favorites[number] == null) continue;
                var key = new FolderKey(number);
                keys.Insert(inserted++, key);
                groups.Add(key, favorites[number]);
            }
            return inserted > 0;
        }

        private static IEnumerable<MethodBase> Lists(string method)
        {
            yield return AccessTools.DeclaredMethod(typeof(UIEquipPageScrollList), method);
            yield return AccessTools.DeclaredMethod(typeof(UISettingEquipPageScrollList), method);
        }

        // SetData has applied grade, attribution and mod filters at this point.
        // The native height calculation and scrolling now see the new groups too.
        [HarmonyPatch]
        private static class GroupRows
        {
            private static IEnumerable<MethodBase> TargetMethods() =>
                Lists(nameof(UIEquipPageScrollList.CalculateSlotsHeight));

            private static void Prefix(List<UIStoryKeyData> ___totalkeysdata,
                Dictionary<UIStoryKeyData, List<BookModel>> ___currentStoryBooksDic,
                ref int ___currentslotcount, int ___viewListcount)
            {
                if (Group(___totalkeysdata, ___currentStoryBooksDic, Favorites.Folder))
                    ___currentslotcount = Math.Min(___currentslotcount, Math.Max(0, ___totalkeysdata.Count - ___viewListcount));
            }
        }

        // A folder can be larger than any of the original story groups. The game
        // clones slots as needed but otherwise indexes them only at initialization.
        [HarmonyPatch]
        private static class IndexNewSlots
        {
            private static IEnumerable<MethodBase> TargetMethods() => Lists("UpdateSlotsNavigation");

            private static void Prefix(IList ____equipPagesPanelSlotList, List<UIOriginEquipPageSlot> ___allslotlist,
                List<UIStoryKeyData> ___totalkeysdata)
            {
                if (___totalkeysdata.Count == 0 || !(___totalkeysdata[0] is FolderKey)) return;
                int count = 0;
                foreach (UIOriginEquipPageList row in ____equipPagesPanelSlotList) count += row.EquipPageSlotList.Count;
                if (count == ___allslotlist.Count) return;
                ___allslotlist.Clear();
                foreach (UIOriginEquipPageList row in ____equipPagesPanelSlotList) ___allslotlist.AddRange(row.EquipPageSlotList);
            }
        }

        [HarmonyPatch]
        private static class FolderHeading
        {
            private static readonly AccessTools.FieldRef<UIInvenEquipPageSlot, Image> Bookmark =
                typeof(UIInvenEquipPageSlot).FieldRefAccess<Image>("img_bookmarkbuttonIcon");
            private static readonly AccessTools.FieldRef<UISettingInvenEquipPageSlot, Image> BattleBookmark =
                typeof(UISettingInvenEquipPageSlot).FieldRefAccess<Image>("img_bookmarkbuttonIcon");

            // Rows are recycled between favorite and ordinary story groups as the user scrolls.
            private sealed class OriginalTitle { internal bool RichText, ParseEscapes, Wrap; }
            private static readonly ConditionalWeakTable<TextMeshProUGUI, OriginalTitle> Originals =
                new ConditionalWeakTable<TextMeshProUGUI, OriginalTitle>();

            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(UIInvenEquipPageListSlot), nameof(UIInvenEquipPageListSlot.SetBooksData));
                yield return AccessTools.DeclaredMethod(typeof(UISettingInvenEquipPageListSlot), nameof(UISettingInvenEquipPageListSlot.SetBooksData));
            }

            private static void Postfix(UIOriginEquipPageList __instance, List<BookModel> books, UIStoryKeyData storyKey,
                TextMeshProUGUI ___txt_StoryName, Image ___img_Icon, Image ___img_IconGlow)
            {
                var text = ___txt_StoryName;
                if (!(storyKey is FolderKey key))
                {
                    if (!Originals.TryGetValue(text, out var original)) return;
                    text.richText = original.RichText;
                    text.parseCtrlCharacters = original.ParseEscapes;
                    text.enableWordWrapping = original.Wrap;
                    Originals.Remove(text);
                    return;
                }
                Originals.GetValue(text, t => new OriginalTitle
                {
                    RichText = t.richText,
                    ParseEscapes = t.parseCtrlCharacters,
                    Wrap = t.enableWordWrapping
                });
                text.richText = false;
                text.parseCtrlCharacters = false;
                text.enableWordWrapping = false;
                text.text = Favorites.Label(key.Number) + "  (" + books.Count + ")";
                var first = __instance.EquipPageSlotList[0];
                var icon = first is UIInvenEquipPageSlot slot ? Bookmark(slot) :
                    first is UISettingInvenEquipPageSlot battle ? BattleBookmark(battle) : null;
                if (icon && icon.sprite)
                    ___img_Icon.sprite = ___img_IconGlow.sprite = icon.sprite;
            }
        }

        internal static void Refresh()
        {
            var ui = UI.UIController.Instance;
            if (!ui) return;
            if (ui.CurrentUIPhase == UIPhase.Main_ItemList)
            {
                var panel = (UIEquipPageInventoryPanel)ui.GetUIPanel(UIPanelType.ItemList);
                panel.ReleaseSelectedSlot();
                panel.currentOverSlot = null;
                panel.HidePreviewPanel();
                var list = panel.EquipPageScrollListPanel;
                list.OnChangeBookSort();
                ToTop(list);
                list.OnChangeValueScrollRect();
            }
            else if (ui.CurrentUIPhase == UIPhase.BattleSetting)
            {
                var edit = ((UIBattleSettingPanel)ui.GetUIPanel(UIPanelType.BattleSetting)).EditPanel;
                if (!edit.isOpen || edit.CurrentState != UIBattleSettingEditTap.EquipPage) return;
                var panel = edit.EquipPagePanel;
                panel.ReleaseSelectedSlot();
                panel.currentOverSlot = null;
                panel.HidePreviewPanel();
                var list = panel.EquipPageScrollList;
                list.OnChangeBookSort();
                ToTop(list);
                list.OnChangeValueScrollRect();
            }
        }

        private static void ToTop(object list)
        {
            var scroll = Traverse.Create(list).Field<ScrollRect>("scrollrect_SlotList").Value;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }
    }
}
