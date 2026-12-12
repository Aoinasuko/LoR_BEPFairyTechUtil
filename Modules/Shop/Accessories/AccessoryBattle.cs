using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPLibraryShop
{
    /// <summary>One script instance per participating unit and accessory in a reception.</summary>
    public abstract class AccessoryEffect
    {
        public BattleUnitModel Owner { get; internal set; }

        /// <summary>First appearance of the equipped unit during this reception.</summary>
        public virtual void OnReceptionStart() { }
        public virtual void OnWaveStart() { }
        public virtual void OnRoundStart() { }
        public virtual void OnUsePage(BattlePlayingCardDataInUnitModel page) { }
        public virtual void BeforeRollDice(BattleDiceBehavior die) { }
        public virtual void OnHit(BattleDiceBehavior die, BattleUnitModel target) { }
        public virtual void OnClashWin(BattleDiceBehavior die, BattleUnitModel target) { }
        public virtual void OnClashLose(BattleDiceBehavior die, BattleUnitModel target) { }
        public virtual void OnDiscard(BattleDiceCardModel page) { }
        /// <summary>Actual HP lost in a survived hit or status tick. Attacker can be null.</summary>
        public virtual void OnTakeDamage(BattleUnitModel attacker, int damage) { }
        /// <summary>Adjust base attack damage before the native damage calculation.</summary>
        public virtual int ModifyIncomingAttack(BattleUnitModel attacker, int damage) => damage;
        /// <summary>Pure bonus to starting and maximum HP. Use wearer; Owner is unbound for this query.</summary>
        public virtual int GetMaxHpBonus(UnitDataModel wearer) => 0;
    }

    internal static class AccessoryBattle
    {
        // ClearResources may be called between waves. Keep the reception state with the
        // native stage; only bindings to the replaced BattleUnitModels are wave-local.
        private static readonly ConditionalWeakTable<StageModel, Dictionary<UnitDataModel, Dictionary<LorId, AccessoryEffect>>>
            Receivers = new ConditionalWeakTable<StageModel, Dictionary<UnitDataModel, Dictionary<LorId, AccessoryEffect>>>();
        private static readonly Dictionary<BattleUnitModel, AccessoryEffect> Active = new Dictionary<BattleUnitModel, AccessoryEffect>();
        private static readonly HashSet<AccessoryEffect> startedThisWave = new HashSet<AccessoryEffect>();
        private static IList<BattleUnitModel> waveRoster;
        private static StageModel waveStage;
        private static bool initialized;

        internal static void Initialize()
        {
            EnemyDeckAccessories.Reload();
            if (initialized) return;
            StageEvents.BeforeWaveStart += WaveStart;
            StageEvents.OnRoundStart += RoundStart;
            StageEvents.OnUseCard += UsePage;
            StageEvents.BeforeRollDice += BeforeRoll;
            StageEvents.OnCleanup += ClearWave;
            initialized = true;
        }

        internal static AccessoryDef Equipped(BattleUnitModel unit) =>
            Resolve(unit?.UnitData?.unitData?.bookItem, unit?.faction == Faction.Enemy);

        private static AccessoryDef Resolve(BookModel book, bool enemy)
        {
            if (book == null) return null;
            return enemy && !SparringAccessories.IsCopy(book)
                ? EnemyDeckAccessories.Find(book.ClassInfo?.DeckId)
                : ShopEconomy.Equipped(book);
        }

        // The hand trial process only needs the pure stat scripts. Loading the save or
        // rebuilding accessory catalogs there would touch unrelated inventory and mods.
        private static ConditionalWeakTable<BookModel, AccessoryEffect> TrialStats = null;

        internal static IEnumerable<(FieldInfo Field, object Value)> TrialState()
        {
            var result = new ConditionalWeakTable<BookModel, AccessoryEffect>();
            foreach (var unit in BattleObjectManager.instance.GetList())
            {
                var book = unit?.UnitData?.unitData?.bookItem;
                if (book == null || result.TryGetValue(book, out _)) continue;
                var stats = Equipped(unit)?.Script.Stats;
                if (stats != null) result.Add(book, stats);
            }
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            yield return (typeof(AccessoryBattle).GetField(nameof(Active), flags), Active);
            yield return (typeof(AccessoryBattle).GetField(nameof(TrialStats), flags), result);
        }

        internal static AccessoryEffect Stats(UnitDataModel wearer)
        {
            var book = wearer.bookItem;
            if (book == null) return null;
            if (TrialStats != null)
                return TrialStats.TryGetValue(book, out var stats) ? stats : null;
            return Resolve(book, wearer.EnemyUnitId != LorId.None)?.Script.Stats;
        }

        // Sparring can bypass the normal game-over cleanup when the player leaves.
        internal static void EndSparring()
        {
            if (waveStage?.ClassInfo?.workshopID != SparringAccessories.StagePackage) return;
            Receivers.Remove(waveStage);
            ClearWave();
        }

        private static void ClearWave()
        {
            Active.Clear();
            startedThisWave.Clear();
            waveRoster = null;
            waveStage = null;
        }

        private static void WaveStart()
        {
            ClearWave();
            waveStage = Singleton<StageController>.Instance.GetStageModel();
            if (waveStage == null) return;
            waveRoster = BattleObjectManager.instance.GetList();
            foreach (var unit in BattleObjectManager.instance.GetAliveList())
                Bind(unit);
        }

        private static void Bind(BattleUnitModel unit)
        {
            if (Active.ContainsKey(unit)) return;
            try
            {
                var accessory = Equipped(unit);
                if (accessory == null) return;
                var wearer = unit.UnitData.unitData;
                var receivers = Receivers.GetOrCreateValue(waveStage);
                if (!receivers.TryGetValue(wearer, out var scripts))
                    receivers.Add(wearer, scripts = new Dictionary<LorId, AccessoryEffect>());
                bool first = !scripts.TryGetValue(accessory.Id, out var effect);
                if (first)
                {
                    effect = accessory.Script.Create();
                    scripts.Add(accessory.Id, effect);
                }
                if (effect.Owner != null) Active.Remove(effect.Owner);
                effect.Owner = unit;
                Active[unit] = effect;
                if (first) effect.OnReceptionStart();
                if (startedThisWave.Add(effect)) effect.OnWaveStart();
            }
            catch (Exception ex) { Hermes.Say("[BEPLibraryShop] Accessory wave start: " + ex, MessageLevel.Error); }
        }

        [HarmonyPatch(typeof(BattleObjectManager), nameof(BattleObjectManager.RegisterUnit))]
        private static class Reinforcement
        {
            private static void Postfix(BattleObjectManager __instance, BattleUnitModel unit)
            {
                // Native Init_only replaces the roster before registering a new wave's units.
                // Initial units are bound together by Hermes; later reinforcements bind on arrival.
                if (ReferenceEquals(__instance.GetList(), waveRoster)) Bind(unit);
            }
        }

        private static void RoundStart()
        {
            foreach (var unit in BattleObjectManager.instance.GetAliveList())
            {
                if (!Active.TryGetValue(unit, out var effect)) continue;
                try { effect.OnRoundStart(); }
                catch (Exception ex) { Report(effect, ex); }
            }
        }

        private static void UsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (page?.card == null || page.isKeepedCard) return;
            var effect = For(page.owner);
            try { effect?.OnUsePage(page); }
            catch (Exception ex) { Report(effect, ex); }
        }

        private static void BeforeRoll(BattleDiceBehavior die)
        {
            var effect = For(die?.card?.owner);
            try { effect?.BeforeRollDice(die); }
            catch (Exception ex) { Report(effect, ex); }
        }

        internal static AccessoryEffect For(BattleUnitModel unit) =>
            unit != null && Active.TryGetValue(unit, out var effect) ? effect : null;

        internal static void Report(AccessoryEffect effect, Exception error) =>
            Hermes.Say("[BEPLibraryShop] " + effect.GetType().FullName + ": " + error, MessageLevel.Error);
    }
}
