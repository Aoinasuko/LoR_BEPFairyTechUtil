using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Coin_Die
    {
        private sealed class Definition
        {
            internal int Power;
            internal bool Resonance;
        }

        private static ConditionalWeakTable<DiceBehaviour, Definition> definitions =
            new ConditionalWeakTable<DiceBehaviour, Definition>();

        internal static void Unmark(DiceBehaviour die) => definitions.Remove(die);

        internal static void ClearDefinitions() => definitions = new ConditionalWeakTable<DiceBehaviour, Definition>();

        internal static void Mark(DiceBehaviour die, int power) => SetDefinition(die, power, false);

        internal static void SetDefinition(DiceBehaviour die, int power, bool resonance)
        {
            var definition = definitions.GetValue(die, _ => new Definition());
            definition.Power = power;
            definition.Resonance = resonance;
        }

        internal static bool TryGet(DiceBehaviour die, out int power)
        {
            if (die != null && definitions.TryGetValue(die, out var definition))
            {
                power = definition.Power;
                return true;
            }
            power = 0;
            return false;
        }

        internal static bool IsCoin(DiceBehaviour die) => TryGet(die, out _);
        internal static bool IsResonance(DiceBehaviour die) =>
            die != null && definitions.TryGetValue(die, out var definition) && definition.Resonance;

        [HarmonyPatch(typeof(DiceBehaviour), nameof(DiceBehaviour.Copy))]
        private static class Patch_Copy
        {
            private static void Postfix(DiceBehaviour __instance, DiceBehaviour __result)
            {
                if (definitions.TryGetValue(__instance, out var definition))
                    SetDefinition(__result, definition.Power, definition.Resonance);
            }
        }
    }
}
