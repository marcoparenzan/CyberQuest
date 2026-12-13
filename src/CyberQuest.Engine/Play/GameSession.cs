using CyberQuest.Engine.Localization;
using CyberQuest.Engine.Parsing;
using CyberQuest.Engine.Scripting;
using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Play;

/// <summary>What one player turn produced.</summary>
/// <param name="Lines">Text to show, in order (already in the session's language).</param>
/// <param name="SceneChanged">True when the room, its items or its flags changed: the scene should be redrawn.</param>
public sealed record TurnResult(IReadOnlyList<string> Lines, ParsedCommand Command, bool SceneChanged, bool Ended, bool Won);

/// <summary>
/// One play-through of a story: the state, the QBSharp runtime with the story's hooks, and the parser.
/// Not thread-safe: one command at a time (a Blazor circuit already guarantees that).
/// Logic is always English (ids, verbs, flags, hooks); the texts the player reads go through the <see cref="Localizer"/>.
/// </summary>
public sealed class GameSession : IAsyncDisposable
{
    private const int MaxMoveChain = 8;

    private readonly StoryRuntime runtime;
    private readonly IGameParser parser;
    private readonly List<string> lines = [];
    private readonly Queue<string> pendingMoves = new();
    private bool changed;

    private GameSession(StoryRuntime runtime, IGameParser parser, GameState state)
    {
        this.runtime = runtime; this.parser = parser; State = state;
        Loc = new Localizer(runtime.Pack);
    }

    public StoryDefinition Story => runtime.Definition;
    public IStorySource Source => runtime.Source;
    public GameState State { get; }
    /// <summary>Translates source texts into the session's language.</summary>
    public Localizer Loc { get; }
    /// <summary>The language code of this play-through ("en" by default).</summary>
    public string Language => Loc.Code;
    /// <summary>What to draw now.</summary>
    public SceneSnapshot Scene => SceneComposer.Compose(Story, State);
    /// <summary>The text emitted by <see cref="StartAsync"/>: the intro and the first room description.</summary>
    public IReadOnlyList<string> StartLines { get; private set; } = [];

    /// <summary>Loads the story, runs <c>OnStart</c> and enters the start room.</summary>
    public static async Task<GameSession> StartAsync(IStorySource source, IGameParser? parser = null,
        GameStartOptions? options = null, CancellationToken ct = default)
    {
        options ??= new();
        var api = new GameApi();
        var runtime = await StoryRuntime.LoadAsync(source, api, options.Language, ct);
        var story = runtime.Definition;

        var room = options.Room ?? story.StartRoom;
        if (!story.Rooms.ContainsKey(room)) throw new ArgumentException($"Unknown start room '{room}'.", nameof(options));

        var state = new GameState { RoomId = room };
        foreach (var r in story.Rooms.Values) state.RoomContents[r.Id] = [.. r.Contents];
        foreach (var id in options.Inventory)
        {
            if (!story.Entities.ContainsKey(id)) throw new ArgumentException($"Unknown entity '{id}' in the start inventory.", nameof(options));
            state.Detach(id); state.Inventory.Add(id);
        }
        foreach (var f in options.Flags) state.Flags.Add(f);

        var session = new GameSession(runtime, parser ?? new LocalParser(), state);
        api.Attach(session);
        await session.BeginAsync(options.ShowIntro, ct);
        return session;
    }

    private async Task BeginAsync(bool showIntro, CancellationToken ct)
    {
        lines.Clear();
        if (showIntro && !string.IsNullOrWhiteSpace(Story.Intro)) lines.Add(Loc.T(Story.Intro));
        await runtime.RunStartAsync(ct);
        await EnterRoomAsync("", ct);
        StartLines = [.. lines];
        lines.Clear();
    }

    // ---- public turn API ----

    /// <summary>Parses the text, executes the command and returns what happened.</summary>
    public async Task<TurnResult> SubmitAsync(string input, CancellationToken ct = default)
    {
        var cmd = await parser.ParseAsync(input, this, ct);
        return await ExecuteAsync(cmd, ct);
    }

    /// <summary>Executes an already parsed command.</summary>
    public async Task<TurnResult> ExecuteAsync(ParsedCommand cmd, CancellationToken ct = default)
    {
        lines.Clear(); changed = false;
        if (State.Ended)
        {
            lines.Add(Loc.T("The game is over."));
            return Result(cmd);
        }

        State.Moves++;
        var obj = ResolveEntity(cmd.Object) ?? "";
        var target = ResolveEntity(cmd.Target) ?? "";
        if (cmd.Verb == Verbs.Talk && target == "") { target = obj; obj = ""; }
        if (cmd.Verb == Verbs.Talk && target == "")
        {
            // "talk" with nobody named: if exactly one character is here, it is the one
            var here = State.ContentsOf(State.RoomId).Where(i => Story.Entities[i].Kind == EntityKind.Npc).ToList();
            if (here.Count == 1) target = here[0];
        }
        var direction = cmd.Verb == Verbs.Go ? DirAlias(cmd.Object ?? "") : obj;

        var handled = await runtime.RunVerbAsync(State.RoomId, cmd.Verb, cmd.Verb == Verbs.Go ? direction : obj, target, ct);
        if (!handled) await DefaultAsync(cmd, obj, target, ct);
        await DrainMovesAsync(ct);
        return Result(cmd);
    }

