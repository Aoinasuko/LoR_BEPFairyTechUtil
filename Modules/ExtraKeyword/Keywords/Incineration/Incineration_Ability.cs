namespace BEPKeywordSet
{
    public abstract class Incineration_Ability : DiceCardSelfAbilityBase
    {
        public abstract void OnIncinerate(BattleUnitModel owner, BattleDiceCardModel page);
    }
}
