using System;
using System.Linq;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.Record
{
    internal sealed class ResultButton : MonoBehaviour
    {
        private Button button;
        private TextMeshProUGUI label;

        internal static ResultButton Show(UIBattleResultPanel panel)
        {
            // Copy only the artwork and font. Cloning the native button also copies
            // its serialized controller and pointer callbacks that end the reception.
            var end = panel.GetComponentsInChildren<RectTransform>(true)
                .FirstOrDefault(child => child.name == "[Button]EndBattle");
            var frame = end ? end.Find("[Image]Frame")?.GetComponent<Image>() : null;
            var title = end ? end.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (!frame || !title)
            {
                Debug.LogWarning("[BEPFTU.Record] Could not locate the end button on the result panel.");
                return null;
            }

            var root = new GameObject("BEPFTU.SaveRecording", typeof(RectTransform));
            try
            {
                var rect = (RectTransform)root.transform;
                rect.SetParent(end.parent, false);
                rect.anchorMin = end.anchorMin;
                rect.anchorMax = end.anchorMax;
                rect.sizeDelta = new Vector2(400, 84);
                rect.anchoredPosition = end.anchoredPosition - Vector2.up * (end.rect.height * end.pivot.y + 58);
                var view = root.AddComponent<ResultButton>();
                view.Build(frame, title);
                return view;
            }
            catch (Exception error)
            {
                Destroy(root);
                Debug.LogError("[BEPFTU.Record] " + error);
                return null;
            }
        }

        private void Build(Image source, TextMeshProUGUI title)
        {
            var frame = gameObject.AddComponent<Image>();
            frame.sprite = source.sprite;
            frame.material = source.material;
            frame.type = source.type;
            frame.preserveAspect = true;
            button = gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.normalColor = source.color;
            colors.highlightedColor = new Color32(255, 232, 164, 255);
            colors.disabledColor = new Color32(148, 126, 97, 255);
            button.colors = colors;
            button.onClick.AddListener(Save);

            label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(transform, false);
            label.rectTransform.sizeDelta = new Vector2(320, 58);
            label.font = title.font;
            label.fontSharedMaterial = title.fontSharedMaterial;
            label.color = title.color;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSize = label.fontSizeMax = 30;
            label.fontSizeMin = 16;
            label.richText = false;
            label.raycastTarget = false;
            Refresh();
        }

        private void Save()
        {
            if (!Recorder.CanSave || UIAlarmPopup.instance.IsOpened()) return;
            if (Recorder.Save()) UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            Refresh();
        }

        // Finalizing the last frames may take longer than the result reveal animation.
        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            button.interactable = Recorder.CanSave;
            label.text = Recorder.IsSaved ? RecordText.T("保存済み", "Saved")
                : Recorder.Notice ?? RecordText.T("録画を保存", "Save recording");
        }

        internal void Close()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
