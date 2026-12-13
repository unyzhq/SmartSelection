using System.Collections.Generic;
using HarmonyLib;

namespace SmartSelection
{
    [HarmonyPatch(typeof(CancelTool), "OnDragTool")]
    internal static class HarvestCancelPatch
    {
        // Vanilla Harvestable.OnCancel clears auto-harvest only if a chore exists.
        // Only correct cancel-tool operations while the harvest overlay is active.
        private static void Postfix(CancelTool __instance, int cell)
        {
            if (!Grid.IsValidCell(cell) || OverlayScreen.Instance == null
                || OverlayScreen.Instance.GetMode() != OverlayModes.Harvest.ID) return;
            bool filtered = ToolGesture.TryGetFilter(__instance, out SelectionFilter filter);
            foreach (HarvestDesignatable plant in new List<HarvestDesignatable>(Components.HarvestDesignatables.Items))
            {
                if (plant == null || !plant.HarvestWhenReady
                    || (Grid.PosToCell(plant.gameObject) != cell && (plant.area == null || !plant.area.CheckIsOccupying(cell)))) continue;
                if (filtered && !filter.Matches(plant.gameObject)) continue;
                if (!__instance.IsActiveLayer(__instance.GetFilterLayerFromGameObject(plant.gameObject))) continue;
                plant.SetHarvestWhenReady(false);
            }
        }
    }
}
