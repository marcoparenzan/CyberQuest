namespace CyberQuest.Retro;

/// <summary>An 8-bit RGB colour.</summary>
public readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>
/// Turns a true-colour image into indices of a small palette: median cut for a free palette (VGA), a greedy choice among
/// fixed candidates (EGA's 64 colours), and Floyd-Steinberg dithering to map the pixels.
/// </summary>
public static class Quantizer
{
    // ---- free palette (VGA) ----

    /// <summary>Median cut on a 5-bit-per-channel histogram. Returns up to <paramref name="k"/> colours (fewer when the image has fewer).</summary>
    public static List<Rgb> MedianCut(byte[] rgb, int k)
    {
        var hist = new int[32768];
        for (var i = 0; i < rgb.Length; i += 3) hist[Key(rgb[i], rgb[i + 1], rgb[i + 2])]++;

        var first = Enumerable.Range(0, hist.Length).Where(c => hist[c] > 0).ToArray();
        var boxes = new List<int[]> { first };
        while (boxes.Count < k)
        {
            // split the box with the widest channel range, weighted by its population
            var best = -1; var bestScore = 0.0; var bestChannel = 0;
            for (var b = 0; b < boxes.Count; b++)
            {
                if (boxes[b].Length < 2) continue;
                var (channel, range) = WidestChannel(boxes[b]);
                var pop = boxes[b].Sum(c => (long)hist[c]);
                var score = range * Math.Sqrt(pop);
                if (range > 0 && score > bestScore) { best = b; bestScore = score; bestChannel = channel; }
            }
            if (best < 0) break;

            var box = boxes[best];
            Array.Sort(box, (a, c) => Channel(a, bestChannel).CompareTo(Channel(c, bestChannel)));
            var half = box.Sum(c => (long)hist[c]) / 2; long acc = 0; var cut = 1;
            for (var i = 0; i < box.Length - 1; i++) { acc += hist[box[i]]; if (acc >= half) { cut = i + 1; break; } cut = i + 1; }
            boxes[best] = box[..cut];
            boxes.Add(box[cut..]);
        }

        return boxes.Select(box =>
        {
            long r = 0, g = 0, b = 0, n = 0;
            foreach (var c in box) { var w = hist[c]; r += (long)Channel(c, 0) * w; g += (long)Channel(c, 1) * w; b += (long)Channel(c, 2) * w; n += w; }
            return new Rgb(Expand5(r / n), Expand5(g / n), Expand5(b / n));
        }).ToList();
    }

    // ---- fixed candidates (EGA) ----

    /// <summary>
    /// Picks <paramref name="k"/> colours out of <paramref name="candidates"/> that best represent the image: first the image is
    /// dithered to all the candidates, then colours are added greedily, each time the one that lowers the total error the most.
    /// </summary>
    public static List<Rgb> ChooseFrom(byte[] rgb, int w, int h, IReadOnlyList<Rgb> candidates, int k)
    {
        var counts = new long[candidates.Count];
        foreach (var i in Dither(rgb, w, h, candidates, true)) counts[i]++;

        var chosen = new List<int>();
        var nearest = new double[candidates.Count];                 // distance of each candidate colour to the chosen set
        Array.Fill(nearest, Distance(new Rgb(0, 0, 0), new Rgb(255, 255, 255)));   // "nothing chosen yet": as far as two colours can be
        while (chosen.Count < Math.Min(k, candidates.Count))
        {
            var best = -1; var bestGain = -1.0;
            for (var c = 0; c < candidates.Count; c++)
            {
                if (chosen.Contains(c)) continue;
                double gain = 0;
                for (var q = 0; q < candidates.Count; q++)
                    if (counts[q] > 0) gain += counts[q] * Math.Max(0, nearest[q] - Distance(candidates[q], candidates[c]));
                if (gain > bestGain) { bestGain = gain; best = c; }
            }
            chosen.Add(best);
            for (var q = 0; q < candidates.Count; q++) nearest[q] = Math.Min(nearest[q], Distance(candidates[q], candidates[best]));
        }
        return chosen.OrderBy(c => c).Select(c => candidates[c]).ToList();
    }

