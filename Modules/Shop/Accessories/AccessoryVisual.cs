using System;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPLibraryShop
{
    internal static class AccessoryVisual
    {
        private const string PivotPath = "[Rect]Pivot/";
        private const string ContentPath = "[Rect]FrameFrontContent/";

        internal static RectTransform Child(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            return rect;
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, string value, float size)
        {
            var rect = Child(parent, "Label");
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            Stretch(rect);
            label.font = font;
            label.text = value;
            label.fontSize = size;
            label.fontSizeMax = size;
            label.fontSizeMin = size * .62f;
            label.enableAutoSizing = true;
            label.richText = false;
            label.enableWordWrapping = true;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        internal static void Face(RectTransform bounds, AccessoryDef def) => Render(bounds, def, false);
        internal static void Detail(RectTransform bounds, AccessoryDef def) => Render(bounds, def, true);

        internal static Sprite GradeIcon(int chapter) => UISpriteDataManager.instance._bookGradeFilterIcon[chapter - 1].icon;

        private static void Render(RectTransform bounds, AccessoryDef def, bool detail)
        {
            var panel = UI.UIController.Instance.GetUIPanel(UIPanelType.Page);
            var template = panel.GetComponentInChildren<UIEquipDeckCardSlot>(true);
            // Copy only the graphic subtree. It carries the game's mask, texture overlay and
            // glow materials without registering another battle page or inventory selectable.
            var paper = PreviewMaterials.Create(bounds, "AccessoryPage");
            paper.anchorMin = paper.anchorMax = paper.pivot = new Vector2(.5f, .5f);
            paper.gameObject.SetActive(false);
            var source = (RectTransform)template.transform.Find(PivotPath + "[Rect]LeftPanel");
            var face = Object.Instantiate(source, paper, false);
            Image right = null;
            if (detail)
            {
                var equipInfo = panel.GetComponentInChildren<UICardEquipInfoPanel>(true);
                var detailSlot = equipInfo.GetComponentInChildren<UIDetailCardSlot>(true);
                var native = detailSlot.transform.Find(PivotPath + "[Rect]RightPanel/[Rect]Frame/[Image]BgFrame").GetComponent<Image>();
                right = Object.Instantiate(native, paper, false);
            }
            // Both copies are under their ownership scope before any native Awake/OnEnable runs.
            paper.gameObject.SetActive(true);
            face.gameObject.SetActive(true);
            var faceGroup = face.GetComponent<CanvasGroup>();
            if (faceGroup != null) faceGroup.Show();
            var frame = face.Find("[Rect]NormalFrame");
            frame.gameObject.SetActive(true);
            Color baseColor = UIColorManager.Manager.GetCardRarityColor(def.Rarity);
            Color glow = UIColorManager.Manager.GetCardRarityLinearColor(def.Rarity);
            foreach (var image in frame.GetComponentsInChildren<Image>(true))
                image.color = image.name.Contains("LinearDodge") ? glow : baseColor;

            var upper = face.Find(ContentPath + "[Rect]UpperContent");
            var grade = upper.Find("[Image]CostOnes").GetComponent<Image>();
            grade.overrideSprite = null;
            grade.sprite = GradeIcon(def.Chapter);
            grade.color = new Color32(25, 21, 26, 255);
            grade.material = null;
            grade.preserveAspect = true;
            grade.enabled = true;
            grade.gameObject.SetActive(true);
            upper.Find("[Image]RangeIcon").gameObject.SetActive(false);
            var title = upper.Find("[Text]CardName").GetComponent<TextMeshProUGUI>();
            var loader = title.GetComponent<UITextDataLoader>();
            if (loader != null) loader.enabled = false;
            title.richText = false;
            title.text = def.Name;
            title.enableAutoSizing = true;
            title.fontSizeMin = 5;
            var art = face.Find(ContentPath + "[Image]ArtworkBg/[Image]Artwork_ClippingMask/[Image]Artwork").GetComponent<Image>();
            art.sprite = Artwork(def.ArtworkCard);
            art.enabled = art.sprite != null;
            art.color = Color.white;
            face.Find(ContentPath + "[Rect]LowerContentBehaviourDetailList").gameObject.SetActive(false);
            var footer = Child(face, "AccessoryType");
            footer.sizeDelta = new Vector2(80, 18);
            footer.anchoredPosition = new Vector2(-3.5f, -47.5f);
            Label(footer, title.font, ShopText.Get("Accessory"), 8).color = Color.Lerp(glow, Color.white, .55f);

            float width = detail ? 207 : 98;
            const float height = 148;
            paper.sizeDelta = new Vector2(width, height);
            face.anchorMin = face.anchorMax = face.pivot = new Vector2(.5f, .5f);
            face.localScale = Vector3.one;
            face.anchoredPosition = new Vector2(detail ? -45f : 3f, 0);
            if (detail)
            {
                right.rectTransform.anchorMin = right.rectTransform.anchorMax = right.rectTransform.pivot = new Vector2(.5f, .5f);
                right.rectTransform.anchoredPosition = new Vector2(35, 10);
                right.rectTransform.SetAsFirstSibling();
                right.gameObject.SetActive(true);
                right.color = baseColor;
                var backing = Child(paper, "DescriptionBacking");
                backing.sizeDelta = new Vector2(87, 130);
                backing.anchoredPosition = new Vector2(43, 0);
                backing.gameObject.AddComponent<Image>().color = new Color32(12, 12, 13, 255);
                backing.SetAsFirstSibling();
                var content = Child(paper, "AccessoryDescription");
                content.sizeDelta = new Vector2(78, 105);
                content.anchoredPosition = new Vector2(44, 6);
                var description = Label(content, title.font, def.Description, 10);
                description.alignment = TextAlignmentOptions.MidlineLeft;
                width = 208;
            }
            float scale = Mathf.Min(bounds.rect.width / width, bounds.rect.height / (detail ? 165 : height));
            paper.localScale = new Vector3(scale, scale, 1);
            foreach (var graphic in paper.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        private static Sprite Artwork(LorId id)
        {
            if (id == null) return null;
            var card = ItemXmlDataList.instance.GetCardItem(id, false);
            if (card == null || card.isError || string.IsNullOrEmpty(card.Artwork)) return null;
            if (LorId.IsModId(card.workshopID))
            {
                var custom = Singleton<CustomizingCardArtworkLoader>.Instance.GetSpecificArtworkSprite(card.workshopID, card.Artwork);
                if (custom != null) return custom;
            }
            return Singleton<AssetBundleManagerRemake>.Instance.LoadCardSprite(card.Artwork);
        }
    }
}
