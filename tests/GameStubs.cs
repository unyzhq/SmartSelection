// Small headless game boundary. Tests compile the production filtering/gesture sources.
// Native Unity rendering, input dispatch and Harmony detours still require in-game checks.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    public class Component
    {
        public GameObject gameObject;
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
        public void Trigger(int hash) => gameObject.Trigger(hash);
    }
    public class GameObject
    {
        private readonly List<Component> components = new List<Component>();
        public int Cell;
        public int CancelEvents, DeconstructEvents;
        public T Add<T>(T component) where T : Component { component.gameObject = this; components.Add(component); return component; }
        public T GetComponent<T>() where T : class
        {
            foreach (var component in components) if (component is T match) return match;
            return null;
        }
        public void Trigger(int hash)
        {
            if (hash == (int)GameHashes.MarkForDeconstruct) DeconstructEvents++;
            if (hash != (int)GameHashes.Cancel) return;
            CancelEvents++;
            Clearable clearable = GetComponent<Clearable>();
            if (clearable != null && (bool)Test.Call(typeof(SmartSelection.CancelClearablePatch), "Prefix", clearable))
                for (var item = GetComponent<Pickupable>().objectLayerListItem; item != null; item = item.nextItem)
                    item.gameObject.GetComponent<Clearable>()?.CancelClearing();
        }
    }
    public struct Vector3 { public float x, y, z; }
    public enum KeyCode { LeftControl, RightControl }
    public static class Input
    {
        public static bool Ctrl, MouseDown, MouseHeld;
        public static bool GetKey(KeyCode key) => Ctrl;
        public static bool GetMouseButton(int button) => MouseHeld;
        public static bool GetMouseButtonDown(int button) => MouseDown;
    }
    public static class Application { public static bool isFocused = true; }
    public static class Debug { public static void Log(string s) { } public static void LogWarning(string s) { } }
}
namespace UnityEngine.EventSystems
{
    public class RaycastResult { }
    public class PointerEventData { public UnityEngine.Vector3 position; public PointerEventData(EventSystem system) { } }
    public class EventSystem
    {
        public static EventSystem current;
        public bool Blocked;
        public void RaycastAll(PointerEventData data, List<RaycastResult> hits) { if (Blocked) hits.Add(new RaycastResult()); }
    }
}
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public class HarmonyPatch : Attribute
    {
        public Type Target; public string Method;
        public HarmonyPatch(Type target, string method) { Target = target; Method = method; }
    }
    public class HarmonyMethod { public HarmonyMethod(Type type, string name) { } }
    public class Harmony
    {
        public int PatchCount;
        public void Patch(MethodInfo method, HarmonyMethod prefix) { PatchCount++; }
    }
    public static class AccessTools
    {
        public static MethodInfo Method(Type type, string name) => type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
        public static MethodInfo DeclaredMethod(Type type, string name, Type[] args) =>
            type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, args, null);
    }
}
namespace KMod
{
    public class LoadedModData { public ICollection<Assembly> dlls; }
    public class Mod
    {
        public string staticID;
        public LoadedModData loaded_mod_data;
        public bool Enabled;
        public bool IsEnabledForActiveDlc() => Enabled;
    }
}
public enum SimHashes { Void, SandStone, Granite, Water, DirtyWater, Oxygen }
public enum ObjectLayer { Building, Pickupables, DigPlacer, LiquidConduit, GasConduit, SolidConduit, MovePlacer, NumLayers }
public enum GameHashes { Cancel = 2127324410, MarkForDeconstruct = -790448070 }
public struct Tag
{
    private string value;
    public Tag(string value) { this.value = value; }
    public override string ToString() => value;
}
public class Element { public SimHashes id; public bool IsSolid = true; public bool IsLiquid; public string name; }
public static class Grid
{
    public static UnityEngine.GameObject[,] Objects = new UnityEngine.GameObject[8, (int)ObjectLayer.NumLayers];
    public static Element[] Element = new Element[8];
    public static bool[] Solid = new bool[8], Foundation = new bool[8];
    public static bool IsValidCell(int cell) => cell >= 0 && cell < 8;
    public static int PosToCell(UnityEngine.GameObject target) => target.Cell;
    public static void PosToXY(UnityEngine.Vector3 pos, out int x, out int y) { x = (int)pos.x; y = (int)pos.y; }
    public static void CellToXY(int cell, out int x, out int y) { x = cell; y = 0; }
    public static int OffsetCell(int cell, int dx, int dy) => cell + dx + dy * 8;
}
public class BuildingDef { public string PrefabID; public ObjectLayer ObjectLayer; public string Name; }
public class Building : UnityEngine.Component { public BuildingDef Def; }
public class BuildingUnderConstruction : Building { }
public class KSelectable : UnityEngine.Component { public string Name; public string GetName() => Name; }
public class CellSelectionObject : UnityEngine.Component { public int SelectedCell; }
public class Diggable : UnityEngine.Component { }
public class MinionIdentity : UnityEngine.Component { }
public class KPrefabID : UnityEngine.Component
{
    public Tag PrefabTag;
    public bool IsMinion;
    public bool IsAnimal, IsPlant;
    public bool HasTag(Tag tag) => tag.ToString() == "Creature" ? IsAnimal
        : tag.ToString() == "Plant" ? IsPlant : IsMinion;
}
public class Pickupable : UnityEngine.Component
{
    public ObjectLayerListItem objectLayerListItem;
    public KPrefabID KPrefabID => GetComponent<KPrefabID>();
}
public class ObjectLayerListItem
{
    public UnityEngine.GameObject gameObject;
    public ObjectLayerListItem nextItem;
}
public class Clearable : UnityEngine.Component
{
    public bool isClearable = true, Marked;
    public void MarkForClear() { Marked = true; }
    public void CancelClearing() { Marked = false; }
}
public static class GameTags
{
    public static Tag BaseMinion = new Tag("BaseMinion"), Creature = new Tag("Creature"), Plant = new Tag("Plant");
}
public struct PrioritySetting { }
public class Prioritizable : UnityEngine.Component
{
    public int Changes;
    public bool showIcon = true, Eligible = true;
    public bool IsPrioritizable() => Eligible;
    public void SetMasterPriority(PrioritySetting setting) { Changes++; }
}
public class PriorityScreen
{
    public PrioritySetting GetLastSelectedPriority() => new PrioritySetting();
    public static void PlayPriorityConfirmSound(PrioritySetting priority) { }
}
public class ToolMenu
{
    public static ToolMenu Instance = new ToolMenu();
    public PriorityScreen PriorityScreen = new PriorityScreen();
}
public class DigAction
{
    public int Calls;
    public void Dig(int cell, int distance) { Calls++; }
}
public class ToolConfig { public DigAction DigAction = new DigAction(); }
public class InterfaceTool
{
    public bool enabled = true;
    public static ToolConfig ActiveConfig = new ToolConfig();
}
public class DragTool : InterfaceTool
{
    public int Downs, Ups, Cancels;
    public bool FilterVisibleAtUp;
    public virtual void OnLeftClickDown(UnityEngine.Vector3 position)
    {
        Downs++;
        SmartSelection.ToolGesture.Begin(this);
    }
    public virtual void OnLeftClickUp(UnityEngine.Vector3 position)
    {
        Ups++;
        FilterVisibleAtUp = SmartSelection.ToolGesture.TryGetFilter(this, out _);
        SmartSelection.ToolGesture.End(this);
    }
    public void CancelDragging() { Cancels++; SmartSelection.ToolGesture.End(this); }
}
public class FilteredDragTool : DragTool
{
    public bool LayerEnabled = true;
    public bool IsActiveLayer(string layer) => LayerEnabled;
    public bool IsActiveLayer(ObjectLayer layer) => LayerEnabled;
    public string GetFilterLayerFromGameObject(UnityEngine.GameObject go) => "Test";
}
public class DigTool : FilteredDragTool { }
public class DeconstructTool : FilteredDragTool { public void DeconstructCell(int cell) { } }
public class CancelTool : FilteredDragTool { }
public class PrioritizeTool : FilteredDragTool
{
    private bool TryPrioritizeGameObject(UnityEngine.GameObject target, PrioritySetting priority)
    {
        var component = target.GetComponent<Prioritizable>();
        if (!LayerEnabled || component == null || !component.showIcon || !component.IsPrioritizable()) return false;
        component.SetMasterPriority(priority); return true;
    }
}
public class ClearTool : DragTool { }
public class SelectTool : InterfaceTool
{
    public KSelectable selected;
    public void Select(KSelectable value) { selected = value; }
}
public static class ToolParameterMenu
{
    public static class FILTERLAYERS { public const string TILES = "Tiles", UPROOTPLANTS = "UprootPlants"; }
}
public class PlayerController
{
    public InterfaceTool ActiveTool;
    public static UnityEngine.Vector3 GetCursorPos(UnityEngine.Vector3 position) => position;
    public void ActivateTool(InterfaceTool tool) { ActiveTool = tool; }
}
public static class KInputManager
{
    public static bool currentControllerIsGamepad;
    public static UnityEngine.Vector3 GetMousePos() => new UnityEngine.Vector3();
}
public class Game
{
    public static Game Instance = new Game();
    public ConduitFlow liquidConduitFlow = new ConduitFlow(), gasConduitFlow = new ConduitFlow();
    public SolidConduitFlow solidConduitFlow = new SolidConduitFlow();
}
namespace SmartSelection
{
    internal static class FilterBand
    {
        internal static void Refresh(bool show, SelectionFilter filter) { }
        internal static void Dispose() { }
    }
}
namespace PeterHan.SweepByType
{
    public sealed class FilteredClearTool : DragTool
    {
        private void MarkForClear(UnityEngine.GameObject content, PrioritySetting priority) { }
    }
}
public class Demolishable : UnityEngine.Component { }
