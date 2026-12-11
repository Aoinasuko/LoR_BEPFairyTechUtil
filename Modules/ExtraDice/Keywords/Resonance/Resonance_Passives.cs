using System;
using UnityEngine;

namespace BEPKeywordSet
{
    /// <summary>Observe Resonance timings on an equipped passive, a playing page ability, or a coin die ability.</summary>
    public interface IResonanceListener
    {
        void OnResonanceEvent(Resonance_Context context);
    }

    internal static class Resonance_Passives
    {
        internal static void Notify(Resonance_Context context)
        {
            var owner = context.Owner;
            if (owner == null || owner.IsDead()) return;
            var passives = owner.passiveDetail?.PassiveList;
            if (passives == null || !passives.Exists(p => p is IResonanceListener && p.isActiavted)) return;
            // A listener may add or remove passives while handling the event.
            foreach (var passive in passives.ToArray())
            {
                if (owner.IsDead()) break;
                if (!(passive is IResonanceListener listener) || !passive.isActiavted || !passives.Contains(passive)) continue;
                try { listener.OnResonanceEvent(context); }
                catch (Exception error) { Debug.LogException(error); }
            }
        }
    }
}
