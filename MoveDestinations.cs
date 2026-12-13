using System.Collections.Generic;
using UnityEngine;

namespace SmartSelection
{
    internal static class MoveDestinations
    {
        internal static List<Movable> Snapshot(CancellableMove destination)
        {
            var result = new List<Movable>();
            foreach (var reference in destination.movingObjects)
            {
                Movable movable = reference?.Get();
                if (movable != null) result.Add(movable);
            }
            return result;
        }

        internal static bool Matches(SelectionFilter filter, CancellableMove destination, bool requireAll)
        {
            bool found = false;
            foreach (Movable movable in Snapshot(destination))
            {
                bool match = filter.Matches(movable.gameObject);
                if (requireAll && !match) return false;
                found |= match;
            }
            return found;
        }

        internal static SelectionFilter Resolve(CancellableMove destination)
        {
            SelectionFilter filter = null;
            foreach (Movable movable in Snapshot(destination))
            {
                GameObject target = movable.gameObject;
                SelectedKind kind = SelectionFilter.Classify(target);
                string key = SelectionFilter.PrefabKey(target);
                if (kind == SelectedKind.None || key == null) return null;
                if (filter == null) filter = new SelectionFilter(kind, key, source: destination.gameObject);
                else if (filter.Kind != kind || filter.Key != key) return null;
            }
            return filter;
        }

        internal static void CancelMatching(SelectionFilter filter, CancellableMove destination)
        {
            // A destination can share its priority and fetch chore among different types.
            // Use its per-movable cancellation API instead of broadcasting CancelAll.
            foreach (Movable movable in Snapshot(destination))
                if (destination != null && filter.Matches(movable.gameObject)) destination.OnCancel(movable);
        }
    }
}
