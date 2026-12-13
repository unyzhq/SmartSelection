using System;
using SmartSelection;
using UnityEngine;

internal static partial class Test
{
    private static void ExpandedTests()
    {
        ToolGesture.Reset(); SelectionState.Reset();
        Array.Clear(Grid.Objects, 0, Grid.Objects.Length);
        var plant = Item("Mealwood", 3);
        plant.GetComponent<KPrefabID>().IsPlant = true;
        var uproot = plant.Add(new Uprootable { area = new OccupyArea { ExtraCell = 4 } });
        var harvestable = plant.Add(new HarvestDesignatable { area = uproot.area });
        plant.Add(new Harvestable());
        Components.Uprootables.Items.Add(uproot);
        Components.HarvestDesignatables.Items.Add(harvestable);
        var otherPlant = Item("BristleBlossom", 3);
        otherPlant.GetComponent<KPrefabID>().IsPlant = true;
        var otherUproot = otherPlant.Add(new Uprootable());
        var otherHarvest = otherPlant.Add(new HarvestDesignatable());
        Components.Uprootables.Items.Add(otherUproot);
        Components.HarvestDesignatables.Items.Add(otherHarvest);
        SelectionState.Remember(plant.GetComponent<KSelectable>());
        Check(SelectionState.Current.Kind == SelectedKind.Plant, "Plants take precedence over pickupable identity");
        var dig = new DigTool(); Begin(dig);
        int digCalls = InterfaceTool.ActiveConfig.DigAction.Calls;
        Prefix(typeof(DigPatch), dig, 4, 0);
        Check(uproot.Marks == 1 && otherUproot.Marks == 0, "Uproot selected plant type through its occupied area");
        Check(InterfaceTool.ActiveConfig.DigAction.Calls == digCalls, "Plant digging must not mark mineral tasks");
        var harvest = new HarvestTool(); Begin(harvest);
        Prefix(typeof(HarvestPatch), harvest, 3);
        Check(harvestable.Harvest && !otherHarvest.Harvest, "Harvest toggles only selected plant type");
        int otherPriority = otherPlant.GetComponent<Prioritizable>().Changes;
        harvest.Harvest = false; Prefix(typeof(HarvestPatch), harvest, 3);
        Check(!harvestable.Harvest && plant.CancelEvents == 1 && otherPlant.CancelEvents == 0,
            "Disable harvest cancels only matching plant's harvest");
        Check(otherPlant.GetComponent<Prioritizable>().Changes == otherPriority, "Excluded plant priority is untouched");
        var priority = new PrioritizeTool(); Begin(priority);
        int plantPriority = plant.GetComponent<Prioritizable>().Changes;
        Prefix(typeof(PriorityCellPatch), priority, 4);
        Check(plant.GetComponent<Prioritizable>().Changes == plantPriority + 1, "Plant priority works over occupied cells");
        var cancel = new CancelTool(); Begin(cancel);
        Prefix(typeof(CancelPatch), cancel, 4);
        Check(plant.CancelEvents == 2 && otherPlant.CancelEvents == 0, "Cancel only selected plant type");

        var hatch = Animal("Hatch", 5);
        var hatch2 = Animal("Hatch", 6);
        var drecko = Animal("Drecko", 5);
        SelectionState.Remember(hatch.GetComponent<KSelectable>());
        Check(SelectionState.Current.Kind == SelectedKind.Animal, "Creature selection must not become generic pickupable");
        var attack = new AttackTool(); Begin(attack);
        Prefix(typeof(AttackPatch), attack, new Vector3 { x = 5 }, new Vector3 { x = 5 });
        Check(hatch.GetComponent<FactionAlignment>().Targeted && !hatch2.GetComponent<FactionAlignment>().Targeted
            && !drecko.GetComponent<FactionAlignment>().Targeted, "Attack intersects species and dragged rectangle");
        var capture = new CaptureTool(); Begin(capture);
        hatch2.GetComponent<Capturable>().allowCapture = false;
        Prefix(typeof(CapturePatch), capture, new Vector3 { x = 6 }, new Vector3 { x = 5 });
        Check(hatch.GetComponent<Capturable>().Marked && !hatch2.GetComponent<Capturable>().Marked
            && !drecko.GetComponent<Capturable>().Marked, "Capture honors species, reverse drag and eligibility");
        Begin(cancel); Prefix(typeof(CancelPatch), cancel, 5);
        Check(hatch.CancelEvents == 1 && drecko.CancelEvents == 0, "Animal cancellation uses the general event for all attached orders");
        Check(!hatch.GetComponent<Capturable>().Marked, "Animal cancellation must explicitly clear capture, which does not subscribe to the general Cancel event");

        var marker = Destination(7, hatch, hatch2);
        Grid.Objects[7, (int)ObjectLayer.MovePlacer] = marker.gameObject;
        var animalFilter = SelectionState.Current;
        Check(animalFilter.Matches(marker.gameObject), "Homogeneous destination matches its associated animal type");
        SelectionState.Remember(marker.GetComponent<KSelectable>());
        Check(SelectionState.Current.Kind == SelectedKind.Animal && SelectionState.Current.Key == "Hatch",
            "Selecting a move marker resolves the associated animal type");
        Begin(priority);
        int animalPriority = hatch.GetComponent<Prioritizable>().Changes;
        Prefix(typeof(PriorityCellPatch), priority, 7);
        Check(marker.GetComponent<Prioritizable>().Changes == 1 && hatch.GetComponent<Prioritizable>().Changes == animalPriority,
            "Priority on destination must update only the destination");
        hatch.GetComponent<Prioritizable>().Eligible = false;
        Prefix(typeof(PriorityCellPatch), priority, 5);
        Check(marker.GetComponent<Prioritizable>().Changes == 1, "Animal priority must not redirect to its remote migration marker");
        marker.movingObjects.Add(new Ref<Movable>(drecko.GetComponent<Movable>()));
        Prefix(typeof(PriorityCellPatch), priority, 7);
        Check(marker.GetComponent<Prioritizable>().Changes == 1, "Mixed-type shared destination priority must remain unchanged");
        Begin(cancel); Prefix(typeof(CancelPatch), cancel, 7);
        Check(!hatch.GetComponent<Movable>().Moving && !hatch2.GetComponent<Movable>().Moving
            && drecko.GetComponent<Movable>().Moving && marker.movingObjects.Count == 1,
            "Destination cancellation removes only matching types from a mixed queue");

        var proxy = new GameObject(); proxy.Add(new CellSelectionObject { SelectedCell = 0 });
        Grid.Element[0] = new Element { id = SimHashes.DirtyWater, IsSolid = false, IsLiquid = true };
        Grid.Element[1] = new Element { id = SimHashes.Water, IsSolid = false, IsLiquid = true };
        SelectionState.Remember(proxy.Add(new KSelectable()));
        Check(SelectionState.Current.Kind == SelectedKind.Liquid, "Liquid proxy replaces previous animal filter");
        var mop = new MopTool(); Begin(mop);
        Check(Prefix(typeof(MopPatch), mop, 0) && !Prefix(typeof(MopPatch), mop, 1), "Mop only matching liquid and retain vanilla eligibility");
        Begin(mop, false); Check(Prefix(typeof(MopPatch), mop, 1), "Normal mop remains unfiltered");
        var mopTask = new GameObject { Cell = 0 }; mopTask.Add(new Moppable());
        Check(SelectionState.Current.Matches(mopTask), "Liquid filters also resolve existing mop orders");

        var dirtyItem = Item("Dirt", 2); var otherItem = Item("IronOre", 2);
        dirtyItem.GetComponent<Pickupable>().objectLayerListItem.nextItem = otherItem.GetComponent<Pickupable>().objectLayerListItem;
        Grid.Objects[2, (int)ObjectLayer.Pickupables] = dirtyItem;
        dirtyItem.Add(new PrimaryElement { DiseaseCount = 100 }); otherItem.Add(new PrimaryElement { DiseaseCount = 100 });
        var disinfectable = dirtyItem.Add(new Disinfectable()); var excludedDisinfectable = otherItem.Add(new Disinfectable());
        SelectionState.Remember(dirtyItem.GetComponent<KSelectable>());
        var disinfect = new DisinfectTool(); Begin(disinfect); Prefix(typeof(DisinfectPatch), disinfect, 2);
        Check(disinfectable.Marked && !excludedDisinfectable.Marked, "Disinfection must filter every stacked item");

        var pipe = Pipe("LiquidConduit", 0, ConduitType.Liquid, SimHashes.DirtyWater);
        var insulated = Pipe("InsulatedLiquidConduit", 1, ConduitType.Liquid, SimHashes.DirtyWater);
        var cleanPipe = Pipe("LiquidConduit", 2, ConduitType.Liquid, SimHashes.Water);
        var gasPipe = Pipe("GasConduit", 0, ConduitType.Gas, SimHashes.Oxygen);
        SelectionState.Remember(pipe.GetComponent<KSelectable>());
        Check(SelectionState.Current.Matches(cleanPipe) && !SelectionState.Current.Matches(insulated), "Normal pipe identity ignores contents");
        Check(SelectionState.Current.Contents.Matches(insulated) && !SelectionState.Current.Contents.Matches(cleanPipe)
            && !SelectionState.Current.Contents.Matches(gasPipe), "Contents identity crosses pipe prefabs but not material/transport types");
        var empty = new EmptyPipeTool(); Begin(empty);
        Prefix(typeof(EmptyPipePatch), empty, 0); Prefix(typeof(EmptyPipePatch), empty, 1); Prefix(typeof(EmptyPipePatch), empty, 2);
        Check(pipe.GetComponent<FakeEmptyWorkable>().Marks == 1 && insulated.GetComponent<FakeEmptyWorkable>().Marks == 1
            && cleanPipe.GetComponent<FakeEmptyWorkable>().Marks == 0 && gasPipe.GetComponent<FakeEmptyWorkable>().Marks == 0,
            "Empty only matching contents including overlapping transport layers");
        Check(cleanPipe.GetComponent<Prioritizable>().Changes == 0, "Excluded pipes keep their priority");
        Game.Instance.liquidConduitFlow.Values[0] = new ConduitFlow.ConduitContents { mass = 1, element = SimHashes.Water };
        Check(SelectionState.Current.Contents.Matches(insulated) && !SelectionState.Current.Contents.Matches(pipe),
            "Selected contents are frozen even if the source pipe changes");
        empty.LayerEnabled = false; Prefix(typeof(EmptyPipePatch), empty, 1);
        Check(insulated.GetComponent<FakeEmptyWorkable>().Marks == 1, "Pipe filtering intersects original layer toggles");
        empty.LayerEnabled = true; DebugHandler.InstantBuildMode = true; Prefix(typeof(EmptyPipePatch), empty, 1);
        Check(insulated.GetComponent<FakeEmptyWorkable>().Empties == 1, "Instant empty uses vanilla immediate API");
        DebugHandler.InstantBuildMode = false;
        Game.Instance.liquidConduitFlow.Values[0] = default;
        SelectionState.Remember(pipe.GetComponent<KSelectable>()); Begin(empty); Prefix(typeof(EmptyPipePatch), empty, 1);
        Check(SelectionState.Current.Contents == null && insulated.GetComponent<FakeEmptyWorkable>().Marks == 1,
            "Selecting an empty pipe must not fall back to emptying all same-type pipes");

        var rail = Building("SolidConduit", 3); rail.Add(new SolidConduit()); rail.Add(new FakeEmptyWorkable());
        Game.Instance.solidConduitFlow.Values[3] = dirtyItem.GetComponent<Pickupable>();
        SelectionState.Remember(rail.GetComponent<KSelectable>());
        Check(SelectionState.Current.Contents.Item == "Dirt", "Conveyor contents use cargo prefab identity");
        Game.Instance.solidConduitFlow.Values[3] = otherItem.GetComponent<Pickupable>();
        Check(!SelectionState.Current.Contents.Matches(rail), "Different conveyor cargo must not match");

        SelectionState.Remember(pipe.GetComponent<KSelectable>());
        var disconnect = new DisconnectTool(); Begin(disconnect);
        UtilityConnections edges = UtilityConnections.Right;
        Check(!DisconnectPatch.Allow(disconnect, 0, pipe, ref edges), "Disconnect must not sever a different-type neighbour");
        var samePipe = Pipe("LiquidConduit", 1, ConduitType.Liquid, SimHashes.Oxygen);
        edges = UtilityConnections.Right;
        Check(DisconnectPatch.Allow(disconnect, 0, pipe, ref edges) && edges == UtilityConnections.Right,
            "Disconnect same-type pipes regardless of their contents");
        edges = UtilityConnections.Left;
        Check(!DisconnectPatch.Allow(disconnect, 1, insulated, ref edges), "Disconnect rejects nonselected pipe types");

        foreach (DragTool tool in new DragTool[] { new AttackTool(), new CaptureTool(), new MopTool(), new DisinfectTool(),
            new HarvestTool(), new EmptyPipeTool(), new DisconnectTool() })
        {
            ToolGesture.Reset(); Input.Ctrl = Input.MouseDown = Input.MouseHeld = true;
            var controller = new PlayerController { ActiveTool = tool };
            ToolGesture.Update(controller); ToolGesture.Update(controller);
            Check(tool.Downs == 1 && ToolGesture.TryGetFilter(tool, out _), tool.GetType().Name + " Ctrl forwarding");
            Input.Ctrl = Input.MouseDown = Input.MouseHeld = false;
            ToolGesture.Update(controller);
            Check(tool.Ups == 1 && tool.FilterVisibleAtUp, tool.GetType().Name + " filtered release");
        }
    }

