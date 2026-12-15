using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using BEPFTU.PageExplorationBattle;
using HarmonyLib;
using LOR_DiceSystem;

internal static class ExplorationBehaviorChecks
{
    // ExplorationChecks installs the script factory patches before passing in
    // the shipped page table. Use Ruina's actual action queues and callbacks.
    internal static void Run(ExplorationEffect[] effects)
    {
        ExplorationEffect Find(SpecialAction action) => effects.Single(e => e.Special == action);
        CheckClash(Find(SpecialAction.DestroyFirst), 0);
        CheckClash(Find(SpecialAction.DestroyHighest), 2);
        CheckWin(Find(SpecialAction.DestroyAttacks), false);
        CheckWin(Find(SpecialAction.DestroyRest), true);
        CheckReuse(Find(SpecialAction.Reuse));
        CheckAppendedDice(Find(SpecialAction.Rearguard), Find(SpecialAction.Mirror), Find(SpecialAction.Counterblow));
        CheckPileConditions();
        CheckPairedEffects(effects);
    }

    private static void CheckPileConditions()
    {
        var owner = new BattleUnitModel(1) { faction = Faction.Enemy };
        InitializeUnit(owner);
        var play = new BattlePlayingCardDataInUnitModel { owner = owner };
        var pile = owner.allyCardDetail;
        var page = new GeneratedCard { Id = 1, Dice = new[] { Die(BehaviourDetail.Slash, 3) } }.ToXml();
        pile.AddCardToDeck(Enumerable.Range(0, 5).Select(_ => BattleDiceCardModel.CreatePlayingCard(page)).ToList());
        bool Matches(EffectCondition condition) => ExplorationConditions.Matches(condition, play, null);

        pile.DrawCards(2);
        Program.Require(Matches(EffectCondition.LowHand) && !Matches(EffectCondition.LowDeck),
            "Two pages in hand and three in the deck should only satisfy LowHand.");
        pile.DrawCards(1);
        Program.Require(!Matches(EffectCondition.LowHand) && !Matches(EffectCondition.LargeHand) &&
            Matches(EffectCondition.LowDeck), "Drawing a third page should switch from LowHand to LowDeck.");
        pile.DrawCards(1);
        Program.Require(Matches(EffectCondition.LargeHand) && pile.GetHand().Count == 4 && pile.GetDeck().Count == 1,
            "LargeHand must read the updated hand without moving any pages.");
    }

    private static void CheckPairedEffects(ExplorationEffect[] effects)
    {
        ExplorationEffect Pair(Trigger when, EffectAction first, EffectAction second) =>
            effects.Single(e => e.When == when && e.Action == first && e.Then == second &&
                e.Condition == EffectCondition.None && e.Recollection == 0);

        // Applying a current-Scene buff queries the platform even in a battle
        // between guests. Skip only the achievement query outside Unity.
        var harmony = new Harmony("bep.fairytechutil.tests.paired-effects");
        try
        {
            harmony.Patch(AccessTools.Method(typeof(BattleUnitBufListDetail), "CheckAchievements"),
                prefix: new HarmonyMethod(typeof(ExplorationBehaviorChecks), nameof(SkipAchievements)));
            CheckResources(Pair(Trigger.Use, EffectAction.Draw, EffectAction.Light));
            CheckBuffPair(Pair(Trigger.Use, EffectAction.Strength, EffectAction.Endurance), false);
            CheckBuffPair(Pair(Trigger.Start, EffectAction.Strength, EffectAction.Protection), true);
        }
        finally { harmony.UnpatchSelf(); }
    }

    private static bool SkipAchievements() => false;

    private static BattlePlayingCardDataInUnitModel StartPair(ExplorationEffect effect)
    {
        var play = Start(effect);
        // A guest does not need the player's stage-specific gift history.
        play.owner.faction = Faction.Enemy;
        play.target.faction = Faction.Player;
        InitializeUnit(play.owner);
        return play;
    }

    internal static void InitializeUnit(BattleUnitModel unit)
    {
        var data = (UnitBattleDataModel)FormatterServices.GetUninitializedObject(typeof(UnitBattleDataModel));
        data.emotionDetail = new BattleUnitEmotionDetail(unit);
        AccessTools.Field(typeof(BattleUnitModel), "_unitData").SetValue(unit, data);
        unit.equipment.book = new BookModel(new BookXmlInfo
        {
            _id = 200001, EquipEffect = new BookEquipEffect { MaxPlayPoint = 5 }
        });
        unit.allyCardDetail.Init(new List<DiceCardXmlInfo>());
    }

    private static void CheckResources(ExplorationEffect effect)
    {
        var play = StartPair(effect);
        var pile = play.owner.allyCardDetail;
        var deck = new List<BattleDiceCardModel>
        {
            BattleDiceCardModel.CreatePlayingCard(play.card.XmlData),
            BattleDiceCardModel.CreatePlayingCard(play.card.XmlData)
        };
        pile.AddCardToDeck(deck);
        play.OnStartBattle();
        Program.Require(play.owner.PlayPoint == 0 && pile.GetHand().Count == 0 && pile.GetDeck().Count == 2,
            "Draw and Light triggered before the page was used.");
        play.OnUseCard();
        Program.Require(play.owner.PlayPoint == 1 && pile.GetHand().Single() == deck[1] &&
            pile.GetDeck().Single() == deck[0] && play.target.PlayPoint == 0,
            "Draw and Light must draw the top page and restore one Light to the user.");
    }

