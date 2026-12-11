using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;

namespace InscribedReceptions
{
    internal static class BattleDecks
    {
        private static readonly Dictionary<BookModel, List<DiceCardXmlInfo>> decks =
            new Dictionary<BookModel, List<DiceCardXmlInfo>>();
        private static readonly Dictionary<StageWaveModel, List<BookModel>> waveBooks =
            new Dictionary<StageWaveModel, List<BookModel>>();

        internal static void Assign(StageWaveModel wave, UnitDataModel unit)
        {
            if (decks.ContainsKey(unit.bookItem)) return;
            decks.Add(unit.bookItem, ChallengeRun.RandomDeck());
            if (!waveBooks.TryGetValue(wave, out var books)) waveBooks.Add(wave, books = new List<BookModel>());
            books.Add(unit.bookItem);
        }

        internal static bool TryGet(BookModel book, out List<DiceCardXmlInfo> cards)
        {
            return decks.TryGetValue(book, out cards);
        }

        internal static void Release(StageWaveModel wave)
        {
            if (!waveBooks.TryGetValue(wave, out var books)) return;
            foreach (var book in books)
            {
                if (!decks.TryGetValue(book, out var cards)) continue;
                decks.Remove(book);
                EnemyPages.Release(cards);
            }
            waveBooks.Remove(wave);
        }

        internal static void Clear()
        {
            decks.Clear();
            waveBooks.Clear();
            EnemyPages.Clear();
        }
    }

    [HarmonyPatch(typeof(UnitBattleDataModel), "CreateUnitBattleDataByEnemyUnitId")]
    internal static class BattleGuestDrops
    {
        // Includes mid-act summons, which don't pass through StageWaveModel.Init.
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(StageModel stage, UnitBattleDataModel __result)
        {
            if (ChallengeRun.IsStage(stage.ClassInfo)) __result?.unitData.DropTable.Clear();
        }
    }

    [HarmonyPatch(typeof(StageWaveModel), "Init")]
    internal static class BattleWaveDecks
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(StageWaveModel __instance, StageModel stage, StageWaveInfo waveInfo)
        {
            if (!ChallengeRun.IsStage(stage.ClassInfo)) return;
            ChallengeRun.ConfigureGuests(__instance, waveInfo);
            foreach (var guest in __instance.UnitList) BattleDecks.Assign(__instance, guest.unitData);
        }
    }

    [HarmonyPatch(typeof(StageController), "CreateEnemyUnit")]
    internal static class BattleGuestReinforcements
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(StageController __instance, UnitBattleDataModel unitBattleData)
        {
            if (!ChallengeRun.IsStage(__instance.GetStageModel()?.ClassInfo)) return;
            ChallengeRun.ConfigureReinforcement(__instance, unitBattleData);
            BattleDecks.Assign(__instance.GetCurrentWaveModel(), unitBattleData.unitData);
        }
    }

    [HarmonyPatch]
    internal static class BattleGuestBook
    {
        private static MethodBase[] TargetMethods()
        {
            // Preview, battle creation and alternate-deck passives all consult the guest's BookModel.
            return new MethodBase[]
            {
                AccessTools.Method(typeof(BookModel), "GetCardListFromCurrentDeck"),
                AccessTools.Method(typeof(BookModel), "GetCardListFromAllDeck"),
                AccessTools.Method(typeof(BookModel), "GetCardListByIndex")
            };
        }

        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(BookModel __instance, ref List<DiceCardXmlInfo> __result)
        {
            if (!BattleDecks.TryGet(__instance, out var cards)) return true;
            __result = new List<DiceCardXmlInfo>(cards);
            return false;
        }
    }

    [HarmonyPatch(typeof(StageController), "InitCommon")]
    internal static class BattleNewStage
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(StageClassInfo stage)
        {
            BattleDecks.Clear();
            if (ChallengeRun.IsStage(stage)) ChallengeRun.PrepareCards();
        }
    }
}
