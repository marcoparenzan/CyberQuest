using QBSharp.Core.Diagnostics;
using QBSharp.Core.Hosting;
using QBSharp.Core.Syntax;
using CyberQuest.Engine.Localization;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Scripting;

/// <summary>
/// A loaded story: the <see cref="StoryDefinition"/> built by running <c>story.bas</c> in a QBSharp session, plus the
/// script hooks (<c>OnStart</c>, <c>OnVerb</c>, <c>OnEnter</c>, <c>OnDescribe</c>) found in it and in the room modules.
/// Room modules are imported by <c>story.bas</c> with an alias equal to the room id: <c>Import "rooms/street" As street</c>.
/// </summary>
public sealed class StoryRuntime : IAsyncDisposable
{
    public const string MainFile = "story.bas";

    public const string OnStart = "OnStart", OnVerb = "OnVerb", OnEnter = "OnEnter", OnDescribe = "OnDescribe";
    private static readonly string[] HookNames = [OnStart, OnVerb, OnEnter, OnDescribe];

    private readonly IScriptSession session;
    private readonly HashSet<string> storyHooks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> roomHooks = new(StringComparer.OrdinalIgnoreCase);

    private StoryRuntime(IStorySource source, StoryDefinition definition, IScriptSession session, LanguagePack pack)
    {
        Source = source; Definition = definition; this.session = session; Pack = pack;
    }

    public IStorySource Source { get; }
    public StoryDefinition Definition { get; }
    /// <summary>The language of this runtime: built-in messages and vocabulary, extended by <c>lang/{code}.bas</c> when the story has one.</summary>
    public LanguagePack Pack { get; }

    /// <summary>"en", the built-in languages and every <c>lang/{code}.bas</c> of the story.</summary>
    public static IReadOnlyList<string> AvailableLanguages(IStorySource source) =>
        BuiltInLanguages.Codes
            .Concat(source.ListFiles()
                .Where(f => f.StartsWith("lang/", StringComparison.OrdinalIgnoreCase) && f.EndsWith(".bas", StringComparison.OrdinalIgnoreCase) && f.Count(c => c == '/') == 1)
                .Select(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant()))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Runs <c>story.bas</c> and discovers the hooks. Throws <see cref="StoryLoadException"/> with located diagnostics.</summary>
    public static async Task<StoryRuntime> LoadAsync(IStorySource source, GameApi? game = null, string? language = null, CancellationToken ct = default)
    {
        if (!source.Exists(MainFile))
            throw new StoryLoadException([new(MainFile, 1, 1, 1, true, "CQ0002", $"The story has no {MainFile}.")]);

        var definition = new StoryDefinition();
        var bindings = new HostBindings();
        bindings.SetValue("Story", new StoryBuilder(definition));
        bindings.SetValue("Game", game ?? new GameApi());
        var pack = BuiltInLanguages.Get(language);
        bindings.SetValue("Lang", new LangBuilder(pack));

        var engine = new ScriptEngine(
            options: new ScriptEngineOptions { UserLibraryDirectory = null, StandardLibraryDirectory = null },
            moduleResolver: new StoryModuleResolver(source));
        var session = engine.CreateSession(bindings);
        var runtime = new StoryRuntime(source, definition, session, pack);
        try
        {
            await session.ExecuteAsync(new ScriptSource(source.ReadText(MainFile), MainFile), ct);
        }
        catch (ScriptRuntimeException ex)
        {
            await session.DisposeAsync();
            throw new StoryLoadException([Describe(ex)]);
        }

        var problems = definition.Validate();
        if (problems.Count > 0)
        {
            await session.DisposeAsync();
            throw new StoryLoadException(problems.Select(p => new StoryDiagnostic(MainFile, 1, 1, 1, true, "CQ0001", p)).ToList());
        }

        // the language file (lang/it.bas) runs in its own module scope: it only sees Lang (and Story, Game)
        var langFile = $"lang/{pack.Code}.bas";
        if (!pack.IsEnglish && source.Exists(langFile))
        {
            try { await session.ExecuteAsync(new ScriptSource($"Import \"lang/{pack.Code}\" As __lang", "<lang>"), ct); }
            catch (ScriptRuntimeException ex) { await session.DisposeAsync(); throw new StoryLoadException([Describe(ex)]); }
        }

        await runtime.DiscoverHooksAsync(ct);
        return runtime;
    }

    /// <summary>
    /// Validates a story without playing it: syntax of every <c>.bas</c> file, then a real load (which also checks references).
    /// Returns an empty list when the story is sound.
    /// </summary>
    public static async Task<IReadOnlyList<StoryDiagnostic>> CheckAsync(IStorySource source, CancellationToken ct = default)
    {
        var found = new List<StoryDiagnostic>();
        var parser = new ScriptParser();
        foreach (var file in source.ListFiles().Where(f => f.EndsWith(".bas", StringComparison.OrdinalIgnoreCase)))
        {
            var result = parser.ParseScript(new ScriptSource(source.ReadText(file), file), ct);
            found.AddRange(result.Diagnostics.Select(StoryDiagnostic.From));
        }
        if (found.Any(d => d.IsError)) return found;

        try
        {
            await using var rt = await LoadAsync(source, null, null, ct);
            foreach (var code in AvailableLanguages(source).Where(c => source.Exists($"lang/{c}.bas")))
                found.AddRange(await CheckLanguageAsync(source, rt.Definition, code, ct));
        }
        catch (StoryLoadException ex) { found.AddRange(ex.Diagnostics); }
        return found;
    }

