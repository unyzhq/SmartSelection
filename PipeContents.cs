using UnityEngine;

namespace SmartSelection
{
    // Separate from building identity: disconnect compares prefab; empty compares contents.
    internal sealed class PipeContents
    {
        internal readonly ConduitType Type;
        internal readonly SimHashes Element;
        internal readonly string Item;

        internal PipeContents(ConduitType type, SimHashes element, string item = null)
        {
            Type = type; Element = element; Item = item;
        }

        internal bool Matches(GameObject target)
        {
            PipeContents current = Read(target);
            return current != null && current.Type == Type && current.Element == Element && current.Item == Item;
        }

        internal static PipeContents Read(GameObject target)
        {
            if (target == null || Game.Instance == null || target.GetComponent<IEmptyConduitWorkable>() == null) return null;
            int cell = Grid.PosToCell(target);
            if (!Grid.IsValidCell(cell)) return null;
            Conduit conduit = target.GetComponent<Conduit>();
            if (conduit != null && (conduit.type == ConduitType.Gas || conduit.type == ConduitType.Liquid))
            {
                ConduitFlow flow = conduit.type == ConduitType.Gas ? Game.Instance.gasConduitFlow : Game.Instance.liquidConduitFlow;
                var content = flow.GetContents(cell);
                return content.mass > 0 ? new PipeContents(conduit.type, content.element) : null;
            }
            if (target.GetComponent<SolidConduit>() != null)
            {
                var flow = Game.Instance.solidConduitFlow;
                var content = flow.GetContents(cell);
                if (!content.pickupableHandle.IsValid()) return null;
                Pickupable item = flow.GetPickupable(content.pickupableHandle);
                if (item != null)
                    return new PipeContents(ConduitType.Solid, SimHashes.Void, SelectionFilter.PrefabKey(item.gameObject));
            }
            return null;
        }
    }
}
