using UnityEngine;

namespace SmartSelection
{
    internal static class FilterLabelText
    {
        internal static string TitleForLocale(string locale)
        {
            string code = (locale ?? "").ToLowerInvariant();
            if (code.StartsWith("zh"))
                return code.Contains("tw") || code.Contains("hant") || code.Contains("hk") ? "智慧選取" : "智能选取";
            if (code.StartsWith("ko")) return "스마트 선택";
            if (code.StartsWith("ru")) return "Умное выделение";
            if (code.StartsWith("ja")) return "スマート選択";
            return "SmartSelection";
        }

        internal static string Name(SelectionFilter filter)
        {
            if (filter == null || filter.Kind == SelectedKind.None) return null;
            if (filter.Kind == SelectedKind.Tile || filter.Kind == SelectedKind.Liquid)
                return ElementName(filter.ElementId);
            if (filter.Kind == SelectedKind.Building)
            {
                BuildingDef definition = Assets.GetBuildingDef(filter.Key);
                if (definition != null) return Util.StripTextFormatting(definition.Name);
            }
            // Resolve the type, not the source object's nickname or the move marker's name.
            return PrefabName(filter.Key, filter.Source);
        }

        internal static string Contents(SelectionFilter filter)
        {
            if (filter?.Contents == null) return "—";
            PipeContents contents = filter.Contents;
            return contents.Type == ConduitType.Solid ? PrefabName(contents.Item, null) : ElementName(contents.Element);
        }

        private static string ElementName(SimHashes id)
        {
            Element element = ElementLoader.FindElementByHash(id);
            return element != null ? Util.StripTextFormatting(element.name) : id.ToString();
        }

        private static string PrefabName(string key, GameObject source)
        {
            GameObject prefab = string.IsNullOrEmpty(key) ? null : Assets.TryGetPrefab(new Tag(key));
            KSelectable selectable = prefab != null ? prefab.GetComponent<KSelectable>() : null;
            if (selectable == null && source != null && source.GetComponent<CancellableMove>() == null)
                selectable = source.GetComponent<KSelectable>();
            return selectable != null ? Util.StripTextFormatting(selectable.GetName()) : key;
        }
    }
}
