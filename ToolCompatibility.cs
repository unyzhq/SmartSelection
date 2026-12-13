using System;
using System.Collections.Generic;
using HarmonyLib;
using KMod;
using UnityEngine;

namespace SmartSelection
{
    internal static class ToolCompatibility
    {
        private static Type sweepToolType;

        internal static bool IsSupported(InterfaceTool tool)
        {
            if (tool == null) return false;
            Type type = tool.GetType();
            return type == typeof(DigTool) || type == typeof(DeconstructTool)
                || type == typeof(ClearTool) || type == typeof(CancelTool)
                || type == typeof(PrioritizeTool) || type == typeof(AttackTool) || type == typeof(CaptureTool)
                || type == typeof(DisinfectTool) || type == typeof(MopTool) || type == typeof(HarvestTool)
                || type == typeof(DisconnectTool) || type == typeof(EmptyPipeTool) || type == sweepToolType;
        }

        internal static void Configure(Harmony harmony, IReadOnlyList<Mod> mods)
        {
            foreach (Mod mod in mods)
            {
                if (mod.staticID != "PeterHan.SweepByType" || !mod.IsEnabledForActiveDlc()
                    || mod.loaded_mod_data?.dlls == null) continue;
                foreach (var assembly in mod.loaded_mod_data.dlls)
                {
                    Type type = assembly.GetType("PeterHan.SweepByType.FilteredClearTool", false);
                    if (type == null || !typeof(DragTool).IsAssignableFrom(type)) continue;
                    var mark = AccessTools.DeclaredMethod(type, "MarkForClear",
                        new[] { typeof(GameObject), typeof(PrioritySetting) });
                    if (mark == null)
                    {
                        Debug.LogWarning("[SmartSelection] SweepByType API changed; filtered sweep adapter disabled.");
                        return;
                    }
                    // Guard the whole per-item operation, including the priority write.
                    harmony.Patch(mark, prefix: new HarmonyMethod(typeof(ToolCompatibility), nameof(BeforeSweepItem)));
                    sweepToolType = type;
                    Debug.Log("[SmartSelection] SweepByType adapter enabled.");
                    return;
                }
            }
        }

        private static bool BeforeSweepItem(DragTool __instance, GameObject __0)
        {
            return !ToolGesture.TryGetFilter(__instance, out SelectionFilter filter) || filter.Matches(__0);
        }
    }
}
