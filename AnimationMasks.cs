using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SmartSelection
{
    // Each visible KAnim symbol contributes atlas alpha directly to the output texture.
    // The result is independent of the world stencil and does not use UI icons.
    internal sealed class AnimationMasks
    {
        private sealed class Atlas
        {
            internal byte[] alpha;
            internal int width, height;
        }
        private struct Quad
        {
            internal Atlas atlas;
            internal Vector3 origin, x, y;
            internal Vector2 uvMin, uvMax;
        }
        private readonly Dictionary<Texture2D, Atlas> atlases = new Dictionary<Texture2D, Atlas>();
        private readonly List<Quad> quads = new List<Quad>();
        private Texture2D texture;
        internal Sprite Sprite { get; private set; }
        private byte[] alpha;
        private Color32[] pixels;
        private static readonly System.Reflection.FieldInfo Instances =
            AccessTools.Field(typeof(SymbolInstanceGpuData), "symbolInstancesConverter");
        internal bool Refresh(GameObject source, out Bounds bounds)
        {
            bounds = new Bounds();
            quads.Clear();
            foreach (var anim in source.GetComponentsInChildren<KBatchedAnimController>())
            {
                if (!anim.isActiveAndEnabled || anim.GetBatch() == null || anim.TintColour.a == 0) continue;
                var data = KAnimBatchManager.Instance().GetBatchGroupData(anim.batchGroupID);
                KAnim.Anim.Frame frame;
                if (!data.TryGetFrame(anim.GetCurrentFrameIndex(), out frame)) continue;
                var overrides = anim.GetComponent<SymbolOverrideController>();
                var entries = overrides != null ? overrides.GetSymbolOverrides : null;
                var converter = Instances != null && anim.symbolInstanceGpuData != null
                    ? ((SymbolInstanceGpuData.SymbolInstanceToByteConverter)Instances.GetValue(anim.symbolInstanceGpuData)).symbolInstances : null;
                for (int i = 0; i < frame.numElements; i++)
                {
                    var element = data.frameElements[frame.firstElementIdx + i];
                    var symbol = data.GetSymbol(element.symbol);
                    if (symbol == null || element.multAlpha <= 0 || !anim.GetSymbolVisiblity(element.symbol)) continue;
                    float scale = 1;
                    if (converter != null)
                    {
                        var instance = converter[symbol.symbolIndexInSourceBuild];
                        if (instance.isVisible <= 0 || instance.color.a <= 0) continue;
                        scale = instance.scale;
                    }
                    int priority = int.MinValue;
                    if (entries != null)
                        foreach (var entry in entries)
                            if (entry.targetSymbol == (HashedString)element.symbol && entry.sourceSymbol != null && entry.priority > priority)
                            { symbol = entry.sourceSymbol; priority = entry.priority; }
                    var symbolData = KAnimBatchManager.Instance().GetBatchGroupData(symbol.build.batchTag);
                    int frameIndex = symbol.GetFrameIdx(element.frame);
                    if (frameIndex < 0) continue;
                    var image = symbolData.GetSymbolFrameInstance(frameIndex);
                    var atlas = symbolData.GetTexure(image.buildImageIdx);
                    if (atlas == null) continue;
                    var matrix = anim.GetTransformMatrix() * element.transform;
                    Vector3 origin = matrix.MultiplyPoint(new Vector3(image.bboxMin.x * scale, image.bboxMin.y * scale, 0));
                    Vector3 x = matrix.MultiplyVector(new Vector3((image.bboxMax.x - image.bboxMin.x) * scale, 0, 0));
                    Vector3 y = matrix.MultiplyVector(new Vector3(0, (image.bboxMax.y - image.bboxMin.y) * scale, 0));
                    quads.Add(new Quad { atlas = ReadAtlas(atlas), origin = origin, x = x, y = y,
                        uvMin = image.uvMin, uvMax = image.uvMax });
                    var partBounds = new Bounds(origin, Vector3.zero);
                    partBounds.Encapsulate(origin + x);
                    partBounds.Encapsulate(origin + y);
                    partBounds.Encapsulate(origin + x + y);
                    if (quads.Count == 1) bounds = partBounds; else bounds.Encapsulate(partBounds);
                }
            }
            if (quads.Count == 0 || bounds.size.x < .001f || bounds.size.y < .001f) return false;
            Paint(bounds);
            return true;
        }

        private Atlas ReadAtlas(Texture2D source)
        {
            Atlas result;
            if (atlases.TryGetValue(source, out result)) return result;
            // KAnim atlases need not be CPU-readable. Copy once per selected source.
            var previous = RenderTexture.active;
            var temporary = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            Texture2D readable = null;
            try
            {
                Graphics.Blit(source, temporary);
                RenderTexture.active = temporary;
                readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                var colors = readable.GetPixels32();
                result = new Atlas { width = source.width, height = source.height, alpha = new byte[colors.Length] };
                for (int i = 0; i < colors.Length; i++) result.alpha[i] = colors[i].a;
                atlases.Add(source, result);
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
                if (readable != null) Object.Destroy(readable);
            }
        }

        private void Paint(Bounds bounds)
        {
            // Bounded work for large animated buildings; normal objects get 64 pixels/cell.
            float density = Mathf.Min(64, 512 / Mathf.Max(bounds.size.x, bounds.size.y));
            int width = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x * density));
            int height = Mathf.Max(1, Mathf.CeilToInt(bounds.size.y * density));
            if (texture == null || texture.width != width || texture.height != height)
            {
                if (Sprite != null) Object.Destroy(Sprite);
                if (texture != null) Object.Destroy(texture);
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                Sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect);
                alpha = new byte[width * height];
                pixels = new Color32[width * height];
            }
            System.Array.Clear(alpha, 0, alpha.Length);
            float stepX = bounds.size.x / width, stepY = bounds.size.y / height;
            foreach (var q in quads)
                AlphaClip.Add(alpha, width, height, bounds.min.x, bounds.min.y, stepX, stepY,
                    q.atlas.alpha, q.atlas.width, q.atlas.height, q.x.x, q.x.y, q.y.x, q.y.y,
                    q.origin.x, q.origin.y, q.uvMin.x, q.uvMin.y, q.uvMax.x, q.uvMax.y);
            int phase = Mathf.FloorToInt(Time.unscaledTime / .08f) % 8 * 2;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int stripe = (Mathf.FloorToInt(x * stepX * 64 + y * stepY * 64) + phase) % 16;
                    int opacity = stripe < 7 ? 128 : stripe < 12 ? 51 : 18;
                    int index = y * width + x;
                    pixels[index] = new Color32(255, 209, 36, (byte)(alpha[index] * opacity / 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
        }

        internal void Clear()
        {
            if (Sprite != null) Object.Destroy(Sprite);
            if (texture != null) Object.Destroy(texture);
            Sprite = null;
            texture = null;
            alpha = null;
            pixels = null;
            quads.Clear();
            atlases.Clear();
        }
    }
}

