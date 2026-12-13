using HarmonyLib;
using UnityEngine;

namespace SmartSelection
{
    // 缺氧 mod 的入口：KMod 加载 dll 后会实例化这个类并调用 OnLoad，
    // 基类 UserMod2.OnLoad 里会执行 harmony.PatchAll(assembly)。
    public class SmartSelectionMod : KMod.UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            var loaded = typeof(SmartSelectionMod).Assembly;
            Debug.Log("[SmartSelection] loaded version=" + loaded.GetName().Version
                + " mvid=" + loaded.ManifestModule.ModuleVersionId
                + " dll=" + loaded.Location + " patches applied.");
        }

        public override void OnAllModsLoaded(Harmony harmony, System.Collections.Generic.IReadOnlyList<KMod.Mod> mods)
        {
            ToolCompatibility.Configure(harmony, mods);
        }
    }
}
