using System;
using SmartSelection;

internal static partial class Test
{
    private static void TestMaskTransforms()
    {
        byte[] atlas = { 255, 0, 0, 0, 0, 0, 128, 0, 0, 255, 0, 0, 0, 0, 0, 255 };
        var output = new byte[16];
        AlphaClip.Add(output, 4, 4, 0, 0, 1, 1, atlas, 4, 4, 4, 0, 0, 4, 0, 0, 0, 0, 1, 1);
        for (int i = 0; i < 16; i++) Check(output[i] == atlas[i], "Atlas holes remain transparent, not the silhouette complement: " + i);
        Array.Clear(output, 0, output.Length);
        // KAnim's Y axis AND atlas V direction are inverted: they must cancel.
        AlphaClip.Add(output, 4, 4, 0, 0, 1, 1, atlas, 4, 4, 4, 0, 0, -4, 0, 4, 0, 1, 1, 0);
        for (int i = 0; i < 16; i++) Check(output[i] == atlas[i], "KAnim Y/V inversion preserves asymmetric silhouette: " + i);
        Array.Clear(output, 0, output.Length);
        AlphaClip.Add(output, 4, 4, 0, 0, 1, 1, atlas, 4, 4, -4, 0, 0, 4, 4, 0, 0, 0, 1, 1);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++) Check(output[y * 4 + x] == atlas[y * 4 + 3 - x], "Facing flip mirrors only the selected object");
        // A translated small symbol cannot color terrain outside its bounds.
        var large = new byte[36];
        AlphaClip.Add(large, 6, 6, 0, 0, 1, 1, atlas, 4, 4, 4, 0, 0, 4, 1, 1, 0, 0, 1, 1);
        for (int y = 0; y < 6; y++)
            for (int x = 0; x < 6; x++)
                Check(large[y * 6 + x] == (x > 0 && x < 5 && y > 0 && y < 5 ? atlas[(y - 1) * 4 + x - 1] : 0), "Translated silhouette leaves surroundings transparent");
        var opaque = new byte[] { 255 };
        AlphaClip.Add(output, 4, 4, 0, 0, 1, 1, opaque, 1, 1, 1, 0, 0, 1, 0, 0, 0, 0, 1, 1);
        Check(output[0] == 255 && output[3] == 255, "Overlapping symbols combine as a union");
        var zero = new byte[4];
        AlphaClip.Add(zero, 2, 2, 0, 0, 1, 1, opaque, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1);
        Check(Array.TrueForAll(zero, value => value == 0), "Degenerate symbol draws nothing");
    }
}
