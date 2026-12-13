using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmartSelection
{
    [HarmonyPatch(typeof(MopTool), "OnDragTool")]
    internal static class MopPatch
    {
        private static bool Prefix(MopTool __instance, int cell) =>
            !ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)
            || (filter.Kind == SelectedKind.Liquid && filter.MatchesCell(cell));
    }

    [HarmonyPatch(typeof(DisinfectTool), "OnDragTool")]
    internal static class DisinfectPatch
    {
        private static bool Prefix(DisinfectTool __instance, int cell)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            foreach (GameObject target in CellTargets.Snapshot(cell))
            {
                if (target == null || !filter.Matches(target)) continue;
                Disinfectable disinfectable = target.GetComponent<Disinfectable>();
                PrimaryElement element = target.GetComponent<PrimaryElement>();
                if (disinfectable != null && element != null && element.DiseaseCount > 0) disinfectable.MarkForDisinfect();
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(HarvestTool), "OnDragTool")]
    internal static class HarvestPatch
    {
        private static readonly MethodInfo IsOptionOn = AccessTools.Method(typeof(HarvestTool), "IsOptionOn");

        private static bool Prefix(HarvestTool __instance, int cell)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            if (!Grid.IsValidCell(cell) || filter.Kind != SelectedKind.Plant) return false;
            bool harvest = (bool)IsOptionOn.Invoke(__instance, new object[] { "HARVEST_WHEN_READY" });
            bool disable = (bool)IsOptionOn.Invoke(__instance, new object[] { "DO_NOT_HARVEST" });
            var targets = new List<HarvestDesignatable>(Components.HarvestDesignatables.Items);
            foreach (HarvestDesignatable target in targets)
            {
                if (target == null || !filter.Matches(target.gameObject)
                    || (Grid.PosToCell(target.gameObject) != cell && (target.area == null || !target.area.CheckIsOccupying(cell)))) continue;
                if (harvest) target.SetHarvestWhenReady(true);
                else if (disable)
                {
                    target.GetComponent<Harvestable>()?.Trigger((int)GameHashes.Cancel);
                    target.SetHarvestWhenReady(false);
                }
                target.GetComponent<Prioritizable>()?.SetMasterPriority(ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority());
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(EmptyPipeTool), "OnDragTool")]
    internal static class EmptyPipePatch
    {
        private static bool Prefix(EmptyPipeTool __instance, int cell)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            if (!Grid.IsValidCell(cell) || filter.Contents == null) return false;
            for (int layer = 0; layer < (int)ObjectLayer.NumLayers; layer++)
            {
                if (!__instance.IsActiveLayer((ObjectLayer)layer)) continue;
                GameObject target = Grid.Objects[cell, layer];
                if (!filter.Contents.Matches(target)) continue;
                IEmptyConduitWorkable workable = target.GetComponent<IEmptyConduitWorkable>();
                if (workable == null) continue;
                if (DebugHandler.InstantBuildMode) workable.EmptyContents();
                else
                {
                    workable.MarkForEmptying();
                    target.GetComponent<Prioritizable>()?.SetMasterPriority(ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority());
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(DisconnectTool), "DisconnectCellsAction")]
    internal static class DisconnectPatch
    {
        private static bool Prefix(DisconnectTool __instance, int cell, GameObject objectOnCell, ref UtilityConnections removeConnections)
        {
            return Allow(__instance, cell, objectOnCell, ref removeConnections);
        }

        internal static bool Allow(DisconnectTool tool, int cell, GameObject target, ref UtilityConnections connections)
        {
            if (!ToolGesture.TryGetFilter(tool, out SelectionFilter filter)) return true;
            if (filter.Kind != SelectedKind.Building || !filter.Matches(target)) return false;
            Building building = target.GetComponent<Building>();
            int layer = (int)building.Def.ObjectLayer;
            // An edge belongs to both ends. Do not sever a different-type neighbour indirectly.
            if (!MatchesNeighbour(filter, cell, layer, -1, 0)) connections &= ~UtilityConnections.Left;
            if (!MatchesNeighbour(filter, cell, layer, 1, 0)) connections &= ~UtilityConnections.Right;
            if (!MatchesNeighbour(filter, cell, layer, 0, 1)) connections &= ~UtilityConnections.Up;
            if (!MatchesNeighbour(filter, cell, layer, 0, -1)) connections &= ~UtilityConnections.Down;
            return connections != 0;
        }

        private static bool MatchesNeighbour(SelectionFilter filter, int cell, int layer, int dx, int dy)
        {
            int neighbour = Grid.OffsetCell(cell, dx, dy);
            return Grid.IsValidCell(neighbour) && filter.Matches(Grid.Objects[neighbour, layer]);
        }
    }

    [HarmonyPatch(typeof(DisconnectTool), "VisualizeAction")]
    internal static class DisconnectPreviewPatch
    {
        private static bool Prefix(DisconnectTool __instance, int cell, GameObject objectOnCell, ref UtilityConnections removeConnections) =>
            DisconnectPatch.Allow(__instance, cell, objectOnCell, ref removeConnections);
    }

    [HarmonyPatch(typeof(PrioritizeTool), "OnDragTool")]
    internal static class PriorityCellPatch
    {
        private static readonly MethodInfo TryPrioritize = AccessTools.Method(typeof(PrioritizeTool), "TryPrioritizeGameObject");
        private static bool Prefix(PrioritizeTool __instance, int cell)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            bool changed = false;
            PrioritySetting priority = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            foreach (GameObject target in CellTargets.Snapshot(cell))
            {
                if (target == null || !filter.Matches(target)) continue;
                // Reuse the original visibility, layer and eligibility rules. In particular,
                // never redirect an animal's priority to its remote move destination.
                changed |= (bool)TryPrioritize.Invoke(__instance, new object[] { target, priority });
            }
            if (changed) PriorityScreen.PlayPriorityConfirmSound(priority);
            return false;
        }
    }

    internal static class AnimalTargets
    {
        internal static List<GameObject> Snapshot()
        {
            var result = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            foreach (FactionAlignment animal in Components.FactionAlignments.Items)
                if (animal != null && seen.Add(animal.gameObject)) result.Add(animal.gameObject);
            foreach (Capturable animal in Components.Capturables.Items)
                if (animal != null && seen.Add(animal.gameObject)) result.Add(animal.gameObject);
            return result;
        }

        internal static void Mark(SelectionFilter filter, Vector3 down, Vector3 up, bool capture)
        {
            if (filter.Kind != SelectedKind.Animal) return;
            Grid.PosToXY(down, out int x1, out int y1);
            Grid.PosToXY(up, out int x2, out int y2);
            PrioritySetting priority = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            foreach (GameObject target in Snapshot())
            {
                if (target == null || !filter.Matches(target)) continue;
                int cell = Grid.PosToCell(target);
                if (!Grid.IsValidCell(cell)) continue;
                Grid.CellToXY(cell, out int x, out int y);
                if (x < System.Math.Min(x1, x2) || x > System.Math.Max(x1, x2)
                    || y < System.Math.Min(y1, y2) || y > System.Math.Max(y1, y2)) continue;
                if (capture)
                {
                    Capturable capturable = target.GetComponent<Capturable>();
                    if (capturable != null && capturable.allowCapture) capturable.MarkForCapture(true, priority, updateMarkedPriority: true);
                }
                else
                {
                    FactionAlignment faction = target.GetComponent<FactionAlignment>();
                    if (faction == null || FactionManager.Instance.GetDisposition(FactionManager.FactionID.Duplicant,
                        faction.Alignment) == FactionManager.Disposition.Assist) continue;
                    faction.SetPlayerTargeted(true);
                    target.GetComponent<Prioritizable>()?.SetMasterPriority(priority);
                }
            }
        }
    }

    [HarmonyPatch(typeof(AttackTool), "OnDragComplete")]
    internal static class AttackPatch
    {
        private static bool Prefix(AttackTool __instance, Vector3 downPos, Vector3 upPos)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            AnimalTargets.Mark(filter, downPos, upPos, capture: false);
            return false;
        }
    }

    [HarmonyPatch(typeof(CaptureTool), "OnDragComplete")]
    internal static class CapturePatch
    {
        private static bool Prefix(CaptureTool __instance, Vector3 downPos, Vector3 upPos)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            AnimalTargets.Mark(filter, downPos, upPos, capture: true);
            return false;
        }
    }
}
