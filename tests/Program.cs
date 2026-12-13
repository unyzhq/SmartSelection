using System;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using SmartSelection;
using UnityEngine;

internal static partial class Test
{
    private static int assertions;
    internal static object Call(Type type, string method, params object[] args) =>
        type.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, args);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }
    private static GameObject Item(string id, int cell)
    {
        var go = new GameObject { Cell = cell };
        go.Add(new KPrefabID { PrefabTag = new Tag(id) });
        var pickup = go.Add(new Pickupable());
        pickup.objectLayerListItem = new ObjectLayerListItem { gameObject = go };
        go.Add(new KSelectable()); go.Add(new Clearable()); go.Add(new Prioritizable());
        return go;
    }
    private static GameObject Building(string id, int cell)
    {
        var go = new GameObject { Cell = cell };
        go.Add(new Building { Def = new BuildingDef { PrefabID = id } });
        go.Add(new KSelectable()); go.Add(new Prioritizable());
        return go;
    }
    private static void Begin(DragTool tool, bool ctrl = true)
    {
        Input.Ctrl = ctrl;
        ToolGesture.Begin(tool);
    }
    private static bool Prefix(Type type, params object[] args) => (bool)Call(type, "Prefix", args);

    private static void Main(string[] args)
    {
        Grid.Solid[1] = Grid.Solid[2] = true;
        Grid.Element[1] = new Element { id = SimHashes.SandStone };
        Grid.Element[2] = new Element { id = SimHashes.Granite };
        var proxy = new GameObject();
        proxy.Add(new CellSelectionObject { SelectedCell = 1 });
        var selected = proxy.Add(new KSelectable());
        SelectionState.Remember(selected);
        Check(SelectionState.Current.Kind == SelectedKind.Tile, "Unmarked natural cells must be remembered");
        Check(SelectionState.Current.Cell == 1, "Store the selected cell, not the cursor cell");
        var dig = new DigTool(); Begin(dig);
        Check(!Prefix(typeof(DigPatch), dig, 1, 0), "Filtered dig replaces the cell operation");
        Check(InterfaceTool.ActiveConfig.DigAction.Calls == 1, "A matching cell without DigPlacer must be diggable");
        Prefix(typeof(DigPatch), dig, 2, 0);
        Prefix(typeof(DigPatch), dig, -1, 0);
        Check(InterfaceTool.ActiveConfig.DigAction.Calls == 1, "Different and invalid cells must be excluded");
        dig.LayerEnabled = false; Prefix(typeof(DigPatch), dig, 1, 0);
        Check(InterfaceTool.ActiveConfig.DigAction.Calls == 1, "Respect the original Tiles toggle");
        var sandstoneFilter = SelectionState.Current;
        var building = Building("Ladder", 1);
        Check(!sandstoneFilter.Matches(building), "A building in sandstone must not match a mineral filter");
        var marker = new GameObject { Cell = 1 }; marker.Add(new Diggable());
        Check(sandstoneFilter.Matches(marker), "Match the dig task on a selected element");
        marker.Cell = 2; Check(!sandstoneFilter.Matches(marker), "Reject dig tasks of other elements");
        Grid.Foundation[1] = true;
        Check(!sandstoneFilter.MatchesCell(1), "Constructed tiles must not count as natural minerals");
        Grid.Foundation[1] = false;
        SelectionState.Remember(building.GetComponent<KSelectable>());
        Check(SelectionState.Current.Kind == SelectedKind.Building, "Cycling to a building must replace the mineral filter");
        Check(ToolGesture.TryGetFilter(dig, out var frozen) && frozen == sandstoneFilter, "An active drag keeps its original snapshot");
        var underConstruction = new GameObject();
        underConstruction.Add(new BuildingUnderConstruction { Def = new BuildingDef { PrefabID = "Ladder" } });
        Check(SelectionState.Current.Matches(underConstruction), "Finished and unfinished copies share building identity");
        var dirt = Item("Dirt", 3); var iron = Item("IronOre", 3); var dirt2 = Item("Dirt", 3);
        dirt.GetComponent<Pickupable>().objectLayerListItem.nextItem = iron.GetComponent<Pickupable>().objectLayerListItem;
        iron.GetComponent<Pickupable>().objectLayerListItem.nextItem = dirt2.GetComponent<Pickupable>().objectLayerListItem;
        Grid.Objects[3, (int)ObjectLayer.Pickupables] = dirt;
        Grid.Objects[3, (int)ObjectLayer.Building] = building;
        SelectionState.Remember(dirt.GetComponent<KSelectable>());
        Check(SelectionState.Current.Kind == SelectedKind.Pickupable, "Cycling to an item replaces the previous filter");
        SelectionState.Remember(null);
        Check(SelectionState.Current.Matches(dirt), "Deselecting preserves the remembered type");
        var clear = new ClearTool(); Begin(clear);
        Prefix(typeof(ClearPatch), clear, 3);
        Check(dirt.GetComponent<Clearable>().Marked && dirt2.GetComponent<Clearable>().Marked, "Sweep every matching stacked item");
        Check(!iron.GetComponent<Clearable>().Marked && iron.GetComponent<Prioritizable>().Changes == 0, "Excluded items retain both sweep and priority state");
        Check(dirt.GetComponent<Prioritizable>().Changes == 1, "Matched sweep applies selected priority");
        var priority = new PrioritizeTool(); Begin(priority);
        object[] priorityArgs = { priority, iron, true };
        Check(!(bool)Call(typeof(PriorityPatch), "Prefix", priorityArgs) && !(bool)priorityArgs[2], "Reject nonmatching priority targets and report false");
        Check(Prefix(typeof(PriorityPatch), priority, dirt2, false), "Matching priority targets use original eligibility checks");
        Input.Ctrl = false;
        Check(ToolGesture.TryGetFilter(priority, out _), "Releasing Ctrl before the mouse must not unfilter the drag");
        ToolGesture.End(priority);
        Check(Prefix(typeof(PriorityPatch), priority, iron, false), "No gesture must not affect unrelated priority changes");
        Begin(priority, false);
        Check(Prefix(typeof(PriorityPatch), priority, iron, false), "Normal gestures must preserve vanilla behavior");
        iron.GetComponent<Clearable>().Marked = true;
        var cancel = new CancelTool(); Begin(cancel);
        Check(!Prefix(typeof(CancelCompletePatch), cancel), "Filtered cancel must preserve attack/capture commands");
        Prefix(typeof(CancelPatch), cancel, 3);
        Check(!dirt.GetComponent<Clearable>().Marked && !dirt2.GetComponent<Clearable>().Marked, "Cancel every matching stacked item");
        Check(iron.GetComponent<Clearable>().Marked && iron.CancelEvents == 0, "Cancellation must not fan out to other stacked types");
        Check(building.CancelEvents == 0, "Cancel must not touch unrelated layers");
        Check(CancelPatch.DispatchFilter == null, "Cancellation scope must be released");
        Check(Prefix(typeof(CancelClearablePatch), iron.GetComponent<Clearable>()), "Unrelated cleanup/storage cancellation must stay vanilla");
        cancel.LayerEnabled = false;
        dirt.GetComponent<Clearable>().Marked = true;
        Prefix(typeof(CancelPatch), cancel, 3);
        Check(dirt.GetComponent<Clearable>().Marked, "Cancel must intersect the game's layer filter");
        Begin(cancel, false);
        Check(Prefix(typeof(CancelPatch), cancel, 3) && Prefix(typeof(CancelCompletePatch), cancel), "Normal cancel keeps both original paths");
        SelectionState.Remember(building.GetComponent<KSelectable>());
        var deconstruct = new DeconstructTool(); Begin(deconstruct);
        Prefix(typeof(DeconstructPatch), deconstruct, 3);
        Check(building.DeconstructEvents == 1, "Matching deconstruction is preserved");
        deconstruct.LayerEnabled = false; Prefix(typeof(DeconstructPatch), deconstruct, 3);
        Check(building.DeconstructEvents == 1, "Deconstruction respects original layer filters");
        SelectionState.Reset(); Begin(priority);
        Check(!Prefix(typeof(PriorityPatch), priority, dirt, false), "Ctrl without a filter must not modify everything");
        Begin(dig); Prefix(typeof(DigPatch), dig, 1, 0);
        Check(InterfaceTool.ActiveConfig.DigAction.Calls == 1, "Ctrl without a filter must not dig everything");
        Check(!ToolCompatibility.IsSupported(new FakeClearTool()), "Similar names must not enable unrelated tools");
        Check(!ToolCompatibility.IsSupported(new CustomDigTool()), "Unknown subclasses must not be implicitly opted in");
        var sweep = new PeterHan.SweepByType.FilteredClearTool();
        Check(!ToolCompatibility.IsSupported(sweep), "Disabled SweepByType must not be registered");
        var mod = new KMod.Mod { staticID = "PeterHan.SweepByType", Enabled = false,
            loaded_mod_data = new KMod.LoadedModData { dlls = new[] { Assembly.GetExecutingAssembly() } } };
        var harmony = new HarmonyLib.Harmony(); ToolCompatibility.Configure(harmony, new[] { mod });
        Check(harmony.PatchCount == 0, "Disabled mod must not install its adapter");
        mod.Enabled = true; ToolCompatibility.Configure(harmony, new[] { mod });
        Check(ToolCompatibility.IsSupported(sweep) && harmony.PatchCount == 1, "Enabled mod registers its exact type");
        SelectionState.Remember(dirt.GetComponent<KSelectable>()); Begin(sweep);
        Check(!(bool)Call(typeof(ToolCompatibility), "BeforeSweepItem", sweep, iron), "SweepByType rejects the entire nonmatching operation");
        Check((bool)Call(typeof(ToolCompatibility), "BeforeSweepItem", sweep, dirt), "SweepByType retains its own category checks for matching items");
        ToolGesture.Reset();
        var controller = new PlayerController { ActiveTool = clear };
        Input.Ctrl = Input.MouseDown = Input.MouseHeld = true;
        UnityEngine.EventSystems.EventSystem.current = new UnityEngine.EventSystems.EventSystem { Blocked = true };
        ToolGesture.Update(controller); Check(clear.Downs == 0, "UI clicks must not start a forwarded drag");
        UnityEngine.EventSystems.EventSystem.current.Blocked = false;
        ToolGesture.Update(controller); ToolGesture.Update(controller);
        Check(clear.Downs == 1, "Forward mouse down exactly once");
        Input.MouseDown = Input.MouseHeld = Input.Ctrl = false;
        ToolGesture.Update(controller); ToolGesture.Update(controller);
        Check(clear.Ups == 1 && clear.FilterVisibleAtUp, "Submit once with the snapshot still active");
        Begin(clear); controller.ActiveTool = cancel; ToolGesture.Update(controller);
        Check(clear.Cancels == 1 && cancel.Ups == 0, "Switching tools must cancel the original, not submit the new tool");
        controller.ActiveTool = clear; Begin(clear); Application.isFocused = false;
        ToolGesture.Update(controller);
        Check(clear.Cancels == 2 && !ToolGesture.TryGetFilter(clear, out _), "Losing focus cancels without applying work");
        Application.isFocused = true;
        KInputManager.currentControllerIsGamepad = true;
        Begin(clear);
        Check(!ToolGesture.TryGetFilter(clear, out _), "Mouse forwarding must not take over gamepad gestures");
        KInputManager.currentControllerIsGamepad = false;
        Begin(clear); Call(typeof(CancelDragPatch), "Postfix", clear);
        Check(!ToolGesture.TryGetFilter(clear, out _), "Escape/right-click cancellation clears the gesture");
        Begin(clear); var error = new InvalidOperationException();
        Check(Call(typeof(EndDragPatch), "Finalizer", clear, error) == error && !ToolGesture.TryGetFilter(clear, out _), "Exceptions release the gesture without swallowing the failure");
        Call(typeof(GameCleanupPatch), "Prefix");
        Check(SelectionState.Current.Kind == SelectedKind.None, "Unloading a save clears state");
        // Exercise the forwarding path, not just the per-object filtering prefixes.
        foreach (DragTool tool in new DragTool[] { new CancelTool(), new PrioritizeTool() })
        {
            controller.ActiveTool = tool;
            SelectionState.Remember(dirt.GetComponent<KSelectable>());
            Input.Ctrl = Input.MouseDown = Input.MouseHeld = true;
            ToolGesture.Update(controller);
            ToolGesture.Update(controller);
            Check(tool.Downs == 1 && ToolGesture.TryGetFilter(tool, out _),
                tool.GetType().Name + " must receive a forwarded Ctrl down exactly once");
            Input.Ctrl = Input.MouseDown = Input.MouseHeld = false;
            ToolGesture.Update(controller);
            ToolGesture.Update(controller);
            Check(tool.Ups == 1 && tool.FilterVisibleAtUp,
                tool.GetType().Name + " must receive a forwarded up with its filter intact");
        }
        // Reproduce the reported order: item first, then an unmarked mineral proxy.
        SelectionState.Remember(dirt.GetComponent<KSelectable>());
        SelectionState.Remember(selected);
        Check(Grid.Objects[1, (int)ObjectLayer.DigPlacer] == null
            && SelectionState.Current.Kind == SelectedKind.Tile
            && SelectionState.Current.ElementId == SimHashes.SandStone
            && ToolGesture.DisplayFilter == SelectionState.Current,
            "An unmarked mineral selection must replace the previous item and its highlight source");
        ExpandedTests();
        LabelAndHarvestTests();
        if (args.Length == 2) VerifyPatchTargets(args[0], args[1]);
        TestRelicSelection();
        TestMaskTransforms();
        Console.WriteLine($"PASS: {assertions} assertions (production logic with headless game boundary)");
    }

    private static void VerifyPatchTargets(string gameAssembly, string sweepAssembly)
    {
        using var gameFile = File.OpenRead(gameAssembly);
        using var gamePe = new PEReader(gameFile);
        var metadata = gamePe.GetMetadataReader();
        foreach (Type patch in Assembly.GetExecutingAssembly().GetTypes())
        {
            var attribute = patch.GetCustomAttribute<HarmonyLib.HarmonyPatch>();
            if (attribute == null) continue;
            Check(HasMethod(metadata, attribute.Target.FullName, attribute.Method),
                "Missing game patch target: " + attribute.Target.FullName + "." + attribute.Method);
        }
        using var sweepFile = File.OpenRead(sweepAssembly);
        using var sweepPe = new PEReader(sweepFile);
        Check(HasMethod(sweepPe.GetMetadataReader(), "PeterHan.SweepByType.FilteredClearTool", "MarkForClear"),
            "Installed SweepByType must have the per-item adapter target");
        Console.WriteLine("PASS: patch target names verified against installed game and SweepByType assemblies");
    }
    private static bool HasMethod(MetadataReader metadata, string typeName, string methodName)
    {
        foreach (var handle in metadata.TypeDefinitions)
        {
            var type = metadata.GetTypeDefinition(handle);
            string ns = metadata.GetString(type.Namespace);
            if ((ns.Length == 0 ? "" : ns + ".") + metadata.GetString(type.Name) != typeName) continue;
            foreach (var method in type.GetMethods())
                if (metadata.GetString(metadata.GetMethodDefinition(method).Name) == methodName) return true;
        }
        return false;
    }
    private class FakeClearTool : DragTool { }
    private class CustomDigTool : DigTool { }
}


