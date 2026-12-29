using System;

namespace H3raldry;

/// <summary>
/// Turns a detailed texture into a painted one (Kuwahara filter): every pixel takes the average of the calmest of the
/// four squares around it, which flattens noise into clean areas and keeps the borders between them hard.
/// No Unity types, so the result can be looked at without the game.
/// </summary>
internal static class Painter
{
    private const int Radius = 3;

    public static void Paint(byte[] rgba, int width, int height)
    {
        var source = (byte[])rgba.Clone();
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var best = float.MaxValue;
            float r = 0, g = 0, b = 0;
            for (var square = 0; square < 4; square++)
            {
                int x0 = (square & 1) == 0 ? x - Radius : x, y0 = (square & 2) == 0 ? y - Radius : y;
                float sr = 0, sg = 0, sb = 0, squares = 0;
                var count = 0;
                for (var v = Math.Max(0, y0); v <= Math.Min(height - 1, y0 + Radius); v++)
                for (var u = Math.Max(0, x0); u <= Math.Min(width - 1, x0 + Radius); u++)
                {
                    var i = (v * width + u) * 4;
                    float pr = source[i], pg = source[i + 1], pb = source[i + 2];
                    sr += pr; sg += pg; sb += pb;
                    squares += pr * pr + pg * pg + pb * pb;
                    count++;
                }

                var spread = squares / count - (sr * sr + sg * sg + sb * sb) / (count * (float)count);
                if (spread >= best) continue;
                (best, r, g, b) = (spread, sr / count, sg / count, sb / count);
            }

            var at = (y * width + x) * 4;
            (rgba[at], rgba[at + 1], rgba[at + 2]) = ((byte)(r + 0.5f), (byte)(g + 0.5f), (byte)(b + 0.5f));
        }
    }
}
