using System;
using System.Collections.Generic;
using System.Linq;
using LOR_DiceSystem;
using UI;
using UnityEngine;

namespace InscribedReceptions
{
    internal static class ChallengeRun
    {
        private static readonly System.Random Random = new System.Random();
        private static List<LorId> guests;
        private static List<DiceCardXmlInfo> pages;
        private static StageWaveModel scoredWave;
        private static string result;
        private static string endReason;

        internal static int Wins { get; private set; }
        internal static int Best => ChallengeRecord.Best;
        internal static bool IsStage(StageClassInfo stage) => stage != null && stage.workshopID == Entry.PackageId && stage._id == 1;
        internal static string Title => Entry.Text("Title", "Endless Inscriptions");
        internal static string Score => string.Format(Entry.Text("Score", "Wins {0}  /  Best {1}"), Wins, Best);

        internal static StageClassInfo Preview()
        {
            var stage = new StageClassInfo
            {
                workshopID = Entry.PackageId, _id = 1, stageName = Title,
                stageType = StageType.Invitation, chapter = 7, floorNum = 1,
                _storyType = "None"
            };
            var wave = new ChallengeWaveInfo(1);
            var example = Singleton<StageClassInfoList>.Instance.GetData(2)?.waveList.FirstOrDefault()?.enemyUnitIdList.FirstOrDefault();
            if (example != null) wave.enemyUnitIdList.Add(example);
            stage.waveList.Add(wave);
            return stage;
        }

        internal static bool TryStart(out string error)
        {
            error = null;
            try
            {
                guests = FindGuests();
                if (guests.Count == 0)
                    throw new InvalidOperationException(Entry.Text("NoGuests", "No eligible guests were found."));
                var stage = Preview();
                Wins = 0;
                scoredWave = null;
                result = null;
                endReason = null;
                stage.waveList[0] = NextWave();
                UI.UIController.Instance.PrepareBattle(stage, new List<DropBookXmlInfo>());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[InscribedReceptions] " + ex);
                var controller = Singleton<StageController>.Instance;
                if (IsStage(controller.GetStageModel()?.ClassInfo))
                {
                    controller.battleState = StageController.BattleState.None;
                    BattleDecks.Clear();
                }
                error = Entry.Text("StartFailed", "Could not start the challenge.") + " " + ex.Message;
                return false;
            }
        }

        private static List<LorId> FindGuests()
        {
            // Ordinary humanoid guests do not depend on a boss map, stage manager or scripted phase change.
            // Keep each enemy's own skin, key page, name and resistances together.
            var ids = Singleton<StageClassInfoList>.Instance.GetAllDataList()
                .Where(s => s.id.IsBasic() && s.stageType == StageType.Invitation && s.chapter >= 1 && s.chapter <= 4)
                .SelectMany(s => s.waveList).Where(w => string.IsNullOrEmpty(w.managerScript))
                .SelectMany(w => w.enemyUnitIdList).Distinct();
            var enemies = Singleton<EnemyUnitClassInfoList>.Instance;
            var books = Singleton<BookXmlList>.Instance;
            return ids.Where(id =>
            {
                var enemy = enemies.GetData(id);
                if (enemy == null || !id.IsBasic() || enemy.isUnknown || enemy.retreat ||
                    enemy.gender == Gender.Creature || enemy.gender == Gender.EGO ||
                    !string.IsNullOrEmpty(enemy.AiScript) || enemy.bookId == null || enemy.bookId.Count == 0) return false;
                return enemy.bookId.All(b =>
                {
                    var book = books.GetData(new LorId(b), false);
                    return book != null && book.EquipEffect.Hp > 0 && book.EquipEffect.Hp <= 150 &&
                           !book.categoryList.Contains(BookCategory.DeckFixed);
                });
            }).ToList();
        }

        private static StageWaveInfo NextWave()
        {
            var wave = new ChallengeWaveInfo(Wins + 1);
            int count = wave.GuestCount;
            var available = new List<LorId>(guests);
            for (int i = 0; i < count; i++)
            {
                if (available.Count == 0) available.AddRange(guests);
                int picked = Random.Next(available.Count);
                wave.enemyUnitIdList.Add(available[picked]);
                available.RemoveAt(picked);
            }
            return wave;
        }

        internal static void ConfigureGuests(StageWaveModel wave, StageWaveInfo info)
        {
            var challenge = info as ChallengeWaveInfo;
            challenge?.ConfigureParty(wave.UnitList, Random);
        }

        internal static void ConfigureReinforcement(StageController controller, UnitBattleDataModel guest)
        {
            var stage = controller.GetStageModel();
            if (guest.unitData.bookItem is ChallengeBook) return;
            var challenge = stage.ClassInfo.waveList[controller.CurrentWave - 1] as ChallengeWaveInfo;
            // The wave's assigned guests already occupy its Speed III slots.
            challenge?.Configure(guest, Random, false);
        }

        internal static List<DiceCardXmlInfo> RandomDeck()
        {
            var deck = new List<DiceCardXmlInfo>(9);
            try
            {
                for (int i = 0; i < 9; i++) deck.Add(EnemyPages.RandomCard(Random, pages));
                return deck;
            }
            catch
            {
                EnemyPages.Release(deck);
                throw;
            }
        }

        internal static void PrepareCards()
        {
            pages = EnemyPages.EligibleCards();
            if (pages.Count == 0)
                throw new InvalidOperationException(Entry.Text("NoCards", "No eligible combat pages were found."));
        }

        internal static void CompleteWave(StageController controller)
        {
            var stage = controller.GetStageModel();
            if (!IsStage(stage?.ClassInfo)) return;
            var current = controller.GetCurrentWaveModel();
            if (!current.IsUnavailable() || current == scoredWave) return;
            scoredWave = current;
            bool survivors = stage.GetFrontAvailableFloor() != null;
            if (survivors)
            {
                Wins++;
                if (Wins > Best) ChallengeRecord.Save(Wins);
            }
            // A mutual wipe ends in defeat. A remaining wave also gives the native result screen that verdict.
            var info = survivors ? NextWave() : new StageWaveInfo { availableNumber = 5 };
            var next = new StageWaveModel();
            try
            {
                next.Init(stage, info);
            }
            catch (Exception error)
            {
                // Native EndBattle can still finish the reception if a guest supplied by a mod
                // fails to initialize. Retain the wins already earned in this run.
                BattleDecks.Release(next);
                Debug.LogError("[InscribedReceptions] " + error);
                endReason = Entry.Text("NextActFailed", "The challenge ended because the next act could not be prepared.");
                return;
            }
            stage.ClassInfo.waveList.Add(info);
            stage.waveList.Add(next);
        }

        internal static void Advance(StageController controller, ref int index)
        {
            var stage = controller.GetStageModel();
            if (index != 2 || !IsStage(stage?.ClassInfo) || stage.waveList.Count != 2 ||
                !stage.waveList[0].IsUnavailable()) return;
            // The native wave picker has a fixed number of slots. Keep only the incoming wave;
            // the StageModel and its floors continue to hold all surviving librarians and emotions.
            BattleDecks.Release(stage.waveList[0]);
            stage.waveList.RemoveAt(0);
            stage.ClassInfo.waveList.RemoveAt(0);
            scoredWave = null;
            index = 1;
        }

        internal static void Finish()
        {
            result = Title + "\n" + Score + (endReason == null ? "" : "\n" + endReason);
        }

        internal static void ShowResult()
        {
            if (result == null || UIAlarmPopup.instance == null) return;
            var message = result;
            result = null;
            UIAlarmPopup.instance.SetAlarmText(message);
        }
    }
}
