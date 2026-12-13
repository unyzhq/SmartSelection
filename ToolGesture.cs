using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SmartSelection
{
    internal static class ToolGesture
    {
        private static DragTool owner;
        private static SelectionFilter filter;
        private static bool filtered;
        private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        internal static bool CtrlHeld => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        internal static SelectionFilter DisplayFilter => owner != null && filtered ? filter : SelectionState.Current;

        internal static void Begin(DragTool tool)
        {
            if (KInputManager.currentControllerIsGamepad || !ToolCompatibility.IsSupported(tool)) return;
            owner = tool;
            filtered = CtrlHeld;
            filter = SelectionState.Current;
            if (filtered)
                Debug.Log("[SmartSelection] Ctrl drag tool=" + tool.GetType().FullName
                    + " filter=" + filter.Kind + " key=" + filter.Key + " element=" + filter.ElementId);
        }

        internal static bool TryGetFilter(InterfaceTool tool, out SelectionFilter result)
        {
            result = filter;
            return owner != null && owner == tool && filtered;
        }

        internal static void End(DragTool tool)
        {
            if (owner == tool) Reset();
        }

        internal static void Reset()
        {
            owner = null;
            filter = null;
            filtered = false;
        }

        internal static void Cancel()
        {
            DragTool running = owner;
            Reset();
            if (running != null) running.CancelDragging();
        }

        private static bool IsPointerOverUI()
        {
            UnityEngine.EventSystems.EventSystem system = UnityEngine.EventSystems.EventSystem.current;
            if (system == null) return false;
            uiHits.Clear();
            system.RaycastAll(new PointerEventData(system) { position = KInputManager.GetMousePos() }, uiHits);
            return uiHits.Count > 0;
        }

        internal static void Update(PlayerController controller)
        {
            if (!Application.isFocused || KInputManager.currentControllerIsGamepad)
            {
                Cancel();
                return;
            }
            if (owner != null)
            {
                if (controller.ActiveTool != owner || !owner.enabled)
                    Cancel();
                else if (!Input.GetMouseButton(0))
                {
                    // Keep the snapshot alive through OnDragTool and OnDragComplete.
                    DragTool running = owner;
                    try { running.OnLeftClickUp(PlayerController.GetCursorPos(KInputManager.GetMousePos())); }
                    finally { End(running); }
                }
                return;
            }
            if (!CtrlHeld || !Input.GetMouseButtonDown(0) || KInputManager.currentControllerIsGamepad) return;
            DragTool active = controller.ActiveTool as DragTool;
            if (active == null || !active.enabled || !ToolCompatibility.IsSupported(active) || IsPointerOverUI()) return;
            // The base OnLeftClickDown patch captures both native and forwarded gestures.
            active.OnLeftClickDown(PlayerController.GetCursorPos(KInputManager.GetMousePos()));
        }
    }
}
