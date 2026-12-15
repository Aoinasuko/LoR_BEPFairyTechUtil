using System;
using System.Collections.Generic;

namespace BEPFTU.FavoriteFolder
{
    // One virtual grid cell per folder, followed by its members when expanded.
    // The input is the native *filtered* list in its original order.
    internal sealed class CombatLayout
    {
        internal readonly List<DiceCardItemModel> Cards = new List<DiceCardItemModel>();
        internal readonly List<int> Headers = new List<int>();
        internal readonly int[] Counts = new int[Favorites.Count + 1];

        internal static CombatLayout Build(List<DiceCardItemModel> cards, Func<DiceCardItemModel, int> folder, bool[] expanded)
        {
            var result = new CombatLayout();
            var groups = new List<DiceCardItemModel>[Favorites.Count + 1];
            foreach (var card in cards)
            {
                int number = folder(card);
                if (groups[number] == null) groups[number] = new List<DiceCardItemModel>();
                groups[number].Add(card);
                result.Counts[number]++;
            }

            for (int i = 1; i <= Favorites.Count; i++)
            {
                var members = groups[i];
                if (members == null) continue;
                // The native recycler requires a real card for each occupied cell.
                // The header's binding is cleared before input or rendering.
                result.Cards.Add(members[0]);
                result.Headers.Add(i);
                if (expanded[i]) result.Append(members);
            }
            if (groups[0] != null) result.Append(groups[0]);
            return result;
        }

        private void Append(List<DiceCardItemModel> members)
        {
            Cards.AddRange(members);
            for (int i = 0; i < members.Count; i++) Headers.Add(0);
        }
    }
}
