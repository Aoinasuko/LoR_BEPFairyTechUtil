using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Void_Die
    {
        private sealed class Original
        {
            internal readonly int Min, Max;
            internal readonly string Script, Desc;

            internal Original(DiceBehaviour die)
            {
                Min = die.Min;
                Max = die.Dice;
                Script = die.Script;
                Desc = die.Desc;
            }
        }

        private static ConditionalWeakTable<DiceBehaviour, Original> definitions =
            new ConditionalWeakTable<DiceBehaviour, Original>();

        internal static void ClearDefinitions() => definitions = new ConditionalWeakTable<DiceBehaviour, Original>();
        internal static bool IsVoid(DiceBehaviour die) => die != null && definitions.TryGetValue(die, out _);

        internal static void Mark(DiceBehaviour die)
        {
            definitions.GetValue(die, d => new Original(d));
            die.Min = die.Dice = 1;
            die.Script = die.Desc = "";
        }

        internal static void Unmark(DiceBehaviour die)
        {
            if (!definitions.TryGetValue(die, out var original)) return;
            definitions.Remove(die);
            die.Min = original.Min;
            die.Dice = original.Max;
            die.Script = original.Script;
            die.Desc = original.Desc;
        }

        [HarmonyPatch(typeof(DiceBehaviour), nameof(DiceBehaviour.Copy))]
        private static class Patch_Copy
        {
            private static void Postfix(DiceBehaviour __instance, DiceBehaviour __result)
            {
                if (definitions.TryGetValue(__instance, out var original))
                    definitions.Add(__result, original);
            }
        }
    }
}
