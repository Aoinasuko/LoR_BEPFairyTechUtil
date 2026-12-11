using System;
using System.Globalization;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal sealed class ShopQuantity : MonoBehaviour
    {
        private TMP_InputField input;
        private Button less, more;
        private Action changed;
        private int limit, escapeFrame = -1;
        internal int Amount { get; private set; }
        internal int Limit => limit;
        internal bool Valid => Amount > 0 && Amount <= limit;

        internal static ShopQuantity Create(RectTransform parent, Action changed)
        {
            var bar = ShopSkin.Box(parent, "BEPLibraryShop.SaleQuantity", 877, 925, 428, 54);
            bar.gameObject.SetActive(false);
            var quantity = bar.gameObject.AddComponent<ShopQuantity>();
            quantity.changed = changed;
            ShopSkin.Label(bar, ShopText.Get("SaleAmount"), 0, 0, 156, 54, 25,
                ShopSkin.Paper, TextAlignmentOptions.MidlineRight);
            quantity.less = ShopSkin.Action(bar, "Decrease", "-", 166, 0, 52, 54,
                () => quantity.Step(-1), out _);
            var box = ShopSkin.Box(bar, "Amount", 221, 2, 146, 50);
            box.gameObject.SetActive(false);
            var input = quantity.input = ShopSkin.TextField(box, 3, 3, TextAlignmentOptions.Center);
            input.characterValidation = TMP_InputField.CharacterValidation.Digit;
            input.keyboardType = TouchScreenKeyboardType.NumberPad;
            input.characterLimit = 10;
            // Pointer and keyboard can edit the field. Directional navigation uses the step buttons.
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.onValueChanged.AddListener(quantity.Edit);
            input.onEndEdit.AddListener(_ => {
                if (input.wasCanceled || Input.GetKeyDown(KeyCode.Escape)) quantity.escapeFrame = Time.frameCount;
            });
            box.gameObject.SetActive(true);
            quantity.more = ShopSkin.Action(bar, "Increase", "+", 370, 0, 52, 54,
                () => quantity.Step(1), out _);
            return quantity;
        }

        internal void ResetAmount(int available)
        {
            limit = available;
            Amount = 1;
            input.SetTextWithoutNotify("1");
            input.interactable = limit > 1;
            UpdateButtons();
        }

        private void Edit(string value)
        {
            bool numeric = long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long entered);
            Amount = numeric ? (int)Math.Min(entered, limit) : 0;
            if (numeric && entered > limit) input.SetTextWithoutNotify(Amount.ToString(CultureInfo.InvariantCulture));
            UpdateButtons();
            changed();
        }

        private void Step(int delta)
        {
            if (delta > 0 ? Amount >= limit : Amount <= 1) return;
            int next = delta > 0 ? Amount + 1 : Amount - 1;
            input.text = Mathf.Clamp(next, 1, limit).ToString(CultureInfo.InvariantCulture);
            if (UIControlManager.isControllerInput)
            {
                if (delta > 0 && !more.interactable && less.interactable) less.Select();
                if (delta < 0 && !less.interactable && more.interactable) more.Select();
            }
        }

        private void UpdateButtons()
        {
            less.interactable = Amount > 1 && limit > 1;
            more.interactable = Amount < limit;
        }

        internal void ConnectNavigation(Button confirm, Selectable selectedTile, Selectable bulk)
        {
            Selectable increment = more.interactable ? more : null;
            Selectable decrement = less.interactable ? less : null;
            if (increment == null && decrement == null)
            {
                confirm.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                return;
            }
            confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnLeft = increment ?? decrement, selectOnUp = selectedTile, selectOnDown = bulk };
            less.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnRight = increment ?? confirm, selectOnUp = selectedTile };
            more.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnLeft = decrement, selectOnRight = confirm, selectOnUp = selectedTile };
        }

        internal bool ConsumeEscape()
        {
            if (escapeFrame == Time.frameCount) return true;
            if (!input.isFocused) return false;
            escapeFrame = Time.frameCount;
            input.DeactivateInputField();
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == input.gameObject)
                events.SetSelectedGameObject(null);
            return true;
        }
    }
}
