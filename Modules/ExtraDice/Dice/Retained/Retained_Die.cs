using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Retained_Die
    {
        private static ConditionalWeakTable<DiceBehaviour, object> definitions =
            new ConditionalWeakTable<DiceBehaviour, object>();
        private static readonly object Marker = new object();

        internal static void Unmark(DiceBehaviour die) => definitions.Remove(die);

        internal static void ClearDefinitions() => definitions = new ConditionalWeakTable<DiceBehaviour, object>();

        internal static bool IsRetained(DiceBehaviour die) => die != null && definitions.TryGetValue(die, out _);

        internal static void Mark(DiceBehaviour die) => definitions.GetValue(die, _ => Marker);

        // The game copies the XML die when it builds a battle die or deep-copies a page.
        [HarmonyPatch(typeof(DiceBehaviour), nameof(DiceBehaviour.Copy))]
        private static class Patch_Copy
        {
            private static void Postfix(DiceBehaviour __instance, DiceBehaviour __result)
            {
                if (IsRetained(__instance)) Mark(__result);
            }
        }
    }
}
