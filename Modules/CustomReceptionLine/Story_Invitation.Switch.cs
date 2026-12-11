using UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BEPFTU.CustomReceptionLine
{
    internal sealed partial class Story_Invitation
    {
        private Button storyReturn;
        private UICustomSelectable urbanMythControl;
        private bool storyDirectionalInput;

        private Button BuildChapterSwitch(RectTransform title, string name, UnityAction action)
        {
            var offset = line.ButtonOffset;
            float diameter = line.ButtonSize;
            float focusSize = diameter + 13.33f;
            var button = IconButton(title, name, offset.x, offset.y, diameter, action);
            bool normal = title == chapterTitle;
            if (normal) urbanMythControl = title.GetComponentInParent<UIStoryProgressIconSlot>().Selectable;
            else storyReturn = button;
            var source = urbanMythControl.transform.Find("[Xbox]SelectablePanelHighlightFrame").GetComponent<Image>();
            var frame = Art(button.transform, "FocusFrame", source.sprite, 0, 0, focusSize, focusSize, source.color);
            frame.type = source.type;
            frame.gameObject.SetActive(false);
            button.gameObject.AddComponent<Story_ChapterSwitch>().Bind(button, frame.gameObject,
                normal ? urbanMythControl : null, directional =>
                {
                    storyDirectionalInput = directional;
                    if (directional && !normal && storyCamera != null && storyCamera.isActiveAndEnabled)
                        FocusStoryNode((RectTransform)title.parent);
                });
            return button;
        }

        private void ConnectStoryControls(UICustomSelectable target, Selectable forward)
        {
            target.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = storyReturn, selectOnDown = storyReturn, selectOnRight = forward
            };
            storyReturn.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = target, selectOnUp = target };
        }
    }
}