    /// <summary>
    /// Loads a language file and reports (as warnings, code CQ0100) the texts declared by the story that it does not
    /// translate: the intro, the titles and descriptions of rooms, the names and descriptions of entities.
    /// Texts spoken by hooks (<c>g.Say</c>) are only known at run time, see <see cref="Localizer.Missing"/>.
    /// </summary>
    private static async Task<IReadOnlyList<StoryDiagnostic>> CheckLanguageAsync(IStorySource source, StoryDefinition def, string code, CancellationToken ct)
    {
        var file = $"lang/{code}.bas";
        try
        {
            await using var rt = await LoadAsync(source, null, code, ct);
            var texts = rt.Pack.Texts;
            var declared = new List<string> { def.Intro };
            foreach (var r in def.Rooms.Values) { declared.Add(r.Title); declared.Add(r.Description); }
            foreach (var e in def.Entities.Values) { declared.Add(e.Name); declared.Add(e.Description); }
            return declared.Where(t => !string.IsNullOrWhiteSpace(t) && !texts.ContainsKey(t)).Distinct()
                .Select(t => new StoryDiagnostic(file, 1, 1, 1, false, "CQ0100", $"Missing translation ({code}): \"{(t.Length > 70 ? t[..70] + "..." : t)}\"")).ToList();
        }
        catch (StoryLoadException ex) { return ex.Diagnostics; }
    }

    private static StoryDiagnostic Describe(ScriptRuntimeException ex)
    {
        var d = ex.Diagnostic;
        return new(d.Span.File, d.Span.Start.Line, d.Span.Start.Column, Math.Max(1, d.Span.Length), true, d.Code, d.Message);
    }

    // ---- hooks ----

    private async Task DiscoverHooksAsync(CancellationToken ct)
    {
        foreach (var h in HookNames)
            if (await ProbeAsync(h, ct)) storyHooks.Add(h);
        foreach (var room in Definition.Rooms.Keys)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var h in HookNames)
                if (await ProbeAsync($"{room}.{h}", ct)) set.Add(h);
            roomHooks[room] = set;
        }
    }

    // Probing evaluates the bare name: a missing function/module is a runtime error, i.e. "no hook".
    private async Task<bool> ProbeAsync(string expression, CancellationToken ct)
    {
        try { await session.EvaluateAsync(new ScriptSource(expression, "<probe>"), ct); return true; }
        catch (ScriptRuntimeException) { return false; }
    }

    public bool HasRoomHook(string room, string hook) => roomHooks.TryGetValue(room, out var s) && s.Contains(hook);
    public bool HasStoryHook(string hook) => storyHooks.Contains(hook);

    /// <summary>Calls <c>OnStart(Game)</c> in the story script, if declared.</summary>
    public async Task RunStartAsync(CancellationToken ct)
    {
        if (HasStoryHook(OnStart)) await Call($"{OnStart}(Game)", ct);
    }

    /// <summary>Calls <c>OnEnter(Game, from)</c> in the room module and then in the story script.</summary>
    public async Task RunEnterAsync(string room, string from, CancellationToken ct)
    {
        session.SetVariable("__from", from);
        if (HasRoomHook(room, OnEnter)) await Call($"{room}.{OnEnter}(Game, __from)", ct);
        if (HasStoryHook(OnEnter)) await Call($"{OnEnter}(Game, __from)", ct);
    }

    /// <summary>Calls <c>OnDescribe(Game)</c>: lets a room (or the story) add lines to a room description.</summary>
    public async Task RunDescribeAsync(string room, CancellationToken ct)
    {
        if (HasRoomHook(room, OnDescribe)) await Call($"{room}.{OnDescribe}(Game)", ct);
        if (HasStoryHook(OnDescribe)) await Call($"{OnDescribe}(Game)", ct);
    }

    /// <summary>
    /// Calls <c>OnVerb(Game, verb, obj, target)</c> in the room module and then in the story script; the first that
    /// returns True has handled the command. Entity arguments are ids, or "" when absent.
    /// </summary>
    public async Task<bool> RunVerbAsync(string room, string verb, string obj, string target, CancellationToken ct)
    {
        session.SetVariable("__verb", verb);
        session.SetVariable("__obj", obj);
        session.SetVariable("__target", target);
        if (HasRoomHook(room, OnVerb) && await CallBool($"{room}.{OnVerb}(Game, __verb, __obj, __target)", ct)) return true;
        return HasStoryHook(OnVerb) && await CallBool($"{OnVerb}(Game, __verb, __obj, __target)", ct);
    }

    private async Task Call(string expression, CancellationToken ct)
    {
        try { await session.EvaluateAsync(new ScriptSource(expression, "<hook>"), ct); }
        catch (ScriptRuntimeException ex) { throw new StoryLoadException([Describe(ex)]); }
    }

    private async Task<bool> CallBool(string expression, CancellationToken ct)
    {
        try { return await session.EvaluateAsync(new ScriptSource(expression, "<hook>"), ct) is true; }
        catch (ScriptRuntimeException ex) { throw new StoryLoadException([Describe(ex)]); }
    }

    public ValueTask DisposeAsync() => session.DisposeAsync();
}
