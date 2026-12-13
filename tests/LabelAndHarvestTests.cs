using System.Collections.Generic;
using SmartSelection;
using UnityEngine;

public static class Assets
{
    public static Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
    public static Dictionary<string, BuildingDef> Buildings = new Dictionary<string, BuildingDef>();
    public static BuildingDef GetBuildingDef(string key) => Buildings.TryGetValue(key, out var definition) ? definition : null;
    public static GameObject TryGetPrefab(Tag key) => Prefabs.TryGetValue(key.ToString(), out var prefab) ? prefab : null;
}
public static class ElementLoader
{
    public static Dictionary<SimHashes, Element> Elements = new Dictionary<SimHashes, Element>();
    public static Element FindElementByHash(SimHashes hash) => Elements.TryGetValue(hash, out var element) ? element : null;
}
public static class Util
{
    public static string StripTextFormatting(string text) => System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", "");
}
internal static partial class Test
{
    private static void LabelAndHarvestTests()
    {
        Check(FilterLabelText.TitleForLocale("zh_klei") == "智能选取", "Simplified Chinese title");
        Check(FilterLabelText.TitleForLocale("zh-TW") == "智慧選取", "Traditional Chinese title");
        Check(FilterLabelText.TitleForLocale("ko_klei") == "스마트 선택", "Korean title");
        Check(FilterLabelText.TitleForLocale("ru_klei") == "Умное выделение", "Russian title");
        Check(FilterLabelText.TitleForLocale("en") == "SmartSelection" && FilterLabelText.TitleForLocale(null) == "SmartSelection", "English and unknown-locale title fallback");
        Components.HarvestDesignatables.Items.Clear();
        var plant = Item("Mealwood", 2);
        plant.GetComponent<KPrefabID>().IsPlant = true;
        var designatable = plant.Add(new HarvestDesignatable { Harvest = true, area = new OccupyArea { ExtraCell = 3 } });
        // Intentionally no Harvestable/chore: cancellation must clear the design setting anyway.
        Components.HarvestDesignatables.Items.Add(designatable);
        var other = Item("BristleBlossom", 2);
        other.GetComponent<KPrefabID>().IsPlant = true;
        var otherDesignatable = other.Add(new HarvestDesignatable { Harvest = true });
        Components.HarvestDesignatables.Items.Add(otherDesignatable);
        var cancel = new CancelTool();
        SelectionState.Remember(plant.GetComponent<KSelectable>()); Begin(cancel);
        OverlayScreen.Instance = new OverlayScreen { Mode = "None" };
        Call(typeof(HarvestCancelPatch), "Postfix", cancel, 2);
        Check(designatable.Harvest && otherDesignatable.Harvest, "Outside harvest overlay Ctrl cancel must not run the auto-harvest correction");
        Begin(cancel, false);
        Call(typeof(HarvestCancelPatch), "Postfix", cancel, 2);
        Check(designatable.Harvest && otherDesignatable.Harvest, "Outside harvest overlay normal cancel must not run the correction");
        OverlayScreen.Instance.Mode = OverlayModes.Harvest.ID;
        Begin(cancel);
        Call(typeof(HarvestCancelPatch), "Postfix", cancel, 2);
        Check(!designatable.Harvest && otherDesignatable.Harvest, "Ctrl cancel disables auto-harvest without a chore and excludes other types");
        Begin(cancel, false); Call(typeof(HarvestCancelPatch), "Postfix", cancel, 2);
        Check(!otherDesignatable.Harvest, "Normal cancel also fixes the vanilla no-chore case");
        designatable.Harvest = true; cancel.LayerEnabled = false;
        Call(typeof(HarvestCancelPatch), "Postfix", cancel, 2);
        Check(designatable.Harvest, "Auto-harvest fix respects original tool layer filters");
        cancel.LayerEnabled = true; Call(typeof(HarvestCancelPatch), "Postfix", cancel, 3);
        Check(!designatable.Harvest, "Auto-harvest cancel supports occupied non-root cells");
        designatable.Harvest = true;
        OverlayScreen.Instance.Mode = "Oxygen";
        Call(typeof(HarvestCancelPatch), "Postfix", cancel, 3);
        Check(designatable.Harvest, "Leaving harvest overlay disables the correction immediately");
        OverlayScreen.Instance = null;
        Call(typeof(HarvestCancelPatch), "Postfix", cancel, 3);
        Check(designatable.Harvest, "Missing overlay screen must leave cancellation unchanged");

        var prefab = new GameObject(); var localized = prefab.Add(new KSelectable { Name = "<link=PIPE>液体管道</link>" });
        Assets.Prefabs["LiquidConduit"] = prefab;
        ElementLoader.Elements[SimHashes.Water] = new Element { id = SimHashes.Water, name = "水" };
        var filter = new SelectionFilter(SelectedKind.Building, "LiquidConduit", contents: new PipeContents(ConduitType.Liquid, SimHashes.Water));
        Check(FilterLabelText.Name(filter) == "液体管道" && FilterLabelText.Contents(filter) == "水", "Label uses localized type and content names without markup");
        localized.Name = "Liquid Pipe"; ElementLoader.Elements[SimHashes.Water].name = "Water";
        Check(FilterLabelText.Name(filter) == "Liquid Pipe" && FilterLabelText.Contents(filter) == "Water", "Label reads the active locale rather than caching Chinese names");
        localized.Name = "Isoliertes Flüssigkeitsrohr mit sehr langem Namen";
        Check(FilterLabelText.Name(filter) == localized.Name, "Long localized names are not truncated by the text model");
        var mineral = new SelectionFilter(SelectedKind.Liquid, elementId: SimHashes.Water);
        Check(FilterLabelText.Name(mineral) == "Water", "Cell selections use localized element names");
        var cargo = new SelectionFilter(SelectedKind.Building, "SolidConduit", contents: new PipeContents(ConduitType.Solid, SimHashes.Void, "LiquidConduit"));
        Check(FilterLabelText.Contents(cargo) == localized.Name, "Rail contents use localized cargo prefab name");
        Check(FilterLabelText.Name(SelectionFilter.Empty) == null && FilterLabelText.Contents(SelectionFilter.Empty) == "—", "Empty selection is hidden; absent contents use a language-neutral dash");
        Assets.Buildings["LiquidConduit"] = new BuildingDef { Name = "隔热液体管道" };
        Check(FilterLabelText.Name(filter) == "隔热液体管道", "Building type names come from localized definitions even when their prefab lookup differs");
    }
}
