using UnityEngine;

namespace SmartSelection
{
    internal enum SelectedKind { None, Building, Tile, Pickupable, Plant, Animal, Liquid }

    // Immutable: a drag keeps the filter it started with even if selection changes.
    internal sealed class SelectionFilter
    {
        internal static readonly SelectionFilter Empty = new SelectionFilter(SelectedKind.None);
        internal readonly SelectedKind Kind;
        internal readonly string Key;
        internal readonly SimHashes ElementId;
        internal readonly GameObject Source;
        internal readonly int Cell;
        internal readonly PipeContents Contents;

        internal SelectionFilter(SelectedKind kind, string key = null,
            SimHashes elementId = SimHashes.Void, GameObject source = null, int cell = -1,
            PipeContents contents = null)
        {
            Kind = kind;
            Key = key;
            ElementId = elementId;
            Source = source;
            Cell = cell;
            Contents = contents;
        }

        internal bool MatchesCell(int cell)
        {
            return (Kind == SelectedKind.Tile ? IsNaturalSolid(cell)
                : Kind == SelectedKind.Liquid && Grid.IsValidCell(cell) && Grid.Element[cell] != null
                    && Grid.Element[cell].IsLiquid)
                && Grid.Element[cell].id == ElementId;
        }

        internal static bool IsNaturalSolid(int cell)
        {
            return Grid.IsValidCell(cell) && Grid.Solid[cell] && !Grid.Foundation[cell]
                && Grid.Element[cell] != null && Grid.Element[cell].IsSolid;
        }

        internal bool Matches(GameObject target)
        {
            if (target == null) return false;
            CancellableMove destination = target.GetComponent<CancellableMove>();
            if (destination != null) return MoveDestinations.Matches(this, destination, requireAll: true);
            switch (Kind)
            {
                case SelectedKind.Building:
                    Building building = target.GetComponent<Building>();
                    return building != null && building.Def != null ? building.Def.PrefabID == Key
                        : target.GetComponent<Demolishable>() != null && PrefabKey(target) == Key;
                case SelectedKind.Pickupable:
                    KPrefabID id = target.GetComponent<KPrefabID>();
                    return target.GetComponent<Pickupable>() != null
                        && target.GetComponent<MinionIdentity>() == null
                        && id != null && id.PrefabTag.ToString() == Key;
                case SelectedKind.Tile:
                    // A building standing in sandstone is not a sandstone dig order.
                    return target.GetComponent<Diggable>() != null && MatchesCell(Grid.PosToCell(target));
                case SelectedKind.Liquid:
                    return target.GetComponent<Moppable>() != null && MatchesCell(Grid.PosToCell(target));
                case SelectedKind.Plant:
                case SelectedKind.Animal:
                    return Classify(target) == Kind && PrefabKey(target) == Key;
                default:
                    return false;
            }
        }

        internal static string PrefabKey(GameObject target) => target.GetComponent<KPrefabID>()?.PrefabTag.ToString();

        internal static SelectedKind Classify(GameObject target)
        {
            if (target.GetComponent<MinionIdentity>() != null) return SelectedKind.None;
            KPrefabID id = target.GetComponent<KPrefabID>();
            if (id != null && id.HasTag(GameTags.Creature)) return SelectedKind.Animal;
            if (target.GetComponent<Uprootable>() != null || (id != null && id.HasTag(GameTags.Plant))) return SelectedKind.Plant;
            return target.GetComponent<Pickupable>() != null ? SelectedKind.Pickupable : SelectedKind.None;
        }
    }

    internal static class SelectionState
    {
        internal static SelectionFilter Current { get; private set; } = SelectionFilter.Empty;

        internal static void Remember(KSelectable selected)
        {
            if (selected == null) return;
            GameObject target = selected.gameObject;
            CancellableMove destination = target.GetComponent<CancellableMove>();
            if (destination != null)
            {
                SelectionFilter resolved = MoveDestinations.Resolve(destination);
                if (resolved != null) Current = resolved;
                else Current = SelectionFilter.Empty;
                return;
            }
            Building building = target.GetComponent<Building>();
            if (building != null && building.Def != null)
            {
                Current = new SelectionFilter(SelectedKind.Building, building.Def.PrefabID, source: target,
                    contents: PipeContents.Read(target));
                return;
            }

            if (target.GetComponent<Demolishable>() != null && SelectionFilter.PrefabKey(target) != null)
            {
                Current = new SelectionFilter(SelectedKind.Building, SelectionFilter.PrefabKey(target), source: target);
                return;
            }

            CellSelectionObject proxy = target.GetComponent<CellSelectionObject>();
            if (proxy != null || target.GetComponent<Diggable>() != null || target.GetComponent<Moppable>() != null)
            {
                int cell = proxy != null ? proxy.SelectedCell : Grid.PosToCell(target);
                if (SelectionFilter.IsNaturalSolid(cell))
                {
                    Current = new SelectionFilter(SelectedKind.Tile, elementId: Grid.Element[cell].id, cell: cell);
                    Debug.Log("[SmartSelection] selected mineral cell=" + cell + " element=" + Current.ElementId);
                }
                else if (Grid.IsValidCell(cell) && Grid.Element[cell] != null && Grid.Element[cell].IsLiquid)
                {
                    Current = new SelectionFilter(SelectedKind.Liquid, elementId: Grid.Element[cell].id, cell: cell);
                }
                else
                {
                    bool valid = Grid.IsValidCell(cell);
                    Debug.Log("[SmartSelection] skipped selected cell=" + cell + " valid=" + valid
                        + (valid ? " solid=" + Grid.Solid[cell] + " foundation=" + Grid.Foundation[cell]
                            + " element=" + Grid.Element[cell]?.id : ""));
                }
                return;
            }

            KPrefabID id = target.GetComponent<KPrefabID>();
            SelectedKind kind = SelectionFilter.Classify(target);
            if (kind != SelectedKind.None && id != null)
                Current = new SelectionFilter(kind, id.PrefabTag.ToString(), source: target);
        }

        internal static void Reset() => Current = SelectionFilter.Empty;
    }
}

