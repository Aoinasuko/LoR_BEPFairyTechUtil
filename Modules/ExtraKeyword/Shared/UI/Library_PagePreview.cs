using DeviceOfHermes;
using HarmonyLib;
using UI;
using UnityEngine;

namespace BEPKeywordSet
{
    internal sealed class Library_PagePreview : MonoBehaviour
    {
        private enum Library_PreviewMode { None, Evolution, Choice }

        private static readonly AccessTools.FieldRef<UIOriginCardSlot, DiceCardItemModel> SlotModel =
            typeof(UIOriginCardSlot).FieldRefAccess<DiceCardItemModel>("_cardModel");

        private UIOriginCardSlot slot;
        private DiceCardItemModel source;
        private bool drawing;
        private bool hasEvolution, hasChoice;
        private Library_PreviewMode mode;
        private bool showingPreview;
        private bool needsRedraw;
        private LorId lastChoice;
        internal PageInscription_WorkbenchPreview Workbench { get; set; }

        internal static DiceCardItemModel GetPreviewModel(DiceCardItemModel source)
        {
            if (source?.ClassInfo == null) return null;
            var evolution = PageInscription_Adapter.EvolutionOf(source.ClassInfo);
            return evolution == null ? GetNextPreviewModel(source, null) : ResolveFace(source, evolution.Target);
        }

        internal static DiceCardItemModel GetNextPreviewModel(DiceCardItemModel source, LorId previous)
        {
            if (source?.ClassInfo == null) return null;
            var origin = source.GetID();
            if (!Page_Keywords.TryGetChoiceTarget(origin, out var id) || id == origin) return null;

            // Releasing Tab already showed the front. After the last alternate, start
            // again with the first alternate instead of previewing the front twice.
            if (previous != null && Page_Keywords.IsGenerated(origin)
                && Page_Keywords.TryGetNextGeneratedFace(previous, out var next) && next != origin)
                id = next;

            return ResolveFace(source, id);
        }

        private static DiceCardItemModel ResolveFace(DiceCardItemModel source, LorId id)
        {
            if (id == null || id == source.GetID()) return null;
            var page = ItemXmlDataList.instance.GetCardItem(id, true);
            return page?.Spec != null && !page.isError && page.id == id ? new DiceCardItemModel(page) : null;
        }

        internal void Bind(UIOriginCardSlot detail, DiceCardItemModel model, bool evolution, bool choice)
        {
            // The nested SetData draws the opposite face using the same renderer.
            if (drawing) return;
            if (Workbench != null) Workbench.Restore();
            if (!ReferenceEquals(source, model))
            {
                lastChoice = null;
                mode = Library_PreviewMode.None;
            }
            slot = detail;
            source = model;
            needsRedraw = true;
            showingPreview = false;
            hasEvolution = evolution;
            hasChoice = choice;
            enabled = hasEvolution || hasChoice;
        }

        private void OnDisable()
        {
            lastChoice = null;
            mode = Library_PreviewMode.None;
            needsRedraw = true;
        }

        private void LateUpdate()
        {
            var scene = GameSceneManager.Instance;
            bool inBattle = scene != null && scene.battleScene != null && scene.battleScene.gameObject.activeInHierarchy;
            Refresh(!inBattle && Input.GetKey(KeyCode.Tab));
        }

        internal void Refresh(bool held)
        {
            if (source == null || !ReferenceEquals(slot.CardModel, source)) return;
            var requested = Library_PreviewMode.None;
            if (held)
            {
                bool preferChoice = hasChoice && (!hasEvolution || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
                if (preferChoice) requested = Library_PreviewMode.Choice;
                else if (hasEvolution) requested = Library_PreviewMode.Evolution;
            }
            if (mode == requested && !needsRedraw) return;
            bool sameMode = mode == requested;
            mode = requested;
            needsRedraw = false;

            DiceCardItemModel face = null;
            if (mode == Library_PreviewMode.Evolution)
                face = GetPreviewModel(source);
            else if (mode == Library_PreviewMode.Choice)
            {
                // A native SetData refresh while Tab is still held repaints the same face.
                face = sameMode && lastChoice != null ? ResolveFace(source, lastChoice) : GetNextPreviewModel(source, lastChoice);
            }
            if (face == null && !showingPreview) return;

            drawing = true;
            try
            {
                if (Workbench != null) Workbench.ShowFace(face?.ClassInfo);
                else slot.SetData(face ?? source);
                showingPreview = face != null;
                if (showingPreview && mode == Library_PreviewMode.Choice) lastChoice = face.GetID();
            }
            finally
            {
                // Selection, inventory and deck actions must always see the original item.
                SlotModel(slot) = source;
                drawing = false;
            }
        }
    }
}