    // ---- mapping ----

    /// <summary>Maps every pixel to the nearest palette entry; with <paramref name="dither"/>, spreads the error (Floyd-Steinberg).</summary>
    public static byte[] Dither(byte[] rgb, int w, int h, IReadOnlyList<Rgb> palette, bool dither)
    {
        var result = new byte[w * h];
        var cache = new short[32768]; Array.Fill(cache, (short)-1);
        // error rows for the current and the next line (3 floats per pixel)
        var cur = new float[(w + 2) * 3]; var next = new float[(w + 2) * 3];

        for (var y = 0; y < h; y++)
        {
            Array.Clear(next);
            for (var x = 0; x < w; x++)
            {
                var o = (y * w + x) * 3; var e = (x + 1) * 3;
                var r = Math.Clamp(rgb[o] + (dither ? cur[e] : 0), 0, 255);
                var g = Math.Clamp(rgb[o + 1] + (dither ? cur[e + 1] : 0), 0, 255);
                var b = Math.Clamp(rgb[o + 2] + (dither ? cur[e + 2] : 0), 0, 255);

                var key = Key((byte)r, (byte)g, (byte)b);
                var idx = cache[key];
                if (idx < 0) cache[key] = idx = (short)Nearest(palette, (byte)r, (byte)g, (byte)b);
                result[y * w + x] = (byte)idx;
                if (!dither) continue;

                var p = palette[idx];
                var er = r - p.R; var eg = g - p.G; var eb = b - p.B;
                Spread(cur, e + 3, er, eg, eb, 7 / 16f);          // right
                Spread(next, e - 3, er, eg, eb, 3 / 16f);         // below left
                Spread(next, e, er, eg, eb, 5 / 16f);             // below
                Spread(next, e + 3, er, eg, eb, 1 / 16f);         // below right
            }
            (cur, next) = (next, cur);
        }
        return result;
    }

    private static void Spread(float[] row, int i, float er, float eg, float eb, float weight)
    {
        if (i < 0 || i + 2 >= row.Length) return;
        row[i] += er * weight; row[i + 1] += eg * weight; row[i + 2] += eb * weight;
    }

    private static int Nearest(IReadOnlyList<Rgb> palette, byte r, byte g, byte b)
    {
        var best = 0; var bestD = double.MaxValue;
        for (var i = 0; i < palette.Count; i++)
        {
            var d = Distance(palette[i], new Rgb(r, g, b));
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    // perceptual-ish weights (the eye is most sensitive to green)
    internal static double Distance(Rgb a, Rgb b)
    {
        double dr = a.R - b.R, dg = a.G - b.G, db = a.B - b.B;
        return 2 * dr * dr + 4 * dg * dg + 3 * db * db;
    }

    private static int Key(byte r, byte g, byte b) => (r >> 3) << 10 | (g >> 3) << 5 | b >> 3;
    private static int Channel(int key, int channel) => channel switch { 0 => key >> 10 & 31, 1 => key >> 5 & 31, _ => key & 31 };
    private static byte Expand5(long v) => (byte)Math.Min(255, (v << 3) | (v >> 2));

    private static (int Channel, int Range) WidestChannel(int[] box)
    {
        int[] min = [31, 31, 31], max = [0, 0, 0];
        foreach (var c in box)
            for (var ch = 0; ch < 3; ch++) { var v = Channel(c, ch); if (v < min[ch]) min[ch] = v; if (v > max[ch]) max[ch] = v; }
        // weight the channels like the distance does
        double[] weight = [1.4, 2.0, 1.7];
        var best = 0; var bestR = -1.0;
        for (var ch = 0; ch < 3; ch++) { var r = (max[ch] - min[ch]) * weight[ch]; if (r > bestR) { bestR = r; best = ch; } }
        return (best, max[best] - min[best]);
    }
}
