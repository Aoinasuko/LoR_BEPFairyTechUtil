using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Subtractive_Die
    {
        private static ConditionalWeakTable<DiceBehaviour, object> definitions = new ConditionalWeakTable<DiceBehaviour, object>();
        private static readonly object Marker = new object();

        internal static void Unmark(DiceBehaviour die) => definitions.Remove(die);

        internal static void ClearDefinitions() => definitions = new ConditionalWeakTable<DiceBehaviour, object>();
        internal static void Mark(DiceBehaviour die) => definitions.GetValue(die, _ => Marker);

        internal static bool IsSubtractive(DiceBehaviour die) =>
            die?.Type == BehaviourType.Atk && definitions.TryGetValue(die, out _);

        [HarmonyPatch(typeof(DiceBehaviour), nameof(DiceBehaviour.Copy))]
        private static class Patch_Copy
        {
            private static void Postfix(DiceBehaviour __instance, DiceBehaviour __result)
            {
                if (IsSubtractive(__instance)) Mark(__result);
            }
        }
    }
}