    private static void CheckBuffPair(ExplorationEffect effect, bool immediate)
    {
        var play = StartPair(effect);
        var buffs = play.owner.bufListDetail;
        var first = (KeywordBuf)effect.Action;
        var second = (KeywordBuf)effect.Then;
        bool Applied() =>
            (immediate ? buffs.GetActivatedBuf(first) : buffs.GetReadyBuf(first))?.stack == effect.Amount &&
            (immediate ? buffs.GetActivatedBuf(second) : buffs.GetReadyBuf(second))?.stack == effect.ThenAmount &&
            (immediate ? buffs.GetReadyBufList() : buffs.GetActivatedBufList()).Count == 0;

        play.OnStartBattle();
        Program.Require(immediate ? Applied() : buffs.GetActivatedBufList().Count == 0 && buffs.GetReadyBufList().Count == 0,
            "Incorrect Combat Start timing for " + effect.Action + " and " + effect.Then);
        play.OnUseCard();
        Program.Require(Applied() && play.target.bufListDetail.GetActivatedBufList().Count == 0 &&
            play.target.bufListDetail.GetReadyBufList().Count == 0,
            "Incorrect buff timing, target or stacks after use for " + effect.Action + " and " + effect.Then);
    }

    private static GeneratedDie Die(BehaviourDetail type, int max) =>
        new GeneratedDie { Detail = type, Min = 1, Max = max };

    private static BattlePlayingCardDataInUnitModel Play(BattleDiceCardModel page, BattleUnitModel owner, BattleUnitModel target)
    {
        page.owner = owner;
        var play = new BattlePlayingCardDataInUnitModel
        {
            card = page, owner = owner, target = target, earlyTarget = target,
            cardAbility = page.CreateDiceCardSelfAbilityScript()
        };
        if (play.cardAbility != null)
        {
            play.cardAbility.card = play;
            play.cardAbility.OnApplyCard();
        }
        play.ResetCardQueue();
        owner.currentDiceAction = play;
        return play;
    }

    private static BattlePlayingCardDataInUnitModel Start(ExplorationEffect effect, CardRange range = CardRange.Near)
    {
        var owner = new BattleUnitModel(1) { faction = Faction.Player };
        var target = new BattleUnitModel(2) { faction = Faction.Enemy };
        owner.breakDetail.breakLife = owner.MaxBreakLife;
        target.breakDetail.breakLife = target.MaxBreakLife;
        var attack = new GeneratedCard
        {
            Id = 1, Rarity = Rarity.Unique, Effect = effect, Range = range,
            Dice = new[] { Die(BehaviourDetail.Slash, 4), Die(BehaviourDetail.Hit, 6) }
        };
        var response = new GeneratedCard
        {
            Id = 2, Dice = new[] { Die(BehaviourDetail.Slash, 3), Die(BehaviourDetail.Guard, 7),
                Die(BehaviourDetail.Hit, 11), Die(BehaviourDetail.Penetrate, 5) }
        };
        Play(BattleDiceCardModel.CreatePlayingCard(response.ToXml()), target, owner);
        return Play(BattleDiceCardModel.CreatePlayingCard(attack.ToXml()), owner, target);
    }

    private static void CheckClash(ExplorationEffect effect, int destroyed)
    {
        var play = Start(effect);
        var opponent = play.target.currentDiceAction;
        var dice = opponent.GetDiceBehaviorList();
        play.OnStartParrying();
        Program.Require(dice[destroyed].DiceDestroyed && opponent.GetRemainingAbilityCount() == 3 &&
            play.GetRemainingAbilityCount() == 2, "Incorrect clash destruction for " + effect.Special);
        opponent.NextDice();
        Program.Require(opponent.currentBehavior == dice[destroyed == 0 ? 1 : 0],
            "Ruina did not skip the destroyed die for " + effect.Special);

        var protectedPlay = Start(effect);
        var protectedDie = protectedPlay.target.currentDiceAction.GetDiceBehaviorList()[destroyed];
        protectedDie.AddAbility(new DiceCardAbility_immuneDestory());
        protectedPlay.OnStartParrying();
        Program.Require(!protectedDie.DiceDestroyed, "Native destruction immunity was bypassed for " + effect.Special);
    }

