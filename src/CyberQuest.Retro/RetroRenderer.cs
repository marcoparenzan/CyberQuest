using Screen9;
using StbImageSharp;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;

namespace CyberQuest.Retro;

/// <summary>The two retro looks: VGA mode 13 (320x200, 256 colours) and EGA mode 7 (320x200, 16 of the 64 EGA colours).</summary>
public enum RetroMode { Vga256, Ega16 }

/// <summary>An indexed frame as a VGA/EGA card would hold it: one palette index per pixel plus the palette.</summary>
/// <param name="Palette">RGB bytes, 3 per colour (the colours as the Screen9 card shows them: VGA six-bit DAC, EGA hardware levels).</param>
/// <param name="CycleStart">First palette entry of the animated range (-1: none): rotating it by one step makes the rain fall.</param>
public sealed record RetroFrame(RetroMode Mode, int Width, int Height, byte[] Indices, byte[] Palette, int CycleStart, int CycleLength, int CycleMs)
{
    public int ColorCount => Palette.Length / 3;

    /// <summary>The frame as an indexed PNG (Screen9's PngFrame).</summary>
    public byte[] ToPng()
    {
        var pal = new PCRgb[ColorCount];
        for (var i = 0; i < pal.Length; i++) pal[i] = new PCRgb(Palette[i * 3], Palette[i * 3 + 1], Palette[i * 3 + 2]);
        return PngFrame.Encode(Width, Height, Indices, pal);
    }
}

/// <summary>
/// Draws a <see cref="SceneSnapshot"/> the way a 1990s adventure would show it: composes the scene at 320x200, picks the
/// best palette for what is on screen, dithers, and writes it into a Screen9 <see cref="PCCanvas"/> (mode 13 or 7).
/// Rain becomes palette cycling on VGA (reserved entries); EGA has no animation.
/// </summary>
public sealed class RetroRenderer(IStorySource source)
{
    public const int Width = 320, Height = 200;
    private const int RainEntries = 8;

    private readonly Dictionary<string, Bitmap?> images = new(StringComparer.OrdinalIgnoreCase);

    private sealed record Bitmap(int W, int H, byte[] Rgba, int Bx, int By, int Bw, int Bh);

    private readonly object gate = new();

    public RetroFrame Render(SceneSnapshot scene, RetroMode mode)
    {
        lock (gate) return RenderCore(scene, mode);     // the image cache is not thread-safe
    }

    private RetroFrame RenderCore(SceneSnapshot scene, RetroMode mode)
    {
        // 1. compose in true colour at 320x200
        var rgb = new byte[Width * Height * 3];
        if (scene.Background is { } bg && Load(bg) is { } back) Blit(rgb, back, 0, 0, 0, 0, back.W, back.H, Width, Height, 1, false);
        foreach (var s in scene.Sprites) Sprite(rgb, s.Image, s.X, s.Y, s.Height, s.Alpha, s.Flip);
        if (scene.Player is { } p) Sprite(rgb, p.Image, p.X, p.Y, p.Height, 1, false);
        foreach (var e in scene.Effects.Where(e => e.Name.Equals("pulse", StringComparison.OrdinalIgnoreCase))) Tint(rgb, e);

        var rain = scene.Effects.Where(e => e.Name.Equals("rain", StringComparison.OrdinalIgnoreCase) || e.Name.Equals("windowRain", StringComparison.OrdinalIgnoreCase)).ToList();

        // 2. palette and indices, written into a Screen9 card
        return mode == RetroMode.Vga256 ? Vga(rgb, rain) : Ega(rgb);
    }

    // ---- VGA: mode 13, six-bit DAC ----