    private static GameObject Animal(string type, int cell)
    {
        var animal = Item(type, cell);
        animal.GetComponent<KPrefabID>().IsAnimal = true;
        animal.Add(new Movable());
        Components.FactionAlignments.Items.Add(animal.Add(new FactionAlignment()));
        Components.Capturables.Items.Add(animal.Add(new Capturable()));
        return animal;
    }
    private static CancellableMove Destination(int cell, params GameObject[] animals)
    {
        var marker = new GameObject { Cell = cell };
        marker.Add(new KSelectable()); marker.Add(new Prioritizable());
        var move = marker.Add(new CancellableMove());
        foreach (var animal in animals) move.movingObjects.Add(new Ref<Movable>(animal.GetComponent<Movable>()));
        return move;
    }
    private static GameObject Pipe(string prefab, int cell, ConduitType type, SimHashes element)
    {
        var target = Building(prefab, cell);
        target.Add(new Conduit { type = type }); target.Add(new FakeEmptyWorkable());
        ObjectLayer layer = type == ConduitType.Gas ? ObjectLayer.GasConduit : ObjectLayer.LiquidConduit;
        target.GetComponent<Building>().Def.ObjectLayer = layer;
        Grid.Objects[cell, (int)layer] = target;
        var flow = type == ConduitType.Gas ? Game.Instance.gasConduitFlow : Game.Instance.liquidConduitFlow;
        flow.Values[cell] = new ConduitFlow.ConduitContents { mass = 1, element = element };
        return target;
    }
}
