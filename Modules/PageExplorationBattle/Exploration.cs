using System;
using System.Collections.Generic;
using System.Linq;
using BEPFTU.Base;
using GameSave;
using HarmonyLib;
using UI;
using UnityEngine;
using Random = System.Random;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.PageExplorationBattle
{
    public sealed class Entry : ModInitializer
    {
        internal const string PatchId = ModPaths.PackageId + ".pageexplorationbattle";
        internal static bool Ready { get; private set; }

        public override void OnInitializeMod()
        {
            if (Ready) return;
            var harmony = new Harmony(PatchId);
            try
            {
                harmony.PatchAll(typeof(Entry).Assembly);
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                Singleton<Mod.ModContentManager>.Instance.AddErrorLog("[BEPFTU.PageExplorationBattle] " + error);
                return;
            }
            // An invalid new roll table must not disable already acquired pages.
            try
            {
                ExplorationGenerator.Initialize();
                Ready = true;
            }
            catch (Exception error)
            {
                Singleton<Mod.ModContentManager>.Instance.AddErrorLog("[BEPFTU.PageExplorationBattle] " + error);
            }
        }
    }

    public static class MenuActions
    {
        public static bool IsAvailable() => Entry.Ready && !Reception.Active && UI.UIController.Instance != null &&
            UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah;

        public static void Toggle()
        {
            if (!IsAvailable()) return;
            try
            {
                if (Exploration.Active) Exploration.Exit(true);
                else Exploration.Enter();
            }
            catch (Exception error) { ExplorationUI.Report(error); }
        }
    }

    internal static class Exploration
    {
        private static readonly string[] Chapters = { "", "あらぬ噂", "都市怪談", "都市伝説", "都市疾病", "都市悪夢", "都市の星", "不純物" };
        private static readonly Random Random = new Random();
        private static List<GeneratedGuest> guests;
        private static bool awarded;
        internal static LibrarySession Session { get; private set; }
        internal static bool Active => ExplorationServices.Active;
        internal static int CoreCount => Session?.Data.Books.Count ?? 0;
        internal static int CardCount => Session?.Data.TotalCards ?? 0;
        internal static string DangerName(int danger) => Chapters[danger];

        internal static void Enter()
        {
            if (Session != null) return;
            LimbusKeywordFilter.Install();
            var session = new LibrarySession(ExplorationSave.Read());
            Session = session;
            try
            {
                session.Switch(true);
                session.Populate(Random);
                Save();
                ShowFloor(session.PreviousFloor, null);
            }
            catch
            {
                Restore(session, true);
                throw;
            }
        }

        private static void ShowFloor(SephirahType floor, UnitDataModel selection)
        {
            var ui = UI.UIController.Instance;
            if (!LibraryModel.Instance.GetOpenedSephirahList().Contains(floor)) floor = SephirahType.Keter;
            var units = LibraryModel.Instance.GetFloor(floor).GetUnitDataList();
            ui.SetSelectedItem(null);
            ui.SetSelectedUnit(selection != null && units.Contains(selection) ? selection : units.First(x => !x.IsLockUnit()));
            ui.SetCurrentSephirah(floor);
            ui.CallUIPhase(UIPhase.Sephirah);
        }

        internal static void Exit(bool refresh)
        {
            var session = Session;
            if (session == null) return;
            // Keep a failed manual exit open to allow retry. A title transition
            // must always put the native library back, even if the disk is full.
            try { Save(); }
            catch (Exception error) when (!refresh) { Debug.LogError(error); }
            Restore(session, refresh);
        }

        private static void Restore(LibrarySession session, bool refresh)
        {
            session.Switch(false);
            session.CardXml.Clear();
            Session = null;
            guests = null;
            session.RestoreBattle();
            ExplorationUI.Close();
            if (!refresh) return;
            UI.UIController.Instance.SetStageInfo(session.PreviousStage);
            ShowFloor(session.PreviousFloor, session.PreviousUnit);
        }

        internal static void Save()
        {
            Session.Capture();
            Session.Switch(false);
            try { ExplorationSave.Write(Session.Data); }
            finally { Session.Switch(true); }
        }

        internal static void Start(int danger)
        {
            if (!Active || Reception.Active || guests != null || danger < 1 || danger > 7) return;
            Save();
            try
            {
                awarded = false;
                bool boss = Session.Data.BossReady(danger);
                guests = ExplorationGenerator.CreateEncounter(danger, boss, Random, Session.Data.NextId);
                Reception.Start(danger, boss, guests.Select(Session.Guest).ToList());
            }
            catch
            {
                EndBattle();
                throw;
            }
        }

        // Opening the preparation screen (and backing out) keeps the boss ready.
        // Commit once on actual battle entry, including a subsequent loss or retreat.
        internal static void BattleStarted()
        {
            if (!Active || guests == null || !Session.Data.ConsumeBoss(guests[0])) return;
            try { Save(); }
            catch (Exception error) { ExplorationUI.Report(error); }
        }

        internal static List<string> Win(List<BookDropResult> rewards)
        {
            var lines = new List<string>();
            if (!Active || guests == null || awarded) return lines;
            awarded = true;
            var data = Session.Data;
            bool unlocked = data.RecordVictory(guests[0]);
            int previousBooks = data.Books.Count, previousCards = data.Cards.Count;
            int points = data.Award(guests, guests[0].Book.Danger, ExplorationServices.DepositAndSave != null,
                out int missedBooks, out int missedCards);
            foreach (var book in data.Books.Skip(previousBooks))
            {
                var model = Session.AddBook(book);
                rewards.Add(new BookDropResult { id = model.BookId, itemType = DropItemType.Equip, number = 1, bookInstanceId = model.instanceId });
            }
            foreach (var row in data.Cards.Skip(previousCards))
            {
                var id = Session.CardXml[row.Page.Id].id;
                Singleton<InventoryModel>.Instance.AddCard(id, row.Copies);
                for (int i = 0; i < row.Copies; i++)
                    rewards.Add(new BookDropResult { id = id, itemType = DropItemType.Card, number = 1 });
            }
            data.PendingPoints = checked(data.PendingPoints + points);
            if (points > 0) lines.Add("獲得PP  " + points);
            if (unlocked) lines.Add(DangerName(guests[0].Book.Danger) + "  BOSS出現");
            if (missedBooks + missedCards > 0)
                lines.Add($"所持上限のため未獲得  コア {missedBooks}枚・バトル {missedCards}枚");
            try { Save(); }
            catch (Exception error)
            {
                Debug.LogError(error);
                lines.Add("保存に失敗しました。図書館で再試行します。");
            }
            return lines;
        }

        internal static void EndBattle()
        {
            guests = null;
            if (!Active) return;
            Session.ClearUnowned();
            try { Save(); }
            catch (Exception error) { ExplorationUI.Report(error); }
        }

        internal static void OfferSale(List<BookModel> books, List<LorId> cards, bool bulk)
        {
            if (Active && !Reception.Active) PageSale.Offer(Session, books, cards, bulk);
        }

        [HarmonyPatch(typeof(GameSceneManager), nameof(GameSceneManager.ActivateTitleScene))]
        private static class ReturnToTitle
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix() => Exit(false);
        }

        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.SavePlayData))]
        private static class BlockCampaignAutosave
        {
            [HarmonyPriority(Priority.First)]
            private static bool Prefix() => !Active;
        }

        [HarmonyPatch(typeof(UI.UIController), nameof(UI.UIController.OnUIPhaseTransition))]
        private static class SaveEdits
        {
            private static void Postfix(UIPhase prev, UIPhase next)
            {
                if (!Active || Reception.Active || next != UIPhase.Sephirah ||
                    (prev != UIPhase.Librarian && prev != UIPhase.Main_ItemList && prev != UIPhase.Librarian_CardList)) return;
                try { Save(); }
                catch (Exception error) { ExplorationUI.Report(error); }
            }
        }
    }
}