    private static RetroFrame Vga(byte[] rgb, List<EffectSnapshot> rain)
    {
        var reserve = rain.Count > 0 ? RainEntries : 0;
        var colours = Quantizer.MedianCut(rgb, 256 - reserve);
        var dac = colours.Select(c => (R: Dac6(c.R), G: Dac6(c.G), B: Dac6(c.B))).ToList();
        var palette = dac.Select(d => new Rgb(Up(d.R), Up(d.G), Up(d.B))).ToList();
        var indices = Quantizer.Dither(rgb, Width, Height, palette, true);

        var canvas = new PCCanvas(13);
        for (var i = 0; i < dac.Count; i++) canvas.SetDac(i, dac[i].R, dac[i].G, dac[i].B);
        var start = -1;
        if (reserve > 0)
        {
            start = 256 - reserve;
            for (var i = 0; i < reserve; i++)         // a ramp from faint to bright blue-white: the palette rotates through it
            {
                var t = i / (double)(reserve - 1);
                canvas.SetDac(start + i, (int)(16 + t * 30), (int)(24 + t * 30), (int)(44 + t * 19));
            }
            foreach (var e in rain) RainStreaks(indices, e, start, reserve);
        }
        canvas.PutPixels(indices, 0, 0, Width, Height);
        return FromCanvas(canvas, RetroMode.Vga256, start, reserve, reserve > 0 ? 90 : 0);
    }

