using SmartSelection;
using UnityEngine;

internal static partial class Test
{
    private static void TestRelicSelection()
    {
        var locker = new GameObject { Cell = 20 };
        locker.Add(new KPrefabID { PrefabTag = new Tag("SetLocker") });
        locker.Add(new Demolishable());
        var selected = locker.Add(new KSelectable());
        SelectionState.Remember(selected);
        var filter = SelectionState.Current;
        Check(filter.Kind == SelectedKind.Building && filter.Key == "SetLocker", "Relic without Building replaces previous selection");
        Check(filter.Source == locker && filter.Matches(locker), "Relic source retained for silhouette and matches itself");
        var other = new GameObject();
        other.Add(new KPrefabID { PrefabTag = new Tag("SetLocker") });
        other.Add(new Demolishable());
        Check(filter.Matches(other), "Same relic type matches");
        var different = new GameObject();
        different.Add(new KPrefabID { PrefabTag = new Tag("OtherRelic") });
        different.Add(new Demolishable());
        Check(!filter.Matches(different), "Different relic type excluded");
        var loose = Item("SetLocker", 20);
        Check(!filter.Matches(loose), "Prefab tag alone cannot turn a loose item into a relic building");
        var door = Building("Door", 20);
        SelectionState.Remember(door.GetComponent<KSelectable>());
        Check(SelectionState.Current.Key == "Door" && SelectionState.Current.Matches(door), "Normal building selection still works after relic selection");
    }
}
