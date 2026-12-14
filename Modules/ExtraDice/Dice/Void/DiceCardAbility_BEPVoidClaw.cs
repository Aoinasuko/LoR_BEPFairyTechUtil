using BEPKeywordSet;

public sealed class DiceCardAbility_BEPVoidClaw : DiceCardAbilityBase
{
    public override string[] Keywords => new[] { "BEPVoidDie" };

    public override void OnSucceedAttack(BattleUnitModel target)
    {
        if (target == null) return;
        var page = Coin_PageOverrides.SourcePage(behavior.TargetDice);
        if (page?.owner != target)
        {
            // For a one-sided hit only the targeted speed die's page is eligible.
            var slots = target.cardSlotDetail?.cardAry;
            int slot = card.targetSlotOrder;
            if (slots == null || slot < 0 || slot >= slots.Count) return;
            page = slots[slot];
        }
        if (page?.owner == target)
            DieChange.Apply(page, -1, ExtraDieType.Void, hit: owner.battleCardResultLog);
    }
}