    private static void RainStreaks(byte[] indices, EffectSnapshot e, int start, int length)
    {
        var (rx, ry, rw, rh) = Region(e);
        var density = e.Parameters.GetValueOrDefault("density", 90);
        var streaks = (int)(density * 1.3 * (rw * rh) / (Width * Height));
        uint seed = 0x9E3779B9;
        uint Next() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed; }
        for (var n = 0; n < streaks; n++)
        {
            var x = rx + (int)(Next() % (uint)Math.Max(1, rw));
            var y0 = ry + (int)(Next() % (uint)Math.Max(1, rh));
            var len = 5 + (int)(Next() % 5);
            for (var k = 0; k < len; k++)
            {
                var y = y0 + k; var xx = x - k / 3;                      // slightly slanted
                if (y >= ry + rh || y >= Height || xx < rx || xx >= Width) continue;
                indices[y * Width + xx] = (byte)(start + ((y + x) % length));   // index grows with y: the bright spot travels down as the ramp rotates
            }
        }
    }

    // ---- EGA: mode 7, 16 of the 64 hardware colours ----

    private static readonly Rgb[] Ega64 = Enumerable.Range(0, 64).Select(EgaColour).ToArray();

    private static Rgb EgaColour(int hw) => new(
        (byte)((hw >> 2 & 1) * 170 + (hw >> 5 & 1) * 85),
        (byte)((hw >> 1 & 1) * 170 + (hw >> 4 & 1) * 85),
        (byte)((hw & 1) * 170 + (hw >> 3 & 1) * 85));

    private static RetroFrame Ega(byte[] rgb)
    {
        var chosen = Quantizer.ChooseFrom(rgb, Width, Height, Ega64, 16);
        var indices = Quantizer.Dither(rgb, Width, Height, chosen, true);

        var canvas = new PCCanvas(7);
        for (var i = 0; i < chosen.Count; i++) canvas.SetPalette(i, Array.IndexOf(Ega64, chosen[i]));
        canvas.PutPixels(indices, 0, 0, Width, Height);
        return FromCanvas(canvas, RetroMode.Ega16, -1, 0, 0);
    }

    // ---- the card's view of the frame ----

    private static RetroFrame FromCanvas(PCCanvas canvas, RetroMode mode, int cycleStart, int cycleLength, int cycleMs)
    {
        var palette = new byte[canvas.ColorCount * 3];
        for (var i = 0; i < canvas.ColorCount; i++)
        {
            var c = canvas.GetRgb(i);
            palette[i * 3] = c.Red; palette[i * 3 + 1] = c.Green; palette[i * 3 + 2] = c.Blue;
        }
        return new RetroFrame(mode, canvas.Width, canvas.Height, canvas.PixelSnapshot(), palette, cycleStart, cycleLength, cycleMs);
    }

    private static int Dac6(byte v) => (v * 63 + 127) / 255;
    private static byte Up(int six) => (byte)((six * 255 + 31) / 63);      // how Screen9's DAC expands six bits to eight

    // ---- composition ----

    private void Sprite(byte[] dst, string path, double x, double y, double h, double alpha, bool flip)
    {
        if (Load(path) is not { } img) return;
        var dh = Math.Max(1, (int)Math.Round(Height * h / 100));
        var dw = Math.Max(1, (int)Math.Round(dh * img.Bw / (double)img.Bh));
        var left = (int)Math.Round(Width * x / 100 - dw / 2.0);
        var top = (int)Math.Round(Height * y / 100) - dh;
        Blit(dst, img, left, top, img.Bx, img.By, img.Bw, img.Bh, dw, dh, alpha, flip);
    }

    /// <summary>Scales the source rectangle to dw x dh with a box filter (premultiplied alpha) and blends it at (left, top).</summary>
    private static void Blit(byte[] dst, Bitmap img, int left, int top, int sx, int sy, int sw, int sh, int dw, int dh, double alpha, bool flip)
    {
        for (var dy = 0; dy < dh; dy++)
        {
            var py = top + dy; if (py < 0 || py >= Height) continue;
            var y0 = sy + dy * sh / dh; var y1 = Math.Max(y0 + 1, sy + (dy + 1) * sh / dh);
            for (var dx = 0; dx < dw; dx++)
            {
                var px = left + dx; if (px < 0 || px >= Width) continue;
                var fx = flip ? dw - 1 - dx : dx;
                var x0 = sx + fx * sw / dw; var x1 = Math.Max(x0 + 1, sx + (fx + 1) * sw / dw);

                double r = 0, g = 0, b = 0, a = 0; var n = 0;
                for (var yy = y0; yy < y1 && yy < img.H; yy++)
                    for (var xx = x0; xx < x1 && xx < img.W; xx++)
                    {
                        var o = (yy * img.W + xx) * 4; var al = img.Rgba[o + 3] / 255.0;
                        r += img.Rgba[o] * al; g += img.Rgba[o + 1] * al; b += img.Rgba[o + 2] * al; a += al; n++;
                    }
                if (n == 0) continue;
                a = a / n * alpha;
                if (a <= 0.003) continue;
                var k = (py * Width + px) * 3;
                dst[k] = Mix(dst[k], r / n * alpha, a); dst[k + 1] = Mix(dst[k + 1], g / n * alpha, a); dst[k + 2] = Mix(dst[k + 2], b / n * alpha, a);
            }
        }
    }

    private static byte Mix(byte under, double premultipliedOver, double a) => (byte)Math.Clamp(under * (1 - a) + premultipliedOver, 0, 255);

    private static void Tint(byte[] rgb, EffectSnapshot e)
    {
        if (e.Color is null) return;
        var parts = e.Color.Split(',', StringSplitOptions.TrimEntries).Select(p => byte.TryParse(p, out var v) ? v : (byte)255).ToArray();
        if (parts.Length < 3) return;
        var alpha = e.Parameters.GetValueOrDefault("alpha", 0.06) * 1.5;     // the pulse's average brightness
        var (rx, ry, rw, rh) = Region(e);
        for (var y = ry; y < Math.Min(Height, ry + rh); y++)
            for (var x = rx; x < Math.Min(Width, rx + rw); x++)
            {
                var k = (y * Width + x) * 3;
                for (var c = 0; c < 3; c++) rgb[k + c] = (byte)(rgb[k + c] * (1 - alpha) + parts[c] * alpha);
            }
    }

    private static (int X, int Y, int W, int H) Region(EffectSnapshot e) =>
        e.Region is { Length: 4 } r
            ? ((int)(Width * r[0] / 100), (int)(Height * r[1] / 100), (int)(Width * r[2] / 100), (int)(Height * r[3] / 100))
            : (0, 0, Width, Height);

    // ---- assets ----

    private Bitmap? Load(string path)
    {
        if (images.TryGetValue(path, out var cached)) return cached;
        Bitmap? bmp = null;
        using var s = source.OpenRead("assets/" + path.TrimStart('/'));
        if (s is not null)
        {
            var im = ImageResult.FromStream(s, ColorComponents.RedGreenBlueAlpha);
            var (bx, by, bw, bh) = ContentBox(im);
            bmp = new Bitmap(im.Width, im.Height, im.Data, bx, by, bw, bh);
        }
        return images[path] = bmp;
    }

    /// <summary>The rectangle that holds the visible pixels (alpha above 140): ignores transparent margins and glow halos.</summary>
    private static (int X, int Y, int W, int H) ContentBox(ImageResult im)
    {
        int x0 = im.Width, y0 = im.Height, x1 = 0, y1 = 0;
        for (var y = 0; y < im.Height; y += 2)
            for (var x = 0; x < im.Width; x += 2)
                if (im.Data[(y * im.Width + x) * 4 + 3] > 140)
                { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return x1 > x0 ? (x0, y0, x1 - x0, y1 - y0) : (0, 0, im.Width, im.Height);
    }
}
