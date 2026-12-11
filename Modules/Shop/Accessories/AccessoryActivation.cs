using System;
using DeviceOfHermes;

namespace BEPLibraryShop
{
    // Each independent effect keeps its own allowance on the wearer's script instance.
    internal sealed class AccessoryActivation
    {
        private readonly Remainder remaining;
        private BattleUnitModel lastOwner;
        private int lastWave, lastScene;
        private bool running;

        internal AccessoryActivation(int perScene = -1)
        {
            remaining = new Remainder(perScene);
        }

        internal bool TryEnter(BattleUnitModel owner, out Activation activation, int chance = 100)
        {
            activation = default;
            if (running) return false;
            var stage = Singleton<StageController>.Instance;
            if (owner != lastOwner || stage.CurrentWave != lastWave || stage.RoundTurn != lastScene)
            {
                lastOwner = owner;
                lastWave = stage.CurrentWave;
                lastScene = stage.RoundTurn;
                remaining.Reset();
            }
            if (!remaining.Remains || (chance < 100 && UnityEngine.Random.Range(0, 100) >= chance))
                return false;

            remaining.Lose();
            running = true;
            activation = new Activation(this);
            return true;
        }

        // Executing the effect can synchronously trigger another combat callback.
        internal readonly struct Activation : IDisposable
        {
            private readonly AccessoryActivation activation;
            internal Activation(AccessoryActivation activation) { this.activation = activation; }
            public void Dispose() => activation.running = false;
        }
    }
}
