namespace CyberQuest.Engine.Story;

/// <summary>
/// Where a story lives: a tree of text files (<c>story.bas</c>, <c>rooms/*.bas</c>...) plus binary assets.
/// Paths are relative to the story root, with forward slashes.
/// </summary>
public interface IStorySource
{
    string Name { get; }
    bool Exists(string path);
    string ReadText(string path);
    /// <summary>Every file of the story, relative paths.</summary>
    IEnumerable<string> ListFiles();
    /// <summary>Opens a binary asset (an image) or null when missing.</summary>
    Stream? OpenRead(string path);
}

/// <summary>A story stored in a folder on disk. Assets live under <c>assets/</c>.</summary>
public sealed class DirectoryStorySource : IStorySource
{
    private readonly string root;

    public DirectoryStorySource(string root)
    {
        this.root = Path.GetFullPath(root);
        if (!Directory.Exists(this.root)) throw new DirectoryNotFoundException($"Story folder not found: {this.root}");
    }

    public string Root => root;
    public string Name => Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    public bool Exists(string path) => File.Exists(Resolve(path));
    public string ReadText(string path) => File.ReadAllText(Resolve(path));
    public Stream? OpenRead(string path) => File.Exists(Resolve(path)) ? File.OpenRead(Resolve(path)) : null;

    public IEnumerable<string> ListFiles() =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(f => !f.StartsWith(".") && !f.Contains("/."))
            .Order(StringComparer.OrdinalIgnoreCase);

    /// <summary>Writes a text file (used by Studio). The path must stay inside the story folder.</summary>
    public void WriteText(string path, string text)
    {
        var full = Resolve(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    public void Delete(string path) { var f = Resolve(path); if (File.Exists(f)) File.Delete(f); }

    private string Resolve(string path)
    {
        var full = Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && full != root)
            throw new UnauthorizedAccessException($"Path escapes the story folder: {path}");
        return full;
    }
}

/// <summary>Wraps another source and overrides the text of some files (unsaved editor buffers).</summary>
public sealed class OverlayStorySource(IStorySource inner, IReadOnlyDictionary<string, string> overrides) : IStorySource
{
    public string Name => inner.Name;
    public bool Exists(string path) => overrides.ContainsKey(path) || inner.Exists(path);
    public string ReadText(string path) => overrides.TryGetValue(path, out var t) ? t : inner.ReadText(path);
    public IEnumerable<string> ListFiles() => inner.ListFiles().Concat(overrides.Keys).Distinct(StringComparer.OrdinalIgnoreCase);
    public Stream? OpenRead(string path) => inner.OpenRead(path);
}

/// <summary>A story held in memory (tests, samples).</summary>
public sealed class InMemoryStorySource(string name, IReadOnlyDictionary<string, string> files) : IStorySource
{
    public string Name => name;
    public bool Exists(string path) => files.ContainsKey(path);
    public string ReadText(string path) => files.TryGetValue(path, out var t) ? t : throw new FileNotFoundException(path);
    public IEnumerable<string> ListFiles() => files.Keys;
    public Stream? OpenRead(string path) => files.TryGetValue(path, out var t) ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(t)) : null;
}
