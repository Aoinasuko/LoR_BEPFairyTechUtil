using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    /// <summary>A value snapshot for an optional mod's hand-action preview.</summary>
    public sealed class HandActionState
    {
        public readonly ReadOnlyCollection<LorId> Hand;
        public readonly int Light, MaximumLight, ReservedLight, Stagger, Round;
        public readonly float Health;
        internal HandActionState(BattleUnitModel owner, List<BattleDiceCardModel> cards)
        {
            Hand = cards.Select(c => c.GetID()).ToList().AsReadOnly();
            Light = owner.PlayPoint;
            ReservedLight = owner.cardSlotDetail.ReservedPlayPoint;
            MaximumLight = owner.cardSlotDetail.GetMaxPlayPoint();
            Stagger = owner.breakDetail.breakGauge;
            Health = owner.hp;
            Round = Singleton<StageController>.Instance.RoundTurn;
        }
    }

    public sealed class HandActionEffect
    {
        public int Draw, Light, Stagger;
        public bool Discard;
        internal bool Exile;
        public LorId Face;
        public int? CostAfter;
        public float DiceValueDelta;
        // Exact physical gains/losses from isolated execution. LostPages omits the
        // selected card, whose removal is already described by Discard.
        public LorId[] GainedPages, LostPages;
        // Other effects in approximate damage-equivalent units. Zero is neutral.
        public float Utility;
    }

    public static class SimulationHandActions
    {
        internal sealed class Provider
        {
            internal string Id;
            internal Func<HandActionState, int, HandActionEffect> Preview;
            internal Func<BattleUnitModel, BattleDiceCardModel, bool> Execute;
        }
        internal static readonly Dictionary<string, Provider> Providers = new Dictionary<string, Provider>(StringComparer.Ordinal);

        /// <summary>Return null from preview when unavailable. Execute runs only on the chosen physical page.</summary>
        public static void Register(string id, Func<HandActionState, int, HandActionEffect> preview,
            Func<BattleUnitModel, BattleDiceCardModel, bool> execute)
        {
            if (string.IsNullOrWhiteSpace(id) || preview == null || execute == null)
                throw new ArgumentException("An action needs a unique ID, preview and execution callback.");
            Providers[id] = new Provider { Id = id, Preview = preview, Execute = execute };
        }
    }

    internal static class OpponentHandActions
    {
        private static readonly Assembly KeywordAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "BEPFTU.ExtraKeyword");
        private static readonly Type Choice = KeywordAssembly?.GetType("BEPKeywordSet.Choice_Page");
        internal static readonly Type Keywords = KeywordAssembly?.GetType("BEPKeywordSet.Page_Keywords");
        private static readonly Type Burn = KeywordAssembly?.GetType("BEPKeywordSet.Incineration_Runtime");
        private static MethodInfo Method(Type t, string name) => t == null ? null : AccessTools.DeclaredMethod(t, name);
        private static readonly MethodInfo FirstFace = Method(Choice, "TryGetOtherFace"), Flip = Method(Choice, "TryFlip"),
            NextFace = Method(Keywords, "TryGetNextGeneratedFace"), GetCost = Method(Keywords, "TryGetIncinerationCost"),
            Scripts = Method(Keywords, "GetIncinerationScripts"), Resolve = Method(Burn, "TryResolve"),
            IsBusy = Method(Burn, "get_IsBusy"), WithFace = Method(Choice, "WithFace"), IsGenerated = Method(Keywords, "IsGenerated");
        internal static readonly MethodInfo InHand = Method(Burn, "InHand");
        [ThreadStatic] private static BattleUnitModel committingBurn;
        private static bool membershipInstalled;

        internal static string Id(BattleDiceCardModel card) => Id(card.GetID());
        internal static string Id(LorId id) => id.packageId + ":" + id.id;

        internal static IEnumerable<DiceCardXmlInfo> Faces(BattleDiceCardModel card)
        {
            if (FirstFace == null || Flip == null) yield break;
            var args = new object[] { card, null, null };
            if (!(bool)FirstFace.Invoke(null, args)) yield break;
            var visited = new HashSet<LorId> { card.GetID() };
            var id = (LorId)args[1];
            var state = args[2];
            bool generated = state != null ? (bool)AccessTools.Field(state.GetType(), "GeneratedCycle").GetValue(state)
                : IsGenerated != null && (bool)IsGenerated.Invoke(null, new object[] { card.GetID() });
            var saved = state == null ? null : AccessTools.Field(state.GetType(), "Faces")?.GetValue(state) as IDictionary;
            var currentPrint = ItemXmlDataList.instance.GetCardItem(card.GetID(), true);
            while (id != null && visited.Add(id) && visited.Count <= 32)
            {
                var page = ItemXmlDataList.instance.GetCardItem(id, true);
                if (page == null) yield break;
                // Match the dependency's own rules for cost/spec overrides, modified dice and
                // stored generated faces, without turning the physical card during a trial.
                if (generated && saved != null && saved.Contains(id))
                {
                    var inactive = saved[id];
                    yield return AccessTools.Field(inactive.GetType(), "Data")?.GetValue(inactive) as DiceCardXmlInfo ?? page;
                }
                else if (!generated && WithFace != null && currentPrint != null)
                    yield return (DiceCardXmlInfo)WithFace.Invoke(null, new object[] { card.XmlData, currentPrint, page });
                else yield return page;
                var next = new object[] { id, null };
                if (NextFace == null || !(bool)NextFace.Invoke(null, next)) yield break;
                id = (LorId)next[1];
            }
        }

        internal static bool CommitFlip(BattleDiceCardModel card, int times, LorId expected)
        {
            if (Flip == null) return false;
            var before = card.GetID();
            for (int i = 0; i < times; i++)
                if (!(bool)Flip.Invoke(null, new object[] { card })) return false;
            Debug.Log("[BEPFTU.SimulationBattle.AI] commit Flip " + Id(before) + " -> " + Id(card));
            return card.GetID() == expected;
        }

        internal static bool BurnPreview(LorId face, HandActionState state, out int cost,
            out HandActionEffect effect)
        {
            effect = null;
            cost = 0;
            if (GetCost == null || Resolve == null || Scripts == null || InHand == null || Busy()) return false;
            var args = new object[] { face, 0 };
            if (!(bool)GetCost.Invoke(null, args)) return false;
            cost = (int)args[1];
            if (cost > state.Light - state.ReservedLight) return false;
            var scriptNames = (string[])Scripts.Invoke(null, new object[] { face });
            return OpponentScriptTrial.TryBurn(scriptNames, state, cost, out effect);
        }

        private static bool Busy() => IsBusy != null && (bool)IsBusy.Invoke(null, null);

        internal static bool CommitBurn(BattleUnitModel owner, BattleDiceCardModel card, int cost)
        {
            if (Busy() || !owner.allyCardDetail.GetHand().Contains(card) || owner.IsDead() ||
                owner.PlayPoint - owner.cardSlotDetail.ReservedPlayPoint < cost) return false;
            if (cost > 0 && !membershipInstalled)
            {
                new Harmony(Entry.PatchId + ".keywordset").Patch(InHand,
                    postfix: new HarmonyMethod(typeof(OpponentHandActions), nameof(Admission)));
                membershipInstalled = true;
            }
            var previous = committingBurn;
            committingBurn = owner;
            try
            {
                bool committed = (bool)Resolve.Invoke(null, new object[] { owner, card, card.GetID(), cost });
                if (committed) Debug.Log("[BEPFTU.SimulationBattle.AI] commit Burn " + Id(card) + " cost=" + cost +
                    " hand=" + owner.allyCardDetail.GetHand().Count + " light=" + owner.PlayPoint);
                return committed;
            }
            finally { committingBurn = previous; }
        }

        // The native resolver checks membership again while paying a nonzero price.
        private static void Admission(BattleUnitModel owner, BattleDiceCardModel card, ref bool __result)
        {
            if (!__result && committingBurn != null && ReferenceEquals(owner, committingBurn))
                __result = owner.allyCardDetail.GetHand().Contains(card);
        }
    }
}
