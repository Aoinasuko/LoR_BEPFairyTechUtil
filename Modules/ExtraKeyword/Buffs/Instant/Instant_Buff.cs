using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    public sealed class Instant_Buff : BattleUnitBuf
    {
        private static readonly ConditionalWeakTable<SpeedDice, Instant_Buff> dice =
            new ConditionalWeakTable<SpeedDice, Instant_Buff>();

        internal int enemySlot = -1;
        internal SpeedDice rolledDie;
        protected override string keywordId => "BEPInstant";
        protected override string keywordIconId => keywordId;
        public override BufPositiveType positiveType => BufPositiveType.Positive;

        public static void AddNextScene(BattleUnitModel owner, int amount)
        {
            if (owner?.bufListDetail == null || amount <= 0) return;
            // Hermes GetReadyBuf reads the later GetReadyReadyBufList queue.
            var queued = owner.bufListDetail.GetReadyBufList()?.Find(b => b is Instant_Buff && !b.IsDestroyed());
            if (queued == null)
                owner.bufListDetail.AddReadyBuf(new Instant_Buff { stack = amount });
            else
                queued.stack += amount;
        }

        internal static Instant_Buff Active(BattleUnitModel owner) => owner.GetBuf<Instant_Buff>();

        internal static Instant_Buff Source(SpeedDice die)
        {
            Instant_Buff buff;
            return die != null && dice.TryGetValue(die, out buff) && !buff.IsDestroyed() ? buff : null;
        }

        internal static bool Blocks(BattleUnitModel unit, int slot, BattleDiceCardModel card)
        {
            var result = unit?.speedDiceResult;
            if (card == null || result == null || slot < 0 || slot >= result.Count) return false;
            var buff = Source(result[slot]);
            // Instant-use pages resolve directly without being set on a speed die.
            return buff != null && card.GetSpec().Ranged != CardRange.Instance && card.GetCost() > buff.stack;
        }

        public override int SpeedDiceNumAdder() => 1;
        public override void OnRollSpeedDice() =>
            rolledDie = _owner.speedDiceResult.Find(die => Source(die) == this);
        public override void OnRoundEndTheLast() => Destroy();

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.GetSpeedDiceRule))]
        private static class Patch_MarkAddedDie
        {
            private static void Postfix(BattleUnitModel unit, SpeedDiceRule __result)
            {
                var buff = Active(unit);
                if (buff == null || __result.speedDiceList.Count == 0) return;
                // The rule constructs new dice in order. The unit sorts these same objects after rolling.
                var extra = __result.speedDiceList[__result.speedDiceList.Count - 1];
                dice.GetValue(extra, _ => buff);
            }
        }
    }
}
