using DeviceOfHermes;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class GroupCombat_PresentationPortrait
    {
        private static readonly AccessTools.FieldRef<BattleUnitInformationUI, RawImage> NativePortrait =
            typeof(BattleUnitInformationUI).FieldRefAccess<RawImage>("rawImg_portrait");
        private static readonly AccessTools.FieldRef<BattleUnitInformationUI, Image> NativeFrame =
            typeof(BattleUnitInformationUI).FieldRefAccess<Image>("img_PortraitFrame");
        private static readonly AccessTools.FieldRef<BattleUnitInformationUI, Color> Ally =
            typeof(BattleUnitInformationUI).FieldRefAccess<Color>("colorAlly");
        private static readonly AccessTools.FieldRef<BattleUnitInformationUI, Color> Enemy =
            typeof(BattleUnitInformationUI).FieldRefAccess<Color>("colorEnemy");
        private readonly RawImage portrait;
        private readonly Image frame, team;
        internal readonly RectTransform Root;

        internal GroupCombat_PresentationPortrait(Transform parent, float side)
        {
            Root = (RectTransform)new GameObject("Opponent", typeof(RectTransform)).transform;
            Root.SetParent(parent, false);
            Root.sizeDelta = new Vector2(side, side);
            var panel = SingletonBehavior<BattleManagerUI>.Instance.ui_unitInformation;
            // The stock mask crops the render texture's transparent margins to the face and upper body.
            var mask = Object.Instantiate(NativePortrait(panel).GetComponentInParent<Mask>(), Root);
            var crop = mask.rectTransform;
            crop.anchorMin = crop.anchorMax = crop.pivot = new Vector2(0.5f, 0.5f);
            crop.anchoredPosition = Vector2.zero;
            crop.localScale = Vector3.one * (side / NativeFrame(panel).rectTransform.rect.height);
            portrait = mask.GetComponentInChildren<RawImage>(true);
            foreach (var image in mask.GetComponentsInChildren<Image>(true))
                if (image != mask.graphic) team = image;

            var rim = (RectTransform)new GameObject("Portrait frame", typeof(RectTransform)).transform;
            rim.SetParent(Root, false);
            rim.anchorMin = rim.anchorMax = rim.pivot = crop.pivot;
            rim.anchoredPosition = Vector2.zero;
            rim.sizeDelta = Root.sizeDelta;
            frame = rim.gameObject.AddComponent<Image>();
            frame.raycastTarget = false;
            foreach (var child in Root.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = parent.gameObject.layer;
        }

        internal void Bind(BattleUnitModel unit)
        {
            var panel = SingletonBehavior<BattleManagerUI>.Instance.ui_unitInformation;
            portrait.texture = SingletonBehavior<UICharacterRenderer>.Instance.GetRenderTextureByIndex(unit.UnitData.TextureIndex);
            frame.sprite = UISpriteDataManager.instance.PortraitFrame[(int)unit.faction];
            if (team != null) team.color = unit.faction == Faction.Player ? Ally(panel) : Enemy(panel);
        }
    }
}