    private static void CheckWin(ExplorationEffect effect, bool destroyAll)
    {
        var play = Start(effect);
        var opponent = play.target.currentDiceAction;
        play.OnStartParrying();
        Program.Require(opponent.GetRemainingAbilityCount() == 4, "Destruction triggered before winning the clash.");
        play.NextDice();
        opponent.NextDice();
        var dice = opponent.GetDiceBehaviorList();
        // Invoke the page's win hook directly. Dispatching a unit's other
        // win effects also requires the scene's emotion and gift systems.
        play.cardAbility.OnWinParryingAtk();
        Program.Require(!dice[0].DiceDestroyed && dice[1].DiceDestroyed == destroyAll && dice[2].DiceDestroyed &&
            dice[3].DiceDestroyed == destroyAll, "Wrong unused dice destroyed for " + effect.Special);
        opponent.NextDice();
        if (destroyAll)
        {
            Program.Require(opponent.currentBehavior == null, "A destroyed die remained playable.");
            return;
        }
        play.NextDice();
        play.cardAbility.OnWinParryingAtk();
        Program.Require(opponent.currentBehavior == dice[1] && opponent.GetRemainingAbilityCount() == 1 &&
            !dice[3].DiceDestroyed, "One play applied " + effect.Special + " twice.");
    }

    private static void CheckReuse(ExplorationEffect effect)
    {
        var play = Start(effect);
        play.NextDice();
        var first = play.currentBehavior;
        play.OnSucceedAttack(first);
        Program.Require(first.isBonusAttack && play.GetRemainingAbilityCount() == 1,
            "A hit should reuse the current die without adding another die to the queue.");
        // The one-sided and clash managers clear the requested bonus before the reroll.
        first.isBonusAttack = false;
        play.OnSucceedAttack(first);
        Program.Require(!first.isBonusAttack, "Reused die recursively requested another attack.");
        play.NextDice();
        play.OnSucceedAttack(play.currentBehavior);
        Program.Require(!play.currentBehavior.isBonusAttack, "Later hits reused a second die on the same play.");

        var later = Play(play.card, play.owner, play.target);
        later.NextDice();
        later.OnSucceedAttack(later.currentBehavior);
        Program.Require(later.currentBehavior.isBonusAttack, "A fresh play of the same card could no longer reuse a die.");

        var extra = later.card.CreateDiceCardSelfAbilityScript();
        extra.card = later;
        extra.OnSucceedAttack();
        later.currentBehavior.isBonusAttack = false;
        extra.OnSucceedAttack();
        Program.Require(later.currentBehavior.isBonusAttack, "Two reuse abilities consumed one shared bonus roll.");
        later.currentBehavior.isBonusAttack = false;
        extra.OnSucceedAttack();
        Program.Require(!later.currentBehavior.isBonusAttack, "An additional reuse ability could loop.");

        var ranged = Start(effect, CardRange.Far);
        ranged.NextDice();
        ranged.OnSucceedAttack(ranged.currentBehavior);
        Program.Require(ranged.currentBehavior.isBonusAttack, "Single-target ranged hits must allow Reuse.");
        var blocked = Start(effect);
        blocked.NextDice();
        blocked.currentBehavior.forbiddenBonusDice = true;
        blocked.OnSucceedAttack(blocked.currentBehavior);
        Program.Require(!blocked.currentBehavior.isBonusAttack, "Reuse ignored forbiddenBonusDice.");
        foreach (var range in new[] { CardRange.FarArea, CardRange.FarAreaEach })
        {
            var mass = Start(effect, range);
            mass.NextDice();
            mass.OnSucceedAreaAttack(mass.target);
            mass.OnSucceedAttack(mass.currentBehavior);
            Program.Require(!effect.FitsRange(range) && !mass.currentBehavior.isBonusAttack,
                "Mass attacks must not admit or trigger Reuse.");
        }
    }

    private static void CheckAppendedDice(ExplorationEffect rearguard, ExplorationEffect mirror, ExplorationEffect counter)
    {
        var defense = Start(rearguard);
        defense.OnUseCard();
        CheckLast(defense, BehaviourDetail.Guard, rearguard.Amount);
        var match = Start(mirror);
        match.OnStartParrying();
        CheckLast(match, BehaviourDetail.Slash, 11);
        var capped = Start(mirror);
        capped.target.currentDiceAction.AddDiceMaxValue(DiceMatch.NextDice, 20);
        capped.OnStartParrying();
        CheckLast(capped, BehaviourDetail.Slash, mirror.Amount);

        var loss = Start(counter);
        loss.NextDice();
        loss.cardAbility.OnLoseParrying();
        loss.NextDice();
        loss.cardAbility.OnLoseParrying();
        Program.Require(loss.GetRemainingAbilityCount() == 1, "Two losses must only add one counterblow.");
        loss.NextDice();
        Program.Require(loss.currentBehavior.Detail == BehaviourDetail.Hit && loss.currentBehavior.GetDiceMax() == counter.Amount,
            "Unexpected counterblow die.");

        void CheckLast(BattlePlayingCardDataInUnitModel play, BehaviourDetail detail, int max)
        {
            var dice = play.GetDiceBehaviorList();
            Program.Require(dice.Count == 3 && dice[2].card == play && dice.Select(d => d.Index).Distinct().Count() == 3 &&
                dice[2].Detail == detail && dice[2].GetDiceMin() == 1 && dice[2].GetDiceMax() == max &&
                play.card.GetBehaviourList().Count == 2, "Wrong temporary die appended for " + detail);
        }
    }
}
