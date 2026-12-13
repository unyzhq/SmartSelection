using System;

namespace SmartSelection
{
    // Inverse-map output pixel centres to the original KAnim atlas. No stencil state.
    internal static class AlphaClip
    {
        internal static void Add(byte[] output, int width, int height, float originX, float originY,
            float stepX, float stepY, byte[] atlas, int atlasWidth, int atlasHeight,
            float a, float b, float c, float d, float tx, float ty,
            float u0, float v0, float u1, float v1)
        {
            float det = a * d - b * c;
            if (Math.Abs(det) < 1e-12f) return;
            float minX = Math.Min(Math.Min(tx, tx + a), Math.Min(tx + c, tx + a + c));
            float maxX = Math.Max(Math.Max(tx, tx + a), Math.Max(tx + c, tx + a + c));
            float minY = Math.Min(Math.Min(ty, ty + b), Math.Min(ty + d, ty + b + d));
            float maxY = Math.Max(Math.Max(ty, ty + b), Math.Max(ty + d, ty + b + d));
            int x0 = Math.Max(0, (int)Math.Floor((minX - originX) / stepX));
            int x1 = Math.Min(width, (int)Math.Ceiling((maxX - originX) / stepX));
            int y0 = Math.Max(0, (int)Math.Floor((minY - originY) / stepY));
            int y1 = Math.Min(height, (int)Math.Ceiling((maxY - originY) / stepY));
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    float dx = originX + (x + .5f) * stepX - tx;
                    float dy = originY + (y + .5f) * stepY - ty;
                    float s = (d * dx - c * dy) / det, t = (-b * dx + a * dy) / det;
                    if (s < 0 || s >= 1 || t < 0 || t >= 1) continue;
                    int ax = Math.Max(0, Math.Min(atlasWidth - 1, (int)((u0 + s * (u1 - u0)) * atlasWidth)));
                    int ay = Math.Max(0, Math.Min(atlasHeight - 1, (int)((v0 + t * (v1 - v0)) * atlasHeight)));
                    byte alpha = atlas[ay * atlasWidth + ax];
                    int index = y * width + x;
                    if (alpha > output[index]) output[index] = alpha;
                }
        }
    }
}
