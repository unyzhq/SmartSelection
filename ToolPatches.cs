using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SmartSelection
{
    [HarmonyPatch(typeof(SelectTool), nameof(SelectTool.Select))]
    internal static class SelectionPatch
    {
        private static void Postfix(SelectTool __instance)
        {
            // Select() has already notified CellSelectionObject via DetailsScreen.
            SelectionState.Remember(__instance.selected);
        }
    }

    [HarmonyPatch(typeof(DragTool), nameof(DragTool.OnLeftClickDown))]
    internal static class BeginDragPatch
    {
        private static void Prefix(DragTool __instance) => ToolGesture.Begin(__instance);
        private static Exception Finalizer(DragTool __instance, Exception __exception)
        {
            if (__exception != null) ToolGesture.End(__instance);
            return __exception;
        }
    }

    [HarmonyPatch(typeof(DragTool), nameof(DragTool.OnLeftClickUp))]
    internal static class EndDragPatch
    {
        private static Exception Finalizer(DragTool __instance, Exception __exception)
        {
            ToolGesture.End(__instance);
            return __exception;
        }
    }

    [HarmonyPatch(typeof(DragTool), nameof(DragTool.CancelDragging))]
    internal static class CancelDragPatch
    {
        private static void Postfix(DragTool __instance) => ToolGesture.End(__instance);
    }

    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.ActivateTool))]
    internal static class SwitchToolPatch
    {
        private static void Prefix(PlayerController __instance, InterfaceTool tool)
        {
            if (__instance.ActiveTool != tool) ToolGesture.Cancel();
        }
    }

    [HarmonyPatch(typeof(PlayerController), "Update")]
    internal static class PlayerUpdatePatch
    {
        private static void Postfix(PlayerController __instance)
        {
            ToolGesture.Update(__instance);
            FilterBand.Refresh(Application.isFocused && ToolGesture.CtrlHeld, ToolGesture.DisplayFilter);
        }
    }

    [HarmonyPatch(typeof(Game), "OnCleanUp")]
    internal static class GameCleanupPatch
    {
        private static void Prefix()
        {
            ToolGesture.Reset();
            SelectionState.Reset();
            FilterBand.Dispose();
        }
    }

    [HarmonyPatch(typeof(DigTool), "OnDragTool")]
    internal static class DigPatch
    {
        private static bool Prefix(DigTool __instance, int cell, int distFromOrigin)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            if (filter.Kind == SelectedKind.Plant && __instance.IsActiveLayer(ToolParameterMenu.FILTERLAYERS.UPROOTPLANTS))
            {
                foreach (GameObject target in CellTargets.Snapshot(cell))
                    if (target != null && filter.Matches(target)) target.GetComponent<Uprootable>()?.MarkForUproot();
            }
            if (filter.Kind == SelectedKind.Tile && filter.MatchesCell(cell) && __instance.IsActiveLayer(ToolParameterMenu.FILTERLAYERS.TILES))
                InterfaceTool.ActiveConfig.DigAction.Dig(cell, distFromOrigin);
            // Do not run Uproot on plants sharing a matching mineral cell.
            return false;
        }
    }

    [HarmonyPatch(typeof(DeconstructTool), nameof(DeconstructTool.DeconstructCell))]
    internal static class DeconstructPatch
    {
        private static bool Prefix(DeconstructTool __instance, int cell)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            if (filter.Kind != SelectedKind.Building || !Grid.IsValidCell(cell)) return false;
            foreach (GameObject target in CellTargets.Snapshot(cell))
            {
                if (!filter.Matches(target) || !__instance.IsActiveLayer(__instance.GetFilterLayerFromGameObject(target))) continue;
                target.Trigger((int)GameHashes.MarkForDeconstruct);
                target.GetComponent<Prioritizable>()?.SetMasterPriority(ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority());
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(ClearTool), "OnDragTool")]
    internal static class ClearPatch
    {
        private static bool Prefix(ClearTool __instance, int cell)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            if (filter.Kind != SelectedKind.Pickupable || !Grid.IsValidCell(cell)) return false;
            foreach (GameObject target in CellTargets.Snapshot(cell))
            {
                if (!filter.Matches(target)) continue;
                Pickupable pickup = target.GetComponent<Pickupable>();
                Clearable clearable = target.GetComponent<Clearable>();
                if (pickup.KPrefabID.HasTag(GameTags.BaseMinion) || clearable == null || !clearable.isClearable) continue;
                clearable.MarkForClear();
                target.GetComponent<Prioritizable>()?.SetMasterPriority(ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority());
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(PrioritizeTool), "TryPrioritizeGameObject")]
    internal static class PriorityPatch
    {
        private static bool Prefix(PrioritizeTool __instance, GameObject target, ref bool __result)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter) || filter.Matches(target)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(CancelTool), "OnDragTool")]
    internal static class CancelPatch
    {
        // Only active during synchronous tool cancellation, never during storage/cleanup.
        internal static SelectionFilter DispatchFilter;

        private static bool Prefix(CancelTool __instance, int cell)
        {
            if (!ToolGesture.TryGetFilter(__instance, out SelectionFilter filter)) return true;
            if (!Grid.IsValidCell(cell)) return false;
            SelectionFilter previous = DispatchFilter;
            DispatchFilter = filter;
            try
            {
                foreach (GameObject target in CellTargets.Snapshot(cell))
                {
                    if (target == null || !__instance.IsActiveLayer(__instance.GetFilterLayerFromGameObject(target))) continue;
                    CancellableMove destination = target.GetComponent<CancellableMove>();
                    if (destination != null) MoveDestinations.CancelMatching(filter, destination);
                    else if (filter.Matches(target))
                    {
                        target.Trigger((int)GameHashes.Cancel);
                        // Capture does not subscribe to GameHashes.Cancel (unlike attack/move).
                        if (target != null && filter.Kind == SelectedKind.Animal)
                            target.GetComponent<Capturable>()?.MarkForCapture(false);
                    }
                }
            }
            finally { DispatchFilter = previous; }
            return false;
        }
    }

    [HarmonyPatch(typeof(Clearable), "OnCancel")]
    internal static class CancelClearablePatch
    {
        private static bool Prefix(Clearable __instance)
        {
            SelectionFilter filter = CancelPatch.DispatchFilter;
            if (filter == null) return true;
            // The tool already enumerates every item. Do not fan out over the cell again.
            if (filter.Matches(__instance.gameObject)) __instance.CancelClearing();
            return false;
        }
    }

    [HarmonyPatch(typeof(CancelTool), "OnDragComplete")]
    internal static class CancelCompletePatch
    {
        private static bool Prefix(CancelTool __instance)
        {
            // Matching animals already received the general Cancel event per cell.
            // Never run the vanilla unfiltered attack/capture region sweep afterwards.
            return !ToolGesture.TryGetFilter(__instance, out _);
        }
    }

    internal static class CellTargets
    {
        internal static List<GameObject> Snapshot(int cell)
        {
            var result = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            if (!Grid.IsValidCell(cell)) return result;
            for (int layer = 0; layer < (int)ObjectLayer.NumLayers; layer++)
            {
                GameObject target = Grid.Objects[cell, layer];
                if (target == null) continue;
                Pickupable pickup = target.GetComponent<Pickupable>();
                if (pickup == null)
                {
                    if (seen.Add(target)) result.Add(target);
                    continue;
                }
                for (ObjectLayerListItem item = pickup.objectLayerListItem; item != null; item = item.nextItem)
                    if (item.gameObject != null && seen.Add(item.gameObject)) result.Add(item.gameObject);
            }
            foreach (Uprootable plant in Components.Uprootables.Items)
                if (plant != null && (Grid.PosToCell(plant.gameObject) == cell || (plant.area != null && plant.area.CheckIsOccupying(cell)))
                    && seen.Add(plant.gameObject)) result.Add(plant.gameObject);
            foreach (GameObject animal in AnimalTargets.Snapshot())
                if (Grid.PosToCell(animal) == cell && seen.Add(animal)) result.Add(animal);
            // Cancellation may destroy objects or unlink pickupables; enumerate the snapshot.
            return result;
        }
    }
}
