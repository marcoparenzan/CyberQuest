using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RalfAI.Decisions;
using RalfAI.Providers;
using CyberQuest.Engine.Parsing;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;

namespace CyberQuest.UI.Services;

/// <summary>Section <c>CyberQuest</c> of the configuration.</summary>
public sealed class CyberQuestOptions
{
    public const string Section = "CyberQuest";

    /// <summary>Folder that contains the stories (one sub-folder each). Default: the nearest <c>stories</c> folder going up from the app.</summary>
    public string? StoriesRoot { get; set; }
    /// <summary>The story the Player opens (a sub-folder name). Default: the first one found.</summary>
    public string? Story { get; set; }
    /// <summary>Optional path of a Ralf-style config.json: only its AzureAIFoundry group is read, to reach Microsoft-Decision-1.</summary>
    public string? RalfConfigFile { get; set; }
    /// <summary>Language of the texts and of what the player types: "en" (default), "it", or any code with a <c>lang/{code}.bas</c> in the story.</summary>
    public string Language { get; set; } = "en";
    /// <summary>Look of the scenes: <c>hd</c> (default), <c>vga</c> (256 colours) or <c>ega</c> (16 colours). The Player also accepts <c>?gfx=vga</c>.</summary>
    public string Graphics { get; set; } = "hd";
}

/// <summary>The stories available on disk.</summary>
public sealed class StoryCatalog
{
    public StoryCatalog(string root) { Root = Path.GetFullPath(root); }

    public string Root { get; }

    /// <summary>Names of the folders that contain a <c>story.bas</c>.</summary>
    public IReadOnlyList<string> Names() =>
        !Directory.Exists(Root) ? [] :
        Directory.EnumerateDirectories(Root)
            .Where(d => File.Exists(Path.Combine(d, "story.bas")))
            .Select(d => Path.GetFileName(d)!)
            .Order(StringComparer.OrdinalIgnoreCase).ToList();

    public DirectoryStorySource Open(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('/') || name.Contains((char)92) || name.Contains(".."))
            throw new ArgumentException($"Invalid story name '{name}'.", nameof(name));
        return new DirectoryStorySource(Path.Combine(Root, name));
    }

    public bool Exists(string name) => Names().Contains(name, StringComparer.OrdinalIgnoreCase);

    public static string? FindStoriesRoot(string startDirectory)
    {
        for (var d = new DirectoryInfo(startDirectory); d is not null; d = d.Parent)
        {
            var candidate = Path.Combine(d.FullName, "stories");
            if (Directory.Exists(candidate)) return candidate;
        }
        return null;
    }
}

/// <summary>Starts game sessions with the configured parser (decision model when available, local rules otherwise).</summary>
public sealed class GameSessionFactory(StoryCatalog catalog, IGameParser parser)
{
    public StoryCatalog Catalog => catalog;
    public IGameParser Parser => parser;

    public Task<GameSession> StartAsync(string story, GameStartOptions? options = null, CancellationToken ct = default) =>
        GameSession.StartAsync(catalog.Open(story), parser, options, ct);

    /// <summary>Same, from an arbitrary source (Studio: a story with unsaved editor buffers).</summary>
    public Task<GameSession> StartAsync(IStorySource source, GameStartOptions? options = null, CancellationToken ct = default) =>
        GameSession.StartAsync(source, parser, options, ct);
}

public static class CyberQuestServiceExtensions
{
    /// <summary>Registers the catalog, the parser and the session factory.</summary>
    public static IServiceCollection AddCyberQuest(this IServiceCollection services, IConfiguration config, string contentRoot)
    {
        var options = new CyberQuestOptions();
        config.GetSection(CyberQuestOptions.Section).Bind(options);
        services.AddSingleton(options);

        var root = options.StoriesRoot
            ?? StoryCatalog.FindStoriesRoot(contentRoot)
            ?? StoryCatalog.FindStoriesRoot(AppContext.BaseDirectory)
            ?? Path.Combine(contentRoot, "stories");
        services.AddSingleton(new StoryCatalog(root));

        services.AddSingleton<IGameParser>(sp =>
        {
            var log = sp.GetRequiredService<ILoggerFactory>();
            IGameParser? primary = null;
            var client = TryCreateDecisionClient(config, options, log.CreateLogger("CyberQuest.Decision"));
            if (client is not null) primary = new DecisionParser(client, log.CreateLogger<DecisionParser>());
            return new FallbackParser(primary, new LocalParser(), log.CreateLogger<FallbackParser>());
        });
        services.AddSingleton<GameSessionFactory>();
        return services;
    }

    // The decision model is optional: without credentials the game plays with the local parser.
    private static IDecisionClient? TryCreateDecisionClient(IConfiguration config, CyberQuestOptions options, ILogger log)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(options.RalfConfigFile) && File.Exists(options.RalfConfigFile))
                return DecisionClientFactory.CreateFromConfigFile(options.RalfConfigFile);
            if (!string.IsNullOrWhiteSpace(config["AzureAIFoundry:Endpoint"]) && !string.IsNullOrWhiteSpace(config["AzureAIFoundry:ApiKey"]))
                return DecisionClientFactory.Create(config);
        }
        catch (Exception ex)
        {
            log.LogWarning("Decision model not configured ({Reason}); using the local parser.", ex.Message);
        }
        log.LogInformation("No decision model configured: using the local parser.");
        return null;
    }

    /// <summary>
    /// Serves the images of a story: <c>GET {prefix}/{story}/assets/{path}</c> reads <c>assets/{path}</c> of the story folder.
    /// The URL a <see cref="GameView"/> needs as <c>AssetBase</c> is <see cref="AssetBase"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapStoryAssets(this IEndpointRouteBuilder app, string prefix = "/stories")
    {
        var types = new FileExtensionContentTypeProvider();
        app.MapGet($"{prefix}/{{story}}/assets/{{**path}}", (string story, string path, StoryCatalog catalog) =>
        {
            if (!catalog.Exists(story) || string.IsNullOrWhiteSpace(path)) return Results.NotFound();
            Stream? s;
            try { s = catalog.Open(story).OpenRead("assets/" + path); }
            catch (UnauthorizedAccessException) { return Results.NotFound(); }
            if (s is null) return Results.NotFound();
            if (!types.TryGetContentType(path, out var ct)) ct = "application/octet-stream";
            return Results.Stream(s, ct);
        });
        return app;
    }

    public static string AssetBase(string story, string prefix = "/stories") => $"{prefix}/{Uri.EscapeDataString(story)}/assets";
}