    private TurnResult Result(ParsedCommand cmd) => new([.. lines], cmd, changed, State.Ended, State.Won);

    // ---- called by GameApi ----

    /// <summary>Adds a line of narration (translated).</summary>
    internal void Emit(string text) => lines.Add(Loc.T(text));
    internal void Emit(string text, object?[] args) => lines.Add(Loc.T(text, args));
    internal void RequireEntity(string id) { if (!Story.Entities.ContainsKey(id)) throw new ArgumentException($"Unknown entity '{id}'."); changed = true; }
    internal void RequireRoom(string id) { if (!Story.Rooms.ContainsKey(id)) throw new ArgumentException($"Unknown room '{id}'."); changed = true; }
    internal void MoveTo(string room) { RequireRoom(room); pendingMoves.Enqueue(room); }

    internal void End(bool won, string text, object?[] args)
    {
        if (!string.IsNullOrWhiteSpace(text)) lines.Add(Loc.T(text, args));
        State.Ended = true; State.Won = won; changed = true;
    }

    // A hook cannot start another script evaluation while it runs, so GoTo only queues the move.
    private async Task DrainMovesAsync(CancellationToken ct)
    {
        var guard = 0;
        while (pendingMoves.Count > 0)
        {
            if (++guard > MaxMoveChain) { pendingMoves.Clear(); throw new InvalidOperationException("Too many chained GoTo calls (loop in OnEnter?)."); }
            var room = pendingMoves.Dequeue();
            var from = State.RoomId;
            State.PreviousRoomId = from; State.RoomId = room; changed = true;
            await EnterRoomAsync(from, ct);
        }
    }

    private async Task EnterRoomAsync(string from, CancellationToken ct)
    {
        await runtime.RunEnterAsync(State.RoomId, from, ct);
        await DescribeAsync(ct);
    }

    // ---- entities ----

    /// <summary>Ids of the entities the player can see or carry: the room's contents then the inventory.</summary>
    public IEnumerable<string> VisibleEntityIds() =>
        State.ContentsOf(State.RoomId).Concat(State.Inventory).Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>All the words that designate an entity in the session's language: id, English name and aliases, then the language's own.</summary>
    public IEnumerable<string> WordsOf(string entityId)
    {
        var e = Story.Entities[entityId];
        return e.Words.Concat(Loc.IsEnglish ? [] : [Loc.Pack.Texts.GetValueOrDefault(e.Name) ?? e.Name]).Concat(Loc.ExtraAliases(entityId));
    }

    /// <summary>The entity's name as the player reads it (translated).</summary>
    public string NameOf(string entityId) => Loc.T(Story.Entities[entityId].Name);

