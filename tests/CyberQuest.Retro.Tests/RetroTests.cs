using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;
using CyberQuest.Retro;

namespace CyberQuest.Retro.Tests;

public class RetroTests
{
    private static DirectoryStorySource Ep01()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "stories"))) dir = Path.GetDirectoryName(dir);
        return new DirectoryStorySource(Path.Combine(dir ?? throw new DirectoryNotFoundException("stories/ not found"), "stories", "ep01-ghost-in-the-grid"));
    }

    private static async Task<GameSession> At(string room) =>
        await GameSession.StartAsync(Ep01(), null, new GameStartOptions { Room = room, ShowIntro = false });

    [Fact]
    public async Task Vga_is_mode_13_with_a_256_colour_palette_in_six_bit_steps()
    {
        await using var s = await At("club");
        var f = new RetroRenderer(Ep01()).Render(s.Scene, RetroMode.Vga256);

        Assert.Equal((320, 200), (f.Width, f.Height));
        Assert.Equal(320 * 200, f.Indices.Length);
        Assert.Equal(256, f.ColorCount);
        Assert.Equal(-1, f.CycleStart);
        // the VGA DAC holds six bits per channel: every component is a six-bit value expanded to eight
        var sixBit = Enumerable.Range(0, 64).Select(six => (byte)((six * 255 + 31) / 63)).ToHashSet();
        Assert.All(f.Palette, v => Assert.Contains(v, sixBit));
    }

    [Fact]
    public async Task Ega_is_mode_7_with_sixteen_of_the_64_hardware_colours()
    {
        await using var s = await At("street");
        var f = new RetroRenderer(Ep01()).Render(s.Scene, RetroMode.Ega16);

        Assert.Equal(16, f.ColorCount);
        Assert.All(f.Indices, i => Assert.True(i < 16));
        // EGA colours have 2 bits per channel: 0, 85, 170 or 255
        Assert.All(f.Palette, v => Assert.Contains(v, new byte[] { 0, 85, 170, 255 }));
        var colours = Enumerable.Range(0, 16).Select(i => (f.Palette[i * 3], f.Palette[i * 3 + 1], f.Palette[i * 3 + 2])).ToList();
        Assert.Equal(16, colours.Distinct().Count());
        Assert.Equal(-1, f.CycleStart);                  // no animation on EGA
    }

    [Fact]
    public async Task Rain_becomes_palette_cycling_on_vga_only()
    {
        await using var street = await At("street");
        await using var net = await At("net");
        var r = new RetroRenderer(Ep01());

        var rain = r.Render(street.Scene, RetroMode.Vga256);
        Assert.Equal((248, 8), (rain.CycleStart, rain.CycleLength));
        Assert.True(rain.CycleMs > 0);
        Assert.Contains(rain.Indices, i => i >= 248);                       // streaks use the reserved entries
        Assert.Equal(-1, r.Render(net.Scene, RetroMode.Vga256).CycleStart);  // no rain in the net: nothing reserved
        Assert.Equal(-1, r.Render(street.Scene, RetroMode.Ega16).CycleStart);
    }

    [Fact]
    public async Task Rendering_is_deterministic()
    {
        await using var s = await At("apartment");
        var a = new RetroRenderer(Ep01()).Render(s.Scene, RetroMode.Vga256);
        var b = new RetroRenderer(Ep01()).Render(s.Scene, RetroMode.Vga256);
        Assert.Equal(a.Indices, b.Indices);
        Assert.Equal(a.Palette, b.Palette);
    }

    [Fact]
    public async Task The_picture_follows_the_game_state()
    {
        await using var s = await At("apartment");
        var r = new RetroRenderer(Ep01());
        var before = r.Render(s.Scene, RetroMode.Ega16);
        await s.SubmitAsync("take the deck");                                // the deck sprite leaves the table
        var after = r.Render(s.Scene, RetroMode.Ega16);
        Assert.NotEqual(before.Indices, after.Indices);
    }

    [Fact]
    public async Task A_frame_converts_to_an_indexed_png()
    {
        await using var s = await At("net");
        var png = new RetroRenderer(Ep01()).Render(s.Scene, RetroMode.Vga256).ToPng();
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        Assert.True(png.Length > 1000);
    }

    [Fact]
    public void Median_cut_returns_at_most_k_colours_and_dithering_maps_to_the_nearest()
    {
        // left half black, right half white
        var rgb = new byte[8 * 2 * 3];
        for (var i = 0; i < 16; i++) if (i % 8 >= 4) { rgb[i * 3] = rgb[i * 3 + 1] = rgb[i * 3 + 2] = 255; }

        var palette = Quantizer.MedianCut(rgb, 2);
        Assert.Equal(2, palette.Count);
        var idx = Quantizer.Dither(rgb, 8, 2, palette, false);
        Assert.Equal(2, idx.Distinct().Count());
        Assert.Equal(idx[0], idx[1]);
        Assert.NotEqual(idx[0], idx[7]);

        Assert.True(Quantizer.MedianCut(rgb, 256).Count <= 256);
    }

    [Fact]
    public void Greedy_choice_keeps_black_when_the_picture_is_dark()
    {
        var ega = Enumerable.Range(0, 64).Select(hw => new Rgb(
            (byte)((hw >> 2 & 1) * 170 + (hw >> 5 & 1) * 85), (byte)((hw >> 1 & 1) * 170 + (hw >> 4 & 1) * 85), (byte)((hw & 1) * 170 + (hw >> 3 & 1) * 85))).ToList();
        var rgb = new byte[10 * 10 * 3];                     // all black
        var chosen = Quantizer.ChooseFrom(rgb, 10, 10, ega, 16);
        Assert.Contains(new Rgb(0, 0, 0), chosen);
    }
}
