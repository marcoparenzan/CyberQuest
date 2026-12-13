using CyberQuest.Engine.Play;
using CyberQuest.Engine.Scripting;
using CyberQuest.Engine.Story;
using CyberQuest.UI.Services;

namespace CyberQuest.Studio.Services;

/// <summary>
/// The state of one Studio tab: the open story, the editor buffers (saved or not), the latest diagnostics and the
/// story definition built from the current buffers. Everything that plays or checks uses the buffers, so what you see
/// is what you typed, saved or not.
/// </summary>
public sealed class StudioSession(StoryCatalog catalog, GameSessionFactory games)
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".webp", ".gif", ".svg"];

    private readonly Dictionary<string, string> buffers = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> dirty = new(StringComparer.OrdinalIgnoreCase);

    public StoryCatalog Catalog => catalog;
    public GameSessionFactory Games => games;
    public DirectoryStorySource? Source { get; private set; }
    public string? StoryName { get; private set; }
    public string? OpenPath { get; private set; }
    public StoryDefinition? Definition { get; private set; }
    public IReadOnlyList<StoryDiagnostic> Diagnostics { get; private set; } = [];
    public bool HasErrors => Diagnostics.Any(d => d.IsError);
    /// <summary>Language the game is played in ("en" or any language the story offers).</summary>
    public string Language { get; set; } = "en";
    /// <summary>Look of the scene preview and of Play: hd, vga or ega.</summary>
    public string Graphics { get; set; } = "hd";
    public IReadOnlyList<string> Languages() => Source is null ? ["en"] : StoryRuntime.AvailableLanguages(Effective);
    public string AssetBase => StoryName is null ? "" : CyberQuestServiceExtensions.AssetBase(StoryName);

    /// <summary>Raised whenever the story, the files, the buffers or the diagnostics change.</summary>
    public event Action? Changed;
    private void Notify() => Changed?.Invoke();

    // ---- stories and files ----

    public IReadOnlyList<string> Stories() => catalog.Names();

    public async Task OpenStoryAsync(string name)
    {
        Source = catalog.Open(name);
        StoryName = name;
        buffers.Clear(); dirty.Clear();
        Language = "en";
        OpenPath = Source.Exists("story.bas") ? "story.bas" : Files().FirstOrDefault(IsEditable);
        await RefreshAsync();
    }

    public IEnumerable<string> Files() => Source?.ListFiles() ?? [];
    public IEnumerable<string> ScriptFiles() => Files().Where(IsEditable);
    public IEnumerable<string> ImageFiles() => Files().Where(IsImage);
    public static bool IsEditable(string path) => path.EndsWith(".bas", StringComparison.OrdinalIgnoreCase);
    public static bool IsImage(string path) => ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    public bool IsDirty(string path) => dirty.Contains(path);
    public bool AnyDirty => dirty.Count > 0;

    public string ReadText(string path) =>
        buffers.TryGetValue(path, out var t) ? t : Source?.ReadText(path) ?? "";

    public void Open(string path) { OpenPath = path; Notify(); }

    /// <summary>The editor reports new text: keep it in the buffer (not on disk until <see cref="Save"/>).</summary>
    public void SetBuffer(string path, string text)
    {
        if (Source is null) return;
        var onDisk = Source.Exists(path) ? Source.ReadText(path) : null;
        buffers[path] = text;
        if (text == onDisk) dirty.Remove(path); else dirty.Add(path);
        Notify();
    }

    public void Save(string path)
    {
        if (Source is null || !buffers.TryGetValue(path, out var text)) return;
        Source.WriteText(path, text);
        dirty.Remove(path);
        Notify();
    }

    public void SaveAll() { foreach (var p in dirty.ToList()) Save(p); }

    /// <summary>The story as the editor currently holds it: disk files plus unsaved buffers.</summary>
    public IStorySource Effective => Source is null
        ? throw new InvalidOperationException("No story open.")
        : new OverlayStorySource(Source, new Dictionary<string, string>(buffers));

    // ---- checking ----

    /// <summary>Re-checks the story with the current buffers and rebuilds the definition when it loads.</summary>
    public async Task RefreshAsync(CancellationToken ct = default)
    {
        if (Source is null) { Notify(); return; }
        var source = Effective;
        var diags = await StoryRuntime.CheckAsync(source, ct);
        Diagnostics = diags;
        if (!diags.Any(d => d.IsError))
        {
            try
            {
                await using var rt = await StoryRuntime.LoadAsync(source, null, null, ct);
                Definition = rt.Definition;
            }
            catch (StoryLoadException ex) { Diagnostics = [.. diags, .. ex.Diagnostics]; }
        }
        Notify();
    }

    // ---- playing ----

    /// <summary>Starts a game from the current buffers: the whole game, or one room with a prepared inventory and flags.</summary>
    public Task<GameSession> PlayAsync(GameStartOptions? options = null, CancellationToken ct = default) =>
        games.StartAsync(Effective, (options ?? new()) with { Language = Language }, ct);

    // ---- authoring helpers ----

    /// <summary>Creates <c>rooms/{id}.bas</c> from a template and imports it from <c>story.bas</c>.</summary>
    public async Task NewRoomAsync(string id)
    {
        if (Source is null) throw new InvalidOperationException("No story open.");
        id = id.Trim();
        if (id.Length == 0 || !(char.IsLetter(id[0]) || id[0] == '_') || id.Any(c => !(char.IsLetterOrDigit(c) || c == '_')))
            throw new ArgumentException("Room id: letters, digits and underscore only (it is also the script alias).");
        var path = $"rooms/{id}.bas";
        if (Source.Exists(path) || buffers.ContainsKey(path)) throw new InvalidOperationException($"{path} already exists.");

        buffers[path] = StoryTemplates.Room(id); dirty.Add(path);
        var story = ReadText("story.bas").TrimEnd();
        var import = $"Import \"rooms/{id}\" As {id}";
        var lastImport = story.Split('\n').Select((l, i) => (l, i)).LastOrDefault(x => x.l.TrimStart().StartsWith("Import ", StringComparison.OrdinalIgnoreCase));
        var lines = story.Split('\n').ToList();
        lines.Insert(lastImport.l is null ? lines.Count : lastImport.i + 1, import);
        SetBuffer("story.bas", string.Join('\n', lines).Replace("\r", "") + "\n");
        Save(path); Save("story.bas");
        OpenPath = path;
        await RefreshAsync();
    }
}

public static class StoryTemplates
{
    public static string Room(string id) => $$"""
        ' Room: {{id}}

        Dim r = Story.Room("{{id}}")
        r.Title = "{{id}}"
        r.Description = "Describe the room here."
        ' r.Exit("est", "other_room")
        ' r.Contains("some_item")

        r.Background("scenes/{{id}}.png")
        r.Player(50, 94, 36)

        Function OnVerb(g, verb, obj, target) As Boolean
            Return False
        End Function
        """.Replace("\r", "") + "\n";
}