    /// <summary>
    /// Maps a noun or an id to an entity id: exact id first, then the longest alias contained in the text; entities that
    /// are visible win over those elsewhere in the story. Returns null when nothing matches.
    /// </summary>
    public string? ResolveEntity(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().ToLowerInvariant();
        var visible = VisibleEntityIds().ToList();
        // visible entities first (an exact id wins among them), then anything defined by the story
        var exact = visible.FirstOrDefault(v => v.Equals(t, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact;
        return Best(visible, t)
            ?? (Story.Entities.TryGetValue(t, out var e) ? e.Id : Best(Story.Entities.Keys, t));
    }

    private string? Best(IEnumerable<string> ids, string text)
    {
        string? best = null; var bestLen = 0;
        foreach (var id in ids)
        {
            foreach (var w in WordsOf(id))
            {
                var word = w.ToLowerInvariant();
                if (word.Length > bestLen && ContainsWord(text, word)) { best = id; bestLen = word.Length; }
            }
        }
        return best;
    }

    private static bool ContainsWord(string text, string word)
    {
        var i = text.IndexOf(word, StringComparison.Ordinal);
        while (i >= 0)
        {
            var before = i == 0 || !char.IsLetterOrDigit(text[i - 1]);
            var after = i + word.Length >= text.Length || !char.IsLetterOrDigit(text[i + word.Length]);
            if (before && after) return true;
            i = text.IndexOf(word, i + 1, StringComparison.Ordinal);
        }
        return false;
    }

    private bool IsVisible(string? id) => id is { Length: > 0 } && VisibleEntityIds().Contains(id, StringComparer.OrdinalIgnoreCase);

    // ---- default behaviour of the standard verbs ----

    private async Task DescribeAsync(CancellationToken ct)
    {
        var room = Story.Rooms[State.RoomId];
        var text = $"== {Loc.T(room.Title)} ==\n{Loc.T(room.Description)}";
        var here = State.ContentsOf(room.Id).Select(i => Story.Entities[i]).ToList();
        var items = here.Where(e => e is { Kind: EntityKind.Item, Takeable: true }).Select(e => NameOf(e.Id)).ToList();
        var npcs = here.Where(e => e.Kind == EntityKind.Npc).Select(e => NameOf(e.Id)).ToList();
        if (items.Count > 0) text += "\n" + Loc.T("You see here: {0}.", string.Join(", ", items));
        if (npcs.Count > 0) text += "\n" + Loc.T("Present: {0}.", string.Join(", ", npcs));
        if (room.Exits.Count > 0) text += "\n" + Loc.T("Exits: {0}.", string.Join(", ", room.Exits.Keys.Select(Loc.T)));
        lines.Add(text);
        await runtime.RunDescribeAsync(room.Id, ct);
    }

    private async Task DefaultAsync(ParsedCommand cmd, string obj, string target, CancellationToken ct)
    {
        switch (cmd.Verb)
        {
            case Verbs.Look:
                await DescribeAsync(ct); return;
            case Verbs.Examine:
                if (obj == "" && string.IsNullOrWhiteSpace(cmd.Object)) { await DescribeAsync(ct); return; }
                lines.Add(IsVisible(obj) ? Loc.T(Story.Entities[obj].Description) : Loc.T("You don't see anything like that."));
                return;
            case Verbs.Go: Go(cmd.Object); return;
            case Verbs.Take: Take(obj); return;
            case Verbs.Drop: Drop(obj); return;
            case Verbs.Inventory:
                lines.Add(State.Inventory.Count == 0
                    ? Loc.T("You are carrying nothing.")
                    : Loc.T("You are carrying: {0}.", string.Join(", ", State.Inventory.Select(NameOf))));
                return;
            case Verbs.Talk: Talk(target); return;
            case Verbs.Help:
                lines.Add(Loc.T("Try: look, examine <thing>, take, go east, talk to <someone>, buy <thing>, use <thing> on <thing>, enter the net. Free sentences work too: 'have a look at the window'."));
                return;
            case Verbs.Unknown:
                lines.Add(cmd.Reply is { } r ? Loc.T(r) : Loc.T("I don't understand what you want to do.")); return;
            default:
                lines.Add(Loc.T("Nothing happens.")); return;
        }
    }

    private void Go(string? dir)
    {
        var room = Story.Rooms[State.RoomId];
        dir = string.IsNullOrWhiteSpace(dir) ? null : DirAlias(dir.Trim().ToLowerInvariant());
        if (dir is null && room.Exits.Count == 1) dir = room.Exits.Keys.First();
        if (dir is null) { lines.Add(room.Exits.Count == 0 ? Loc.T("There is nowhere to go from here.") : Loc.T("Where do you want to go?")); return; }

        var match = room.Exits.FirstOrDefault(e =>
            e.Key.Equals(dir, StringComparison.OrdinalIgnoreCase) ||
            e.Value.Equals(dir, StringComparison.OrdinalIgnoreCase) ||
            Story.Rooms[e.Value].Title.Contains(dir, StringComparison.OrdinalIgnoreCase) ||
            Loc.T(Story.Rooms[e.Value].Title).Contains(dir, StringComparison.OrdinalIgnoreCase));
        if (match.Key is null) { lines.Add(Loc.T("You can't go that way.")); return; }
        MoveTo(match.Value);
    }

    /// <summary>Canonical direction words: stories name their exits in English (north, south, east, west...).</summary>
    private static string DirAlias(string d) => d.ToLowerInvariant() switch
    {
        "e" or "est" or "destra" or "right" => "east",
        "w" or "o" or "ovest" or "sinistra" or "left" => "west",
        "n" or "nord" => "north",
        "s" or "sud" => "south",
        var x => x
    };

    private void Take(string id)
    {
        if (id == "" || (!State.InRoom(id) && !State.Has(id))) { lines.Add(Loc.T("You don't see anything like that.")); return; }
        if (State.Has(id)) { lines.Add(Loc.T("You already have it.")); return; }
        var e = Story.Entities[id];
        if (!e.Takeable) { lines.Add(Loc.T("You can't take: {0}.", NameOf(id))); return; }
        State.Detach(id); State.Inventory.Add(id); changed = true;
        lines.Add(Loc.T("Taken: {0}.", NameOf(id)));
    }

    private void Drop(string id)
    {
        if (id == "" || !State.Has(id)) { lines.Add(Loc.T("You don't have anything like that.")); return; }
        State.Detach(id); State.ContentsOf(State.RoomId).Add(id); changed = true;
        lines.Add(Loc.T("Dropped: {0}.", NameOf(id)));
    }

    private void Talk(string npc)
    {
        if (npc == "")
            npc = State.ContentsOf(State.RoomId).FirstOrDefault(i => Story.Entities[i].Kind == EntityKind.Npc) ?? "";
        if (npc == "" || !State.InRoom(npc)) { lines.Add(Loc.T("There is nobody to talk to.")); return; }
        lines.Add(Loc.T("{0} has nothing to say to you.", NameOf(npc)));
    }

    public ValueTask DisposeAsync() => runtime.DisposeAsync();
}
