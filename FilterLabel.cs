using HarmonyLib;
using UnityEngine;

namespace SmartSelection
{
    // A separate drawer uses vanilla widgets/styles without replacing the tool's hover UI.
    internal static class FilterLabel
    {
        private static RectTransform root;
        private static HoverTextDrawer drawer;
        private static HoverTextScreen screen;

        internal static void Refresh()
        {
            var controller = PlayerController.Instance;
            SelectionFilter filter = ToolGesture.DisplayFilter;
            if (!ToolGesture.CtrlHeld || !Application.isFocused || KInputManager.currentControllerIsGamepad
                || controller == null || HoverTextScreen.Instance == null || DebugHandler.HideUI
                || filter == null || filter.Kind == SelectedKind.None)
            {
                if (root != null) root.gameObject.SetActive(false);
                return;
            }
            HoverTextScreen current = HoverTextScreen.Instance;
            if (current.drawer == null) return;
            string name = FilterLabelText.Name(filter);
            if (string.IsNullOrEmpty(name))
            {
                if (root != null) root.gameObject.SetActive(false);
                return;
            }
            if (root == null || screen != current)
            {
                Dispose();
                screen = current;
                var obj = new GameObject("SmartSelection_FilterLabel", typeof(RectTransform), typeof(CanvasGroup));
                root = obj.GetComponent<RectTransform>();
                root.SetParent(screen.transform.parent, false);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.offsetMin = root.offsetMax = Vector2.zero;
                CanvasGroup group = obj.GetComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
                drawer = new HoverTextDrawer(current.drawer.skin, root);
            }
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            root.anchoredPosition = Vector2.zero;
            RectTransform parent = root.parent as RectTransform;
            Canvas canvas = root.GetComponentInParent<Canvas>();
            if (parent == null || canvas == null) return;
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, KInputManager.GetMousePos(), canvas.worldCamera, out local);
            // Drawer coordinates start at the canvas' top-left, exactly like HoverTextScreen.
            var skin = drawer.skin;
            Vector2 offset = skin.baseOffset + (skin.enableDebugOffset ? skin.debugOffset : Vector2.zero);
            Vector2 cursor = new Vector2(local.x - parent.rect.xMin, local.y - parent.rect.yMax);
            Vector2 point = new Vector2(cursor.x + offset.x, cursor.y + 26f);
            var style = skin.textWidget.textStyleSetting;
            var selectCard = SelectTool.Instance != null ? SelectTool.Instance.GetComponent<SelectToolHoverTextCard>() : null;
            var titleStyle = selectCard != null ? selectCard.Styles_Title.Standard : style;
            string title = FilterLabelText.TitleForLocale(Localization.GetCurrentLanguageCode());
            bool showContents = controller.ActiveTool is EmptyPipeTool;
            string contents = showContents ? FilterLabelText.Contents(filter) : null;
            Draw(point - offset, title, name, contents, titleStyle, style);
            bool layoutChanged = false;
            foreach (LocText text in root.GetComponentsInChildren<LocText>())
            {
                if (text.textWrappingMode == TMPro.TextWrappingModes.NoWrap) continue;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                text.KForceUpdateDirty();
                layoutChanged = true;
            }
            if (layoutChanged)
            {
                // Newly pooled vanilla widgets may wrap by default; measure again after
                // making each name a single line, without modifying the shared prefab.
                Draw(point - offset, title, name, contents, titleStyle, style);
            }
            // Vanilla drawer sizes its background from rendered text, including localized fonts.
            // Keep our bottom above the vanilla card, including the optional contents line.
            float width = 0f, height = 0f, lastHeight = 0f;
            foreach (LocText text in root.GetComponentsInChildren<LocText>())
            {
                width = Mathf.Max(width, text.renderedWidth);
                height += text.renderedHeight;
                lastHeight = text.renderedHeight;
            }
            // EndShadowBar finishes the last line with a 22px minimum.
            height += Mathf.Max(0f, 22f - lastHeight);
            float right = point.x + width + skin.shadowBarBorder.x;
            float bottom = point.y - height - skin.shadowBarBorder.y;
            float officialTop = cursor.y + offset.y + skin.shadowBarBorder.y;
            float shiftY = Mathf.Max(0f, officialTop + 6f - bottom);
            // Near the top edge, keep the title visible even if there is no room for a gap.
            shiftY = Mathf.Min(shiftY, -4f - point.y - skin.shadowBarBorder.y);
            root.anchoredPosition = new Vector2(Mathf.Min(0f, parent.rect.width - right - 4f), shiftY);
        }

        private static void Draw(Vector2 position, string title, string name, string contents,
            TextStyleSetting titleStyle, TextStyleSetting bodyStyle)
        {
            drawer.BeginDrawing(position);
            drawer.BeginShadowBar();
            drawer.DrawText(title, titleStyle);
            // Use the actual glyph height for both gaps; vanilla's 26px minimum
            // otherwise adds extra space after the smaller body text.
            drawer.NewLine(0);
            drawer.DrawText(name, bodyStyle);
            if (contents != null)
            {
                drawer.NewLine(0);
                drawer.DrawText(contents, bodyStyle);
            }
            drawer.EndShadowBar();
            drawer.EndDrawing();
        }

        internal static void Dispose()
        {
            if (root != null)
            {
                drawer?.Cleanup();
                Object.Destroy(root.gameObject);
            }
            root = null;
            drawer = null;
            screen = null;
        }
    }

    [HarmonyPatch(typeof(PlayerController), "LateUpdate")]
    internal static class FilterLabelUpdatePatch
    {
        private static void Postfix() => FilterLabel.Refresh();
    }

    [HarmonyPatch(typeof(Game), "OnCleanUp")]
    internal static class FilterLabelCleanupPatch
    {
        private static void Prefix() => FilterLabel.Dispose();
    }
}
