using LOR_DiceSystem;

namespace BEPKeywordSet
{
    public class BEPExtraDice_Coin : BEPExtraDice_Base
    {
        internal virtual bool Resonance => false;

        internal Coin_Event Toss(BattleDiceBehavior die, bool heads, int power, int basis) =>
            Coin_Scene.Record(die, heads, power, Resonance, basis);
    }

    public sealed class BEPExtraDice_ResonanceCoin : BEPExtraDice_Coin
    {
        internal override bool Resonance => true;
    }

    internal static class Coin_Die
    {
        internal static void SetDefinition(DiceBehaviour die, int power, bool resonance) =>
            DieDefinitions.Mark(die, resonance ? "BEPResonanceCoin" : "BEPCoin", power);

        internal static bool TryGet(DiceBehaviour die, out int power)
        {
            var coin = DieDefinitions.Find<BEPExtraDice_Coin>(die);
            power = coin?.Power ?? 0;
            return coin != null;
        }

        internal static bool IsCoin(DiceBehaviour die) => DieDefinitions.Find<BEPExtraDice_Coin>(die) != null;
        internal static bool IsResonance(DiceBehaviour die) => DieDefinitions.Find<BEPExtraDice_ResonanceCoin>(die) != null;
    }
}
