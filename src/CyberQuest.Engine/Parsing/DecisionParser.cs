using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RalfAI.Decisions;
using CyberQuest.Engine.Play;

namespace CyberQuest.Engine.Parsing;

/// <summary>
/// Natural-language parser backed by a decision model (Microsoft-Decision-1 through RalfAI's <see cref="IDecisionClient"/>).
/// The model does not generate text: it answers typed <c>choice</c> questions. One request asks four questions about the
/// player's sentence (verb, object, target, direction), with options limited to what exists in the current room.
/// </summary>
public sealed class DecisionParser(IDecisionClient client, ILogger<DecisionParser>? log = null) : IGameParser
{
    private const string None = "none";

    /// <summary>Below this confidence on the verb the answer is rejected (so a fallback can take over).</summary>
    public double MinVerbConfidence { get; init; } = 0.55;

    private readonly ILogger log = (ILogger?)log ?? NullLogger.Instance;

    private static readonly Dictionary<string, string> VerbCriteria = new()
    {
        [Verbs.Look] = "look around, describe the room",
        [Verbs.Examine] = "examine, inspect, search or read something or someone closely",
        [Verbs.Go] = "move, go, walk, enter or leave towards another place",
        [Verbs.Take] = "take, pick up or grab an object",
        [Verbs.Drop] = "drop, put down or throw away an object the player carries",
        [Verbs.Use] = "use, activate, launch or insert an object (possibly on another one)",
        [Verbs.Talk] = "talk to, ask or greet a character",
        [Verbs.Give] = "give, hand over or offer an object to a character",
        [Verbs.Buy] = "buy or purchase something from a seller",
        [Verbs.JackIn] = "connect to cyberspace, plug into the net with the deck",
        [Verbs.JackOut] = "disconnect or leave cyberspace",
        [Verbs.Inventory] = "check what the player is carrying",
        [Verbs.Help] = "ask for help or hints about the game",
        [Verbs.Unknown] = "a sentence that is not a game action, makes no sense or is impossible",
    };

    public async Task<ParsedCommand> ParseAsync(string input, GameSession session, CancellationToken ct = default)
    {
        var (request, entities) = BuildRequest(input, session);
        var result = await client.DecideAsync(request, ct);
        return ToCommand(result, entities, MinVerbConfidence, log);
    }

    private static string LanguageName(GameSession session) => session.Loc.IsEnglish ? "English" : $"the language '{session.Language}' (or any other)";

    internal static (DecisionRequest Request, HashSet<string> Entities) BuildRequest(string input, GameSession session)
    {
        var story = session.Story;
        var room = story.Rooms[session.State.RoomId];

        // Nameable entities: what the player can see or carry.
        var entities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in session.VisibleEntityIds())
        {
            var e = story.Entities[id];
            var text = $"{e.Name}: {e.Description}";
            // in another language add what the player reads, so the model can match their words
            if (!session.Loc.IsEnglish) text += $" / {session.NameOf(id)}: {session.Loc.T(e.Description)}";
            entities[id] = text.Length > 160 ? text[..160] : text;
        }

        Dictionary<string, string> WithNone(string noneText) => new(entities) { [None] = noneText };

        var questions = new Dictionary<string, DecisionQuestion>
        {
            ["verb"] = DecisionQuestion.Choice($"Which action does the player want to perform in this cyberpunk text adventure? The player writes in {LanguageName(session)}.", VerbCriteria),
            ["object"] = DecisionQuestion.Choice(
                "What is the MAIN object or character the player acts on (what they take, examine, use, give, buy, or who they talk to)?",
                WithNone("no object or character mentioned")),
            ["target"] = DecisionQuestion.Choice(
                "If the action involves a second element (recipient of a gift, target of a use), which is it?",
                WithNone("no second element")),
        };

        if (room.Exits.Count > 0)
        {
            var dirs = room.Exits.ToDictionary(
                e => e.Key,
                e => $"go {e.Key}, towards: {story.Rooms[e.Value].Title}");
            dirs[None] = "no direction given";
            questions["direction"] = DecisionQuestion.Choice("Which direction does the player want to go?", dirs);
        }

        return (new DecisionRequest(input, questions), entities.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    internal static ParsedCommand ToCommand(DecisionResult result, HashSet<string> entities, double minVerbConfidence, ILogger? log = null)
    {
        string? Pick(string question, out double confidence)
        {
            confidence = 0;
            if (!result.Answers.TryGetValue(question, out var a)) return null;
            confidence = a.Confidence ?? 0;
            return a.Choice is null or None ? null : a.Choice;
        }

        var verb = Pick("verb", out var vConf) ?? Verbs.Unknown;
        if (!Verbs.All.Contains(verb)) verb = Verbs.Unknown;
        if (vConf < minVerbConfidence)
            throw new InvalidOperationException($"Low confidence on the verb ({vConf:P0}).");

        var obj = Pick("object", out _);
        var target = Pick("target", out _);
        if (obj is not null && !entities.Contains(obj)) obj = null;
        if (target is not null && !entities.Contains(target)) target = null;
        if (obj is not null && string.Equals(obj, target, StringComparison.OrdinalIgnoreCase)) target = null;
        var dir = Pick("direction", out _);

        log?.LogDebug("Decision: verb={Verb} ({Conf:P0}) object={Obj} target={Target} dir={Dir}", verb, vConf, obj, target, dir);

        if (verb == Verbs.Go) obj = dir ?? obj;
        else if (verb == Verbs.Talk) { target ??= obj; obj = null; }
        return new ParsedCommand(verb, obj, target, null, "Microsoft-Decision-1");
    }
}

/// <summary>Tries the decision parser; when it is missing, fails or is unsure, falls back to the local rules.</summary>
public sealed class FallbackParser(IGameParser? primary, IGameParser fallback, ILogger<FallbackParser>? log = null) : IGameParser
{
    private readonly ILogger log = (ILogger?)log ?? NullLogger.Instance;

    public async Task<ParsedCommand> ParseAsync(string input, GameSession session, CancellationToken ct = default)
    {
        if (primary is not null)
        {
            try { return await primary.ParseAsync(input, session, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Decision parser unavailable or unsure; using the local parser.");
            }
        }
        return await fallback.ParseAsync(input, session, ct);
    }
}
