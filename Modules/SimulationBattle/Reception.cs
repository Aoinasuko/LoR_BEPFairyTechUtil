using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameSave;
using HarmonyLib;
using UI;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    internal sealed class SparringStage : StageClassInfo
    {
        internal SephirahType Floor;
        internal int FloorLevel;
        internal readonly List<EmotionCardXmlInfo> Abnormalities = new List<EmotionCardXmlInfo>();
        internal readonly List<EmotionEgoXmlInfo> Ego = new List<EmotionEgoXmlInfo>();
        internal readonly List<UnitDataModel> Guests = new List<UnitDataModel>();
        internal readonly List<Vector2Int> Positions = new List<Vector2Int>();
        internal readonly Dictionary<int, BookModel> DetachedBooks = new Dictionary<int, BookModel>();

        internal void RegisterDetached(BookModel book)
        {
            book.instanceId = -1000000 - DetachedBooks.Count;
            DetachedBooks.Add(book.instanceId, book);
        }
    }

    internal static class Reception
    {
        internal const string StagePackage = Entry.PatchId;
        private static SparringStage session;
        private static bool opening;
        private static IDisposable importedResources;
        internal static SparringStage Stage => session;
        private static PlayHistoryModel originalHistory;
        private static PlayHistoryModel practiceHistory;
        private static StageClassInfo previousUIStage;
        private static readonly FieldInfo HistoryField = AccessTools.Field(typeof(LibraryModel), "_playHistory");
        private static readonly MethodInfo ShallowCopy = AccessTools.Method(typeof(object), "MemberwiseClone");

        internal static bool Active => session != null &&
            (opening || ReferenceEquals(Singleton<StageController>.Instance.GetStageModel()?.ClassInfo, session));
        internal static SephirahType Floor => Active ? session.Floor : SephirahType.None;
        internal static bool IsOpponent(BattleUnitModel unit) => unit?.faction == Faction.Enemy &&
            Active && session.Guests.Contains(unit.UnitData?.unitData);

        // Native succession slots store instance IDs. Some passives inspect donor books through
        // these single-book lookups. Keep the imported instances out of every inventory list.
        [HarmonyPatch]
        internal static class DetachedBookLookup
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var name in new[] { "GetBookByInstanceId", "GetAllBookByInstanceId", "GetBookByInstanceIdInAllBookEquiped" })
                    yield return AccessTools.Method(typeof(BookInventoryModel), name);
            }

            private static bool Prefix(int __0, ref BookModel __result)
            {
                if (__0 > -1000000) return true;
                // The trial worker reconstructs StageController from the combat snapshot.
                var stage = session ?? Singleton<StageController>.Instance.GetStageModel()?.ClassInfo as SparringStage;
                if (stage == null || !stage.DetachedBooks.TryGetValue(__0, out var book)) return true;
                __result = book;
                return false;
            }
        }

        internal static List<UnitDataModel> GetRoster(SephirahType floor)
        {
            var model = LibraryModel.Instance.GetOpenedFloorList().Find(x => x.Sephirah == floor);
            return model == null ? new List<UnitDataModel>() : model.GetUnitDataList()
                .Where(x => x != null && !x.IsLockUnit() && !x.isLockUnitForBluePrimary()).ToList();
        }

        internal static void Start(SephirahType floor)
        {
            if (Active) throw new InvalidOperationException("A sparring reception is already open.");
            var roster = GetRoster(floor);
            if (roster.Count == 0) throw new InvalidOperationException("No available librarians.");
            var libraryFloor = LibraryModel.Instance.GetFloor(floor);
            var stage = CreateStage(floor, libraryFloor.Level);
            CaptureRewards(stage);
            for (int i = 0; i < libraryFloor.appliedFormation.PostionList.Count; i++)
            {
                var source = libraryFloor.GetUnitByPosition(i);
                if (!roster.Contains(source)) continue;
                stage.Guests.Add(CopyUnit(source, stage));
                var pos = libraryFloor.GetFormationPosition(i).Pos;
                stage.Positions.Add(new Vector2Int(pos.x, pos.y));
            }
            if (stage.Guests.Count != roster.Count) throw new InvalidOperationException("The floor formation is incomplete.");
            StartImported(stage, null);
        }

        internal static SparringStage CreateStage(SephirahType floor, int level)
        {
            var floorName = TextDataModel.GetText("ui_" + floor.ToString().ToLowerInvariant() + "floor");
            var stage = new SparringStage
            {
                Floor = floor, FloorLevel = level, workshopID = StagePackage, _id = 1,
                stageName = TextDataModel.CurrentLanguage == "jp" ? "模擬戦・" + floorName : "Sparring: " + floorName,
                stageType = StageType.Invitation, floorNum = 1, _storyType = "None",
                // Native enemy emotion caps use stage chapter. Librarians on these two floors always cap at five.
                chapter = floor == SephirahType.Binah || floor == SephirahType.Hokma ? 5 : Mathf.Clamp(level, 1, 5)
            };
            stage.waveList.Add(new StageWaveInfo { availableNumber = 5, formationType = EnemyFormationType.AscendingOrder });
            return stage;
        }

        internal static void CaptureRewards(SparringStage stage)
        {
            for (int tier = 1; tier <= 3; tier++)
                stage.Abnormalities.AddRange(Singleton<EmotionCardXmlList>.Instance.GetDataList(stage.Floor, stage.FloorLevel, tier));
            if (stage.FloorLevel >= 6)
                stage.Ego.AddRange(Singleton<EmotionEgoXmlList>.Instance.GetDataList(stage.Floor).Where(x => !x.isLock));
        }

        internal static void StartImported(SparringStage stage, IDisposable composition)
        {
            if (session != null)
            {
                composition?.Dispose();
                throw new InvalidOperationException("A sparring reception is already open.");
            }
            session = stage;
            importedResources = composition;
            opening = true;
            try
            {
                originalHistory = LibraryModel.Instance.PlayHistory;
                practiceHistory = (PlayHistoryModel)ShallowCopy.Invoke(originalHistory, null);
                previousUIStage = UI.UIController.Instance.CurrentStageInfo;
                HistoryField.SetValue(LibraryModel.Instance, practiceHistory);
                UI.UIController.Instance.PrepareBattle(stage, new List<DropBookXmlInfo>());
            }
            catch
            {
                var controller = Singleton<StageController>.Instance;
                if (ReferenceEquals(controller.GetStageModel()?.ClassInfo, stage))
                    controller.battleState = StageController.BattleState.None;
                EndSession();
                throw;
            }
            finally { opening = false; }
        }

        internal static void EndSession()
        {
            if (session == null) return;
            EnemyRewardNotice.Clear();
            UnknownHandActions.Clear();
            TrialWorkerClient.Stop();
            if (practiceHistory != null && ReferenceEquals(LibraryModel.Instance.PlayHistory, practiceHistory))
                HistoryField.SetValue(LibraryModel.Instance, originalHistory);
            var ui = UI.UIController.Instance;
            if (ui != null && ReferenceEquals(ui.CurrentStageInfo, session)) ui.SetStageInfo(previousUIStage);
            FormationAccessories.Clear(session.DetachedBooks.Values);
            session.DetachedBooks.Clear();
            session = null;
            previousUIStage = null;
            originalHistory = practiceHistory = null;
            opening = false;
            var resources = importedResources;
            importedResources = null;
            resources?.Dispose();
        }

        // Native UnitDataModel.LoadFromSaveData reequips inventory books by instance ID. Copy the models
        // themselves so duplicate cards, workshop XML, and all four Purple Tear decks stay intact.
        private static UnitDataModel CopyUnit(UnitDataModel source, SparringStage stage)
        {
            var unit = new UnitDataModel(source.defaultBook.BookId, source.OwnerSephirah, source.isSephirah)
            {
                isSephirah = source.isSephirah, grade = source.grade, gender = source.gender,
                appearanceType = source.appearanceType, prefixID = source.prefixID, postfixID = source.postfixID,
                workshopSkin = source.workshopSkin, size = source.size, bonusHp = source.bonusHp,
                bonusBreak = source.bonusBreak, forceItemChangeLock = source.forceItemChangeLock
            };
            unit.SetCustomName(source.name);
            if (source.nameID >= 0) unit.SetNameId(source.nameID);
            unit.SetTempName(source.name);
            unit.SetCustomizingData(source.customizeData);
            unit.customizeData.SetCustomData(source.customizeData.UseCustomData);
            unit.customizeData.specialCustomID = source.customizeData.specialCustomID;
            unit.giftInventory.LoadFromSaveData(source.giftInventory.GetSaveData());
            unit.history.LoadFromSaveData(source.history.GetSaveData());
            if (source.battleDialogModel != null && unit.battleDialogModel != null)
                unit.battleDialogModel.LoadFromSaveData(source.battleDialogModel.GetSaveData());

            CopyBook(source.defaultBook, unit.defaultBook, stage);
            if (!ReferenceEquals(source.defaultBook, source.bookItem))
            {
                var equipped = new BookModel(source.bookItem.ClassInfo);
                CopyBook(source.bookItem, equipped, stage);
                unit.EquipBook(equipped, isEnemySetting: true, force: true);
            }
            var skin = source.GetCustomBookItemData();
            if (skin != null)
            {
                var appearance = new BookModel(skin.ClassInfo);
                CopyBook(skin, appearance, stage);
                unit.EquipCustomCoreBook(appearance);
            }
            return unit;
        }

        private static void CopyBook(BookModel source, BookModel destination, SparringStage stage)
        {
            // Native donors cannot receive other donor books. Give the recipient and its direct
            // donors their own ID space, including when opposing sides use the same local floor.
            var originals = source.GetEquipedBookList(origin: true);
            var copies = new Dictionary<BookModel, BookModel> { [source] = destination };
            foreach (var donor in originals) copies[donor] = new BookModel(donor.ClassInfo);
            var ids = new Dictionary<int, int>();
            foreach (var pair in copies)
            {
                stage.RegisterDetached(pair.Value);
                ids[pair.Key.instanceId] = pair.Value.instanceId;
            }
            foreach (var pair in copies) CopyBookData(pair.Key, pair.Value, ids);
        }

        private static int Remap(int id, Dictionary<int, int> ids) =>
            ids.TryGetValue(id, out var local) ? local : -1;

        private static void CopyBookData(BookModel source, BookModel destination, Dictionary<int, int> ids)
        {
            destination.SetCharacterName(source.GetCharacterName());
            destination.originData = CopyAttributions(source.originData, ids);
            destination.reservedData = CopyAttributions(source.reservedData, ids);
            var passives = destination.GetPassiveModelList();
            passives.Clear();
            foreach (var passive in source.GetPassiveModelList())
            {
                passives.Add(new PassiveModel(destination.instanceId)
                {
                    originpassive = passive.originpassive, originData = CopyPassive(passive.originData, ids),
                    reservedData = CopyPassive(passive.reservedData, ids)
                });
            }
            var decks = source.GetDeckAll_nocopy();
            for (int i = 0; i < decks.Count; i++)
            {
                var cards = destination.GetDeckAll_nocopy()[i].GetCardList_nocopy();
                cards.Clear();
                cards.AddRange(decks[i].GetAllCardList());
            }
            destination.ChangeDeck(source.GetCurrentDeckIndex());
            FormationComposition.CopyExtra(source, destination);
            FormationAccessories.Copy(source, destination);
        }

        private static BookModel.BookEquipedBookSavedData CopyAttributions(BookModel.BookEquipedBookSavedData source, Dictionary<int, int> ids)
        {
            return source == null ? null : new BookModel.BookEquipedBookSavedData
            {
                equipedPassiveBookInstanceId = Remap(source.equipedPassiveBookInstanceId, ids),
                equipedBookIdListInPassive = source.equipedBookIdListInPassive.Where(ids.ContainsKey).Select(id => ids[id]).ToList()
            };
        }

        private static PassiveModel.PassiveModelSavedData CopyPassive(PassiveModel.PassiveModelSavedData data, Dictionary<int, int> ids)
        {
            return data == null ? null : new PassiveModel.PassiveModelSavedData(data.currentpassive,
                Remap(data.receivepassivebookId, ids), Remap(data.givePassiveBookId, ids));
        }

        [HarmonyPatch(typeof(StageWaveModel), "Init")]
        private static class PrepareGuests
        {
            private static void Prefix(StageWaveModel __instance, StageModel stage)
            {
                if (!(stage.ClassInfo is SparringStage sparring)) return;
                // The native battle HUD draws enemy index zero in the bottom slot.
                foreach (var guest in sparring.Guests.OrderByDescending(unit => unit.isSephirah))
                {
                    var data = new UnitBattleDataModel(stage, guest) { IsAddedBattle = true };
                    data.Init();
                    __instance.UnitList.Add(data);
                }
            }

            private static void Postfix(StageWaveModel __instance, StageModel stage)
            {
                if (!(stage.ClassInfo is SparringStage sparring)) return;
                for (int i = 0; i < sparring.Positions.Count; i++)
                    __instance.SetFormationPosition(i, sparring.Positions[i]);
            }
        }

        [HarmonyPatch(typeof(StageController), "StartBattle")]
        private static class CopyPlayerParty
        {
            private static void Prefix(StageController __instance)
            {
                if (!Active) return;
                // The preparation screen can still change the player's equipment. Freeze it on deployment.
                foreach (var row in __instance.GetCurrentStageFloorModel().GetUnitBattleDataList())
                    row.unitData = CopyUnit(row.unitData, session);
                // Capture the final equipment and avoid starting a player for cancelled preparations.
                if (Harmony.GetAllPatchedMethods().Any(m => m.DeclaringType == typeof(BattleDiceCardUI) ||
                    m.DeclaringType == typeof(BattleUnitCardsInHandUI))) TrialWorkerClient.Warmup();
            }
        }

        [HarmonyPatch(typeof(StageController), "InitCommon")]
        private static class EnterAnotherReception
        {
            private static void Prefix(StageClassInfo stage)
            {
                if (session != null && !ReferenceEquals(stage, session)) EndSession();
            }
        }

        [HarmonyPatch(typeof(StageClassInfoList), "GetData", new[] { typeof(LorId) })]
        private static class CurrentStageLookup
        {
            private static bool Prefix(LorId id, ref StageClassInfo __result)
            {
                if (session == null || id != session.id) return true;
                __result = session;
                return false;
            }
        }

        [HarmonyPatch(typeof(UI.UIController), "BackBattlePrepare")]
        private static class CancelPreparation
        {
            private static bool Prefix(UI.UIController __instance)
            {
                if (!Active) return true;
                Singleton<StageController>.Instance.battleState = StageController.BattleState.None;
                EndSession();
                __instance.CallUIPhase(UIPhase.Sephirah);
                return false;
            }
        }

        [HarmonyPatch(typeof(StageController), "GameOver")]
        private static class FinishBattle
        {
            private static bool Prefix(StageController __instance, bool isbackbutton)
            {
                if (!Active) return true;
                __instance.battleState = StageController.BattleState.None;
                if (isbackbutton) EndSession();
                else EnemyRewardNotice.Clear();
                return false;
            }
        }

        [HarmonyPatch(typeof(UI.UIController), "OnClickGameEnd")]
        private static class LeaveResult
        {
            private static bool Prefix(UI.UIController __instance)
            {
                if (!Active) return true;
                EndSession();
                __instance.CallUIPhase(UIPhase.Sephirah);
                return false;
            }
        }

        [HarmonyPatch(typeof(UI.UIController), "OnUIPhaseTransition")]
        private static class ReturnToLibrary
        {
            private static void Prefix(UIPhase prev, UIPhase next)
            {
                if (Active && (prev == UIPhase.BattleSetting || prev == UIPhase.BattleResult) &&
                    (next == UIPhase.Invitation || next == UIPhase.Sephirah || next == UIPhase.Sepiroth))
                    EndSession();
            }
        }

        [HarmonyPatch(typeof(GameSceneManager), "ActivateTitleScene")]
        private static class ReturnToTitle
        {
            private static void Prefix() => EndSession();
        }

        [HarmonyPatch(typeof(StageController), "BonusRewardWithPopup")]
        private static class NoBonus
        {
            private static bool Prefix(LorId stageId) => stageId.packageId != StagePackage;
        }

        [HarmonyPatch]
        private static class PracticeProgress
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(StageController), "OnEnemyDropBookForAdded");
                yield return AccessTools.Method(typeof(SaveManager), "SavePlayData");
                yield return AccessTools.Method(typeof(PlatformManager), "UnlockAchievement");
                foreach (var name in new[] { "OnStageStart", "OnWaveStart", "OnWinWave", "OnEmotionLevelUp",
                    "OnSelectEmotionCard", "OnUseCard", "OnBreak", "OnGetGift" })
                    yield return AccessTools.Method(typeof(LibraryQuestManager), name);
            }
            private static bool Prefix() => !Active;
        }
    }
}
