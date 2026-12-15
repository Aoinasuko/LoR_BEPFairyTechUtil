using LOR_DiceSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Coin_Flip : MonoBehaviour
    {
        private Image face, coin;
        private TextMeshProUGUI deltaText, printedRange, largeValue;
        private Image[] nativeFaces;
        private Sprite[] overrides;
        private Graphic roulette;
        private float rouletteAlpha, diameter, spinAge, deltaAge;
        private Transform numberLayout;
        private Transform numberFront, numberBack;
        private Vector3 frontScale, backScale, largeScale;
        private Vector3 frontPosition, backPosition;
        private Canvas sourceCanvas;
        private CanvasGroup sourceGroup;
        private bool scalingNumbers, spreadDigits;
        private object roll;
        private DiceBehaviour definition;
        private DieStyle coinStyle;
        private Coin_Event rollEvent;
        private int? nativeResult;
        private bool bonusLanded;
        internal Coin_Event ShownEvent { get; private set; }
        private bool settled, rangeWasEnabled;

        internal object Roll => roll;
        internal bool IsRolling => roll != null && !settled;
        private Image DisplayFace => coinStyle == null ? face : coin;
        internal RectTransform Anchor => DisplayFace.rectTransform;
        internal bool VisibleForImpact => isActiveAndEnabled && DisplayFace != null && DisplayFace.gameObject.activeInHierarchy &&
            sourceCanvas != null && sourceCanvas.isActiveAndEnabled && sourceCanvas.rootCanvas.isActiveAndEnabled &&
            (sourceGroup == null || !sourceGroup.enabled || sourceGroup.alpha > .001f);

        internal static Coin_Flip Bind(Component slot, Image face, TMP_FontAsset font, TextMeshProUGUI printedRange,
            Transform numberFront, Transform numberBack, params Image[] nativeFaces)
        {
            var flip = slot.GetComponent<Coin_Flip>();
            if (flip != null) return flip;
            flip = slot.gameObject.AddComponent<Coin_Flip>();
            flip.face = face;
            flip.nativeFaces = nativeFaces;
            flip.overrides = new Sprite[nativeFaces.Length];
            flip.numberLayout = printedRange != null ? numberFront : null;
            flip.numberFront = numberFront;
            flip.numberBack = numberBack;
            flip.printedRange = printedRange;
            var canvases = slot.GetComponentsInParent<Canvas>(true);
            flip.sourceCanvas = canvases.Length > 0 ? canvases[0] : null;
            var groups = slot.GetComponentsInParent<CanvasGroup>(true);
            flip.sourceGroup = groups.Length > 0 ? groups[0] : null;
            var disk = new GameObject("Coin", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            flip.coin = disk.GetComponent<Image>();
            flip.coin.raycastTarget = false;
            flip.coin.rectTransform.SetParent(face.rectTransform, false);
            var text = new GameObject("Coin power", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            flip.deltaText = text.GetComponent<TextMeshProUGUI>();
            flip.deltaText.rectTransform.SetParent(face.rectTransform, false);
            if (font != null) flip.deltaText.font = font;
            flip.deltaText.raycastTarget = false;
            flip.deltaText.alignment = TextAlignmentOptions.Center;
            flip.deltaText.fontStyle = FontStyles.Bold;
            flip.deltaText.enableWordWrapping = false;
            flip.deltaText.outlineColor = new Color32(27, 19, 28, 255);
            flip.deltaText.outlineWidth = .24f;
            disk.SetActive(false);
            text.SetActive(false);
            return flip;
        }

        internal void Preview(DiceBehaviour die)
        {
            if (roll == null && ReferenceEquals(definition, die)) return;
            ResetSlot();
            definition = die;
            coinStyle = DieDefinitions.CoinStyle(die);
            var bounds = face.rectTransform.rect;
            diameter = Mathf.Max(1f, Mathf.Min(bounds.width, bounds.height));
            deltaText.rectTransform.sizeDelta = new Vector2(diameter * 2.5f, diameter * .7f);
            deltaText.fontSize = diameter * .47f;
            // Other animations still need coin power, large results and the resonance HUD.
            if (coinStyle == null) return;
            coin.rectTransform.sizeDelta = Vector2.one * (diameter * .64f);
            coin.rectTransform.anchoredPosition = Vector2.zero;
            for (int i = 0; i < nativeFaces.Length; i++)
            {
                var image = nativeFaces[i];
                overrides[i] = image.overrideSprite != image.sprite ? image.overrideSprite : null;
                image.overrideSprite = Coin_Faces.Clear;
            }
            coin.sprite = Coin_Faces.Side(definition.Detail, coinStyle, true, false);
            coin.rectTransform.localScale = Vector3.one;
            coin.gameObject.SetActive(true);
        }

        internal void Begin(object key)
        {
            if (key == null || ReferenceEquals(roll, key)) return;
            var die = key is BattleCardBehaviourResult log ? log.behaviourRawData : ((BattleDiceBehavior)key).behaviourInCard;
            Preview(die);
            roll = key;
            Coin_Presentation.TryForRoll(key, out rollEvent);
            if (printedRange != null)
            {
                rangeWasEnabled = printedRange.enabled;
                printedRange.enabled = false;
            }
            if (coinStyle == null) return;
            coin.rectTransform.sizeDelta = Vector2.one * (diameter * .82f);
            spinAge = 0f;
            Spin();
        }

        internal void ShowOutcome(Coin_Event outcome)
        {
            if (!IsRolling) return;
            if (outcome == null)
            {
                // A purely visual flip keeps the native result and never affects resonance.
                if (coinStyle != null && !Coin_Die.IsCoin(definition)) Settle(true, null);
                return;
            }
            ShownEvent = rollEvent = outcome;
            Settle(outcome.Heads, AwaitingBonus ? outcome.Printed : outcome.Delta);
            if (AwaitingBonus && !nativeResult.HasValue)
            {
                int value = roll is BattleCardBehaviourResult entry ? entry.resultDiceValue : ((BattleDiceBehavior)roll).DiceResultValue;
                PaintValue(value);
            }
            Coin_ScoreHud.Reveal(outcome, Anchor);
        }

        private bool AwaitingBonus => !bonusLanded && rollEvent != null && rollEvent.Heads && rollEvent.Resonance && rollEvent.Bonus > 0;

        internal int StageValue(int value)
        {
            if (!AwaitingBonus) return value;
            nativeResult = value;
            return Mathf.Max(0, rollEvent.BaseBeforeBonus);
        }

        internal void OnResonanceArrival(Coin_Event outcome)
        {
            if (!ReferenceEquals(ShownEvent, outcome) || !AwaitingBonus) return;
            bonusLanded = true;
            if (nativeResult.HasValue) PaintValue(nativeResult.Value);
            PopDelta(outcome.Bonus);
        }

        internal void SetImpactScale(Coin_Event outcome, float scale)
        {
            if (!ReferenceEquals(ShownEvent, outcome)) return;
            if (!scalingNumbers)
            {
                if (scale <= 1f) return;
                if (numberFront != null) frontScale = numberFront.localScale;
                if (numberBack != null) backScale = numberBack.localScale;
                // Focus-view tens and units are separate images. Expand their spacing about their center.
                spreadDigits = printedRange == null && numberFront != null && numberBack != null &&
                    numberFront.parent == numberBack.parent && numberFront.gameObject.activeSelf && numberBack.gameObject.activeSelf;
                if (spreadDigits)
                {
                    frontPosition = numberFront.localPosition;
                    backPosition = numberBack.localPosition;
                }
                largeScale = largeValue != null ? largeValue.rectTransform.localScale
                    : new Vector3(numberLayout == null ? 1f : Mathf.Sign(numberLayout.localScale.x), 1f, 1f);
                scalingNumbers = true;
            }
            if (numberFront != null) numberFront.localScale = frontScale * scale;
            if (numberBack != null) numberBack.localScale = backScale * scale;
            if (spreadDigits && numberFront != null && numberBack != null)
            {
                var shift = (frontPosition - backPosition) * ((scale - 1f) * .5f);
                numberFront.localPosition = frontPosition + shift;
                numberBack.localPosition = backPosition - shift;
            }
            if (largeValue != null) largeValue.rectTransform.localScale = largeScale * scale;
            scalingNumbers = scale > 1f;
        }

        private void PaintValue(int value)
        {
            var simple = GetComponent<BattleSimpleActionUI_Dice>();
            if (simple != null) simple.SetDiceValue(true, value);
            else GetComponent<BattleFocusActionUI_Dice>()?.SetFinalValue(value, definition);
        }

        internal void HideRoulette(Graphic native)
        {
            if (coinStyle == null || roll == null || settled || native == null || roulette == native) return;
            roulette = native;
            rouletteAlpha = native.canvasRenderer.GetAlpha();
            native.canvasRenderer.SetAlpha(0f);
        }

        private void Settle(bool heads, int? delta)
        {
            if (roll == null || settled) return;
            settled = true;
            if (coinStyle != null)
            {
                coin.sprite = Coin_Faces.Side(definition.Detail, coinStyle, heads, true);
                coin.rectTransform.localScale = Vector3.one;
            }
            if (delta.HasValue) PopDelta(delta.Value);
        }

        private void PopDelta(int delta)
        {
            deltaAge = 0f;
            deltaText.text = Coin_Presentation.Signed(delta);
            deltaText.color = delta < 0 ? new Color32(255, 163, 147, 255) : delta > 0 ? new Color32(255, 225, 150, 255) : new Color32(213, 229, 235, 255);
            deltaText.gameObject.SetActive(true);
            UpdateDelta();
        }

        internal void ShowLargeValue(int value)
        {
            if (largeValue == null)
            {
                largeValue = Instantiate(deltaText, face.rectTransform);
                largeValue.name = "Coin value";
                largeValue.enableAutoSizing = true;
                largeValue.fontSizeMin = 1f;
                largeValue.fontSizeMax = diameter * .48f;
            }
            largeValue.rectTransform.anchoredPosition = Vector2.zero;
            largeValue.rectTransform.sizeDelta = new Vector2(diameter * .95f, diameter * .65f);
            largeValue.rectTransform.localScale = new Vector3(numberLayout == null ? 1f : Mathf.Sign(numberLayout.localScale.x), 1f, 1f);
            largeValue.color = Color.white;
            largeValue.text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            largeValue.gameObject.SetActive(true);
        }

        internal void HideLargeValue()
        {
            if (largeValue != null) largeValue.gameObject.SetActive(false);
        }

        internal void ResetSlot()
        {
            if (definition == null) return;
            if (scalingNumbers) SetImpactScale(ShownEvent, 1f);
            if (coinStyle != null)
                for (int i = 0; i < nativeFaces.Length; i++)
                    if (nativeFaces[i].overrideSprite == Coin_Faces.Clear) nativeFaces[i].overrideSprite = overrides[i];
            if (roulette != null) roulette.canvasRenderer.SetAlpha(rouletteAlpha);
            if (roll != null && printedRange != null) printedRange.enabled = rangeWasEnabled;
            roulette = null;
            coin.gameObject.SetActive(false);
            deltaText.gameObject.SetActive(false);
            HideLargeValue();
            roll = null;
            definition = null;
            coinStyle = null;
            ShownEvent = null;
            rollEvent = null;
            nativeResult = null;
            bonusLanded = false;
            settled = false;
        }

        private void Spin()
        {
            float turn = Mathf.Cos(spinAge * (2f * Mathf.PI * 7.25f));
            coin.sprite = Coin_Faces.Side(definition.Detail, coinStyle, turn >= 0, true);
            coin.rectTransform.localScale = new Vector3(Mathf.Max(.07f, Mathf.Abs(turn)), 1f, 1f);
        }

        private void UpdateDelta()
        {
            float progress = Mathf.Clamp01(deltaAge / .42f);
            if (progress >= 1f) { deltaText.gameObject.SetActive(false); return; }
            deltaText.rectTransform.anchoredPosition = Vector2.up * diameter * (.60f + .42f * progress);
            // The game flips the world HUD at the root and counter-flips only its numbers.
            float sign = numberLayout == null ? 1f : Mathf.Sign(numberLayout.localScale.x);
            deltaText.rectTransform.localScale = new Vector3(sign, 1f, 1f);
            deltaText.alpha = (1f - progress) * (1f + .45f * progress);
        }

        private void LateUpdate()
        {
            if (roll == null) return;
            if (Time.timeScale <= 0f) return;
            if (!settled && coinStyle != null)
            {
                // Brief enemy rolls still show both faces while the battle camera is in slow motion.
                spinAge += Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime);
                Spin();
            }
            else if (deltaText.gameObject.activeSelf)
            {
                deltaAge += Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime * .67f);
                UpdateDelta();
            }
        }

        private void OnDisable() => ResetSlot();
    }
}
