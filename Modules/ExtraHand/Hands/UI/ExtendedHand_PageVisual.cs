using UnityEngine;

namespace BEPKeywordSet
{
    /// <summary>Drawing settings for a visible page. Each draw starts with the hand's XML tint and no number.</summary>
    public sealed class ExtendedHand_PageVisual
    {
        public BattleDiceCardUI Slot { get; }
        public Color Tint { get; set; }
        /// <summary>An optional number above the page, drawn using its owner's HP font.</summary>
        public int? Number { get; set; }

        internal ExtendedHand_PageVisual(BattleDiceCardUI slot) => Slot = slot;
    }
}
