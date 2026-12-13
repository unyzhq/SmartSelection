using UnityEngine;
using UnityEngine.UI;

namespace SmartSelection
{
    // World position, UI rendering: not part of the world's light/post-processing pass.
    internal static class FilterBand
    {
        private static GameObject root;
        private static RawImage image;
        private static RectTransform rect;
        private static Canvas canvas;
        private static AnimationMasks masks;
        private static GameObject maskedSource;
        private static Texture2D[] frames;
        private static SelectionFilter requestedFilter;

        private static bool Ensure()
        {
            if (root != null) return true;
            if (HoverTextScreen.Instance == null) return false;
            canvas = HoverTextScreen.Instance.GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null) return false;
            root = new GameObject("SmartSelection_FilterBand", typeof(RectTransform), typeof(CanvasGroup));
            root.layer = canvas.gameObject.layer;
            rect = root.GetComponent<RectTransform>();
            rect.SetParent(canvas.transform, false);
            // Below the game's panels, labels and controls, but in the same UI render pass.
            rect.SetAsFirstSibling();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            image = root.AddComponent<RawImage>();
            image.raycastTarget = false;
            var group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            root.AddComponent<FilterBandUpdater>();
            masks = new AnimationMasks();
            frames = new Texture2D[8];
            for (int f = 0; f < frames.Length; f++)
            {
                var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Repeat;
                texture.filterMode = FilterMode.Bilinear;
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        int stripe = (x + y + f * 2) % 16;
                        texture.SetPixel(x, y, new Color(1, .82f, .14f, stripe < 7 ? .5f : stripe < 12 ? .2f : .07f));
                    }
                texture.Apply();
                frames[f] = texture;
            }
            return true;
        }

        internal static void Refresh(bool show, SelectionFilter filter)
        {
            requestedFilter = filter;
            bool visible = show && !DebugHandler.HideUI && filter != null && filter.Kind != SelectedKind.None;
            if (visible && !Ensure()) return;
            if (root != null) root.SetActive(visible);
        }

        internal static void Draw()
        {
            image.enabled = false;
            var filter = requestedFilter;
            if (filter == null || CameraController.Instance == null) return;
            bool cell = filter.Kind == SelectedKind.Tile || filter.Kind == SelectedKind.Liquid;
            GameObject source = cell ? null : filter.Source;
            if (maskedSource != source) { masks.Clear(); maskedSource = source; }
            Bounds bounds;
            bool gridTexture = cell;
            if (cell)
            {
                if (!filter.MatchesCell(filter.Cell)) return;
                bounds = new Bounds(Grid.CellToPosCCC(filter.Cell, Grid.SceneLayer.FXFront), Vector3.one);
            }
            else
            {
                if (source == null || !source.activeInHierarchy) return;
                var building = source.GetComponent<Building>();
                // Connected block tiles have no individual KAnim frame: their selected
                // occupied cell is the solid surface, independent of neighbour connections.
                gridTexture = building != null && building.Def != null && building.Def.isKAnimTile
                    && building.Def.BlockTileAtlas != null && source.GetComponent<KAnimGridTileVisualizer>() != null;
                if (gridTexture)
                {
                    Extents e = building.GetExtents();
                    bounds = new Bounds(new Vector3(e.x + e.width * .5f, e.y + e.height * .5f, 0), new Vector3(e.width, e.height, 0));
                }
                else if (!masks.Refresh(source, out bounds)) return;
            }
            Camera world = CameraController.Instance.baseCamera;
            if (world == null) return;
            Vector3 low = world.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.min.y, 0));
            Vector3 high = world.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.max.y, 0));
            if (low.z <= 0 || high.z <= 0) return;
            var parent = (RectTransform)canvas.transform;
            Camera ui = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 a, b;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, low, ui, out a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, high, ui, out b);
            rect.localPosition = (a + b) * .5f;
            rect.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
            image.texture = gridTexture ? frames[Mathf.FloorToInt(Time.unscaledTime / .08f) % frames.Length] : masks.Sprite.texture;
            image.uvRect = gridTexture ? new Rect(0, 0, bounds.size.x, bounds.size.y) : new Rect(0, 0, 1, 1);
            image.enabled = true;
        }

        internal static void Dispose()
        {
            masks?.Clear();
            if (root != null) Object.Destroy(root);
            if (frames != null) foreach (var texture in frames) Object.Destroy(texture);
            root = null; image = null; rect = null; canvas = null;
            masks = null; maskedSource = null; frames = null; requestedFilter = null;
        }
    }

    [DefaultExecutionOrder(10000)]
    internal sealed class FilterBandUpdater : MonoBehaviour
    {
        private void LateUpdate() => FilterBand.Draw();
    }
}

