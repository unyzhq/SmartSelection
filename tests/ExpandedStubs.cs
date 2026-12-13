using System.Collections.Generic;
using UnityEngine;

public class Ref<T> where T : class
{
    private T value;
    public Ref(T value) { this.value = value; }
    public T Get() => value;
}
public class Movable : Component { public bool Moving = true; }
public class CancellableMove : Component
{
    public List<Ref<Movable>> movingObjects = new List<Ref<Movable>>();
    public void OnCancel(Movable movable)
    {
        movable.Moving = false;
        movingObjects.RemoveAll(reference => reference.Get() == movable);
    }
}
public class OccupyArea { public int ExtraCell = -1; public bool CheckIsOccupying(int cell) => cell == ExtraCell; }
public class Uprootable : Component
{
    public OccupyArea area;
    public int Marks;
    public void MarkForUproot(bool instantOnDebug = true) { Marks++; }
}
public class Moppable : Component { }
public class Harvestable : Component { }
public class HarvestDesignatable : Component
{
    public OccupyArea area;
    public bool Harvest;
    public bool HarvestWhenReady => Harvest;
    public void SetHarvestWhenReady(bool state) { Harvest = state; }
}
public class PrimaryElement : Component { public int DiseaseCount; }
public class Disinfectable : Component
{
    public bool Marked;
    public void MarkForDisinfect(bool force = false) { Marked = true; }
}
public class Registry<T> { public List<T> Items = new List<T>(); }
public static class Components
{
    public static Registry<Uprootable> Uprootables = new Registry<Uprootable>();
    public static Registry<HarvestDesignatable> HarvestDesignatables = new Registry<HarvestDesignatable>();
    public static Registry<Capturable> Capturables = new Registry<Capturable>();
    public static Registry<FactionAlignment> FactionAlignments = new Registry<FactionAlignment>();
}
public class Capturable : Component
{
    public bool allowCapture = true, Marked;
    public void MarkForCapture(bool mark) { Marked = mark; }
    public void MarkForCapture(bool mark, PrioritySetting priority, bool updateMarkedPriority)
    {
        Marked = mark;
        GetComponent<Prioritizable>()?.SetMasterPriority(priority);
    }
}
public class FactionAlignment : Component
{
    public FactionManager.FactionID Alignment = FactionManager.FactionID.Critter;
    public bool Targeted;
    public void SetPlayerTargeted(bool state) { Targeted = state; }
}
public class FactionManager
{
    public static FactionManager Instance = new FactionManager();
    public enum FactionID { Duplicant, Critter }
    public enum Disposition { Assist, Neutral }
    public Disposition GetDisposition(FactionID source, FactionID target) => target == FactionID.Duplicant ? Disposition.Assist : Disposition.Neutral;
}
public class AttackTool : DragTool { }
public class CaptureTool : DragTool { }
public class DisinfectTool : DragTool { }
public class MopTool : DragTool { }
public class HarvestTool : DragTool
{
    public bool Harvest = true;
    private bool IsOptionOn(string name) => name == "HARVEST_WHEN_READY" ? Harvest : !Harvest;
}
public class EmptyPipeTool : FilteredDragTool { }
public class DisconnectTool : FilteredDragTool { }
[System.Flags]
public enum UtilityConnections { Left = 1, Right = 2, Up = 4, Down = 8 }
public enum ConduitType { None, Gas, Liquid, Solid, MAX }
public class Conduit : Component { public ConduitType type; }
public class SolidConduit : Component { }
public interface IEmptyConduitWorkable { void EmptyContents(); void MarkForEmptying(); }
public class FakeEmptyWorkable : Component, IEmptyConduitWorkable
{
    public int Marks, Empties;
    public void EmptyContents() { Empties++; }
    public void MarkForEmptying() { Marks++; }
}
public class ConduitFlow
{
    public struct ConduitContents { public float mass; public SimHashes element; }
    public Dictionary<int, ConduitContents> Values = new Dictionary<int, ConduitContents>();
    public ConduitContents GetContents(int cell) => Values.TryGetValue(cell, out var value) ? value : default;
}
public class SolidConduitFlow
{
    public struct Handle { public Pickupable Value; public bool IsValid() => Value != null; }
    public struct ConduitContents { public Handle pickupableHandle; }
    public Dictionary<int, Pickupable> Values = new Dictionary<int, Pickupable>();
    public ConduitContents GetContents(int cell) => new ConduitContents
        { pickupableHandle = new Handle { Value = Values.TryGetValue(cell, out var value) ? value : null } };
    public Pickupable GetPickupable(Handle handle) => handle.Value;
}
public static class DebugHandler { public static bool InstantBuildMode; }
public static class OverlayModes
{
    public static class Harvest { public const string ID = "Harvest"; }
}
public class OverlayScreen
{
    public static OverlayScreen Instance;
    public string Mode;
    public string GetMode() => Mode;
}
