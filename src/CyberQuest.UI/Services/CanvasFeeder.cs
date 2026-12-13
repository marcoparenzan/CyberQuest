using Microsoft.JSInterop;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;
using CyberQuest.Retro;

namespace CyberQuest.UI.Services;

/// <summary>
/// The look of the scene canvas: <c>hd</c> (the story's images drawn in the browser), <c>vga</c> (256 colours, mode 13) or
/// <c>ega</c> (16 colours, mode 7). The two retro looks are drawn on the server by a Screen9 card and sent as indexed frames.
/// </summary>
public static class Graphics
{
    public const string Hd = "hd", Vga = "vga", Ega = "ega";
    public static readonly string[] All = [Hd, Vga, Ega];

    /// <summary>Normalises a user supplied value; anything unknown means HD.</summary>
    public static string Normalize(string? value) => value?.Trim().ToLowerInvariant() switch { Vga => Vga, Ega => Ega, _ => Hd };

    public static string Label(string g) => g switch { Vga => "VGA 256 colours", Ega => "EGA 16 colours", _ => "HD" };
}

/// <summary>Pushes a scene to a <c>GameCanvas</c> in the chosen look, keeping one retro renderer (and its image cache) per story source.</summary>
public sealed class CanvasFeeder
{
    private RetroRenderer? retro;
    private IStorySource? retroSource;

    public async Task PushAsync(IJSObjectReference gameCanvas, SceneSnapshot scene, string graphics, IStorySource? source)
    {
        graphics = Graphics.Normalize(graphics);
        if (graphics == Graphics.Hd || source is null)
        {
            await gameCanvas.InvokeVoidAsync("setScene", scene);
            return;
        }

        if (!ReferenceEquals(source, retroSource)) { retro = new RetroRenderer(source); retroSource = source; }
        var renderer = retro!;
        var mode = graphics == Graphics.Vga ? RetroMode.Vga256 : RetroMode.Ega16;
        // decoding images and choosing a palette takes a few hundred ms: keep it off the circuit's thread
        var frame = await Task.Run(() => renderer.Render(scene, mode));
        await gameCanvas.InvokeVoidAsync("setFrame", frame, scene.Room);
    }
}
