using System;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;

namespace BEPKeywordSet
{
    internal sealed class PageInscription_WorkbenchPreview : MonoBehaviour
    {
        private delegate TextMeshProUGUI PageInscription_ShowPreview(RectTransform bounds, DiceCardXmlInfo card, TMP_FontAsset font);
        private static PageInscription_ShowPreview show;
        [ThreadStatic] private static bool showingAlternate;

        private RectTransform bounds;
        private TextMeshProUGUI title;
        private TMP_FontAsset font;
        private Transform hint;
        private CanvasGroup front;
        private GameObject alternate;
        private bool hintWasVisible, couldReceiveInput;
        private float frontAlpha;

        internal static void Install(Harmony harmony, Assembly host)
        {
            var renderer = host.GetInscriptionType("NativeCardPreview");
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var method = renderer.GetMethod("Show", flags, null,
                new[] { typeof(RectTransform), typeof(DiceCardXmlInfo), typeof(TMP_FontAsset), typeof(bool) }, null);
            var render = (Func<RectTransform, DiceCardXmlInfo, TMP_FontAsset, bool, TextMeshProUGUI>)
                method.CreateDelegate(typeof(Func<RectTransform, DiceCardXmlInfo, TMP_FontAsset, bool, TextMeshProUGUI>));
            // Alternate faces have already been resolved through ItemXmlDataList.
            show = (area, face, typeface) => render(area, face, typeface, false);
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(PageInscription_WorkbenchPreview), nameof(Attach)));
        }

        private static void Attach(RectTransform bounds, DiceCardXmlInfo card, TMP_FontAsset font, TextMeshProUGUI __result)
        {
            if (__result == null) return;
            if (PageInscription_Adapter.IsPrivatePackage(card.workshopID)) __result.richText = false;
            var slot = __result.GetComponentInParent<UIDetailCardSlot>();
            var preview = slot?.GetComponent<Library_PagePreview>();
            if (preview == null || !preview.enabled) return;
            if (showingAlternate)
            {
                preview.enabled = false;
                return;
            }
            var workbench = slot.gameObject.AddComponent<PageInscription_WorkbenchPreview>();
            workbench.bounds = bounds;
            workbench.title = __result;
            workbench.font = font;
            workbench.hint = bounds.Find("ScrollHint");
            workbench.front = slot.GetComponent<CanvasGroup>() ?? slot.gameObject.AddComponent<CanvasGroup>();
            preview.Workbench = workbench;
        }

        internal void ShowFace(DiceCardXmlInfo page)
        {
            Restore();
            if (page == null) return;
            // Page Inscription builds rows, masks and a scrollbar for each print. Let its
            // own renderer measure the alternate from scratch, keeping the selected item alive.
            alternate = new GameObject("Choice preview", typeof(RectTransform));
            var area = (RectTransform)alternate.transform;
            area.SetParent(bounds, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            frontAlpha = front.alpha;
            couldReceiveInput = front.blocksRaycasts;
            hintWasVisible = hint != null && hint.gameObject.activeSelf;
            showingAlternate = true;
            try
            {
                var alternateTitle = show(area, page, font);
                var loader = alternateTitle.GetComponent<UITextDataLoader>();
                if (loader != null) loader.enabled = false;
                alternateTitle.font = title.font;
                front.alpha = 0;
                front.blocksRaycasts = false;
                if (hintWasVisible) hint.gameObject.SetActive(false);
            }
            catch
            {
                Restore();
                throw;
            }
            finally { showingAlternate = false; }
        }

        internal void Restore()
        {
            if (alternate == null) return;
            alternate.SetActive(false);
            Destroy(alternate);
            alternate = null;
            if (front != null)
            {
                front.alpha = frontAlpha;
                front.blocksRaycasts = couldReceiveInput;
            }
            if (hintWasVisible && hint != null) hint.gameObject.SetActive(true);
        }

        private void OnDisable() => Restore();
    }
}
