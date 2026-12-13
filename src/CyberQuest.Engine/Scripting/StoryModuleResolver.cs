using QBSharp.Core.Hosting;
using QBSharp.Core.Modules;
using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Scripting;

/// <summary>
/// Resolves <c>Import "rooms/street" As Street</c> against an <see cref="IStorySource"/>, relative to the importing file:
/// tries <c>name.bas</c>, then <c>name/__init__.bas</c>. Nothing outside the story can be imported.
/// </summary>
public sealed class StoryModuleResolver(IStorySource source) : IModuleResolver
{
    public ValueTask<ResolvedModule> ResolveAsync(ModuleRequest request, CancellationToken cancellationToken = default)
    {
        var baseDir = request.ImportingFile is { } f ? DirectoryOf(f) : "";
        var path = Normalize(baseDir.Length == 0 ? request.Name : $"{baseDir}/{request.Name}");
        foreach (var candidate in Candidates(path))
        {
            if (!source.Exists(candidate)) continue;
            return ValueTask.FromResult(new ResolvedModule(candidate, new ScriptSource(source.ReadText(candidate), candidate)));
        }
        throw new FileNotFoundException($"Module '{request.Name}' not found in story '{source.Name}' (looked for {path}.bas).");
    }

    private static IEnumerable<string> Candidates(string path)
    {
        if (path.EndsWith(".bas", StringComparison.OrdinalIgnoreCase)) { yield return path; yield break; }
        yield return path + ".bas";
        yield return path + "/__init__.bas";
    }

    private static string DirectoryOf(string file)
    {
        var i = file.LastIndexOf('/');
        return i < 0 ? "" : file[..i];
    }

    private static string Normalize(string path)
    {
        var parts = new List<string>();
        foreach (var p in path.Replace(Path.DirectorySeparatorChar, '/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (p == ".") continue;
            if (p == "..")
            {
                if (parts.Count == 0) throw new UnauthorizedAccessException($"Import escapes the story folder: {path}");
                parts.RemoveAt(parts.Count - 1);
            }
            else parts.Add(p);
        }
        return string.Join('/', parts);
    }
}
