using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    public static partial class DiceUtilities
    {
        private static readonly ConditionalWeakTable<DiceBehaviour, object> ExternalDieTypes =
            new ConditionalWeakTable<DiceBehaviour, object>();

        /// <summary>Check the current battle die for a counter or another special die type.</summary>
        public static bool IsNonStandardDie(BattleDiceBehavior die)
        {
            var definition = die?.behaviourInCard;
            if (definition == null) return false;
            // Ruina resolves a counter's attack/defense role from its detail during a clash.
            // Its actual type stays Standby, even in the same keep queue as normal defense dice.
            // Built-in details are contiguous from Slash (0) through None.
            return (definition.Type != BehaviourType.Atk && definition.Type != BehaviourType.Def) ||
                (uint)definition.Detail > (uint)BehaviourDetail.None ||
                Retained_Die.IsRetained(definition) || Subtractive_Die.IsSubtractive(definition) ||
                Coin_Die.IsCoin(definition) || Linked_Die.IsLinked(definition) || Guaranteed_Die.IsGuaranteed(definition) ||
                Void_Die.IsVoid(definition) || ExternalDieTypes.TryGetValue(definition, out _);
        }

        /// <summary>Identify a mod's custom die definition and its future native copies as nonstandard.</summary>
        public static void MarkNonStandardDie(DiceBehaviour definition)
        {
            if (definition != null) ExternalDieTypes.GetOrCreateValue(definition);
        }

        [HarmonyPatch(typeof(DiceBehaviour), nameof(DiceBehaviour.Copy))]
        private static class Patch_CopyNonStandardDie
        {
            private static void Postfix(DiceBehaviour __instance, DiceBehaviour __result)
            {
                if (ExternalDieTypes.TryGetValue(__instance, out _)) MarkNonStandardDie(__result);
            }
        }
    }
}
