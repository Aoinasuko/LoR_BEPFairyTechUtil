using System.Collections.Generic;
using UnityEngine;

namespace BEPPageAppend
{
    // The game searches the current list for actions and navigation. Park surplus
    // copies outside that list until another book needs them.
    internal class NativeSlotPool<T> where T : Component
    {
        protected readonly List<T> rows = new List<T>();
        private int inUse;
        internal bool Expanded => inUse > 0;

        internal bool Resize(List<T> slots, int required, int templateIndex = 0)
        {
            if (slots.Count == 0) return false;
            int before = slots.Count;
            while (inUse > 0 && slots.Count > required)
            {
                var row = rows[--inUse];
                if (slots[slots.Count - 1] == row) slots.RemoveAt(slots.Count - 1);
                else slots.Remove(row);
                row.gameObject.SetActive(false);
            }
            while (slots.Count < required)
            {
                if (inUse == rows.Count)
                {
                    var template = slots[templateIndex];
                    rows.Add(Object.Instantiate(template, template.transform.parent, false));
                }
                slots.Add(rows[inUse++]);
            }
            return slots.Count != before;
        }
    }
}
