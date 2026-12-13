using CyberQuest.Engine.Play;

namespace CyberQuest.Engine.Parsing;

/// <summary>
/// Rule-based parser (verb + nouns): the offline fallback when no decision model is available. Its vocabulary comes from
/// the session's language pack (English always, plus the words of the game language). Nouns are returned as raw text;
/// <see cref="GameSession"/> resolves them against the story vocabulary.
/// </summary>
public sealed class LocalParser : IGameParser
{
    private static readonly string[] DirectionWords =
        ["n", "s", "e", "w", "north", "south", "east", "west", "nord", "sud", "est", "ovest", "o"];

    // "enter the net" / "jack in": entering cyberspace is a verb of its own (jack_in), whatever the language
    private static readonly string[] NetWords = ["net", "cyberspace", "matrix", "grid", "rete", "cyberspazio"];
    private static readonly string[] JackOutPhrases = ["jack out", "log out", "logout", "disconnect", "unplug", "exit the net", "leave the net", "scollegati", "disconnetti", "esci dalla rete"];

    public Task<ParsedCommand> ParseAsync(string input, GameSession session, CancellationToken ct = default)
    {
        var pack = session.Loc.Pack;
        var words = input.ToLowerInvariant()
            .Split([' ', ',', '.', '!', '?', '\'', ';', ':'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return Done(new(Verbs.Unknown, Reply: "Tell me what you want to do."));

        var phrase = string.Join(' ', words);
        if (JackOutPhrases.Any(p => phrase == p)) return Done(new(Verbs.JackOut));

        var verb = FindVerb(pack, words[0]);
        if (verb is null && DirectionWords.Contains(words[0])) verb = Verbs.Go;
        if (verb is null)
            return Done(new(Verbs.Unknown, Reply: "I don't understand. Try a simple verb (look, take, go...)."));

        // "enter the net", "connect to the grid", "jack in"
        if ((verb is Verbs.Go or Verbs.JackIn) && words.Skip(1).Any(w => NetWords.Contains(w)) || phrase is "jack in")
            return Done(new(Verbs.JackIn));

        var rest = words.Skip(1).Where(w => !pack.StopWords.Contains(w)).ToList();
        string? obj = rest.Count > 0 ? string.Join(' ', rest) : null;

        if (verb == Verbs.Go)
        {
            // "n", "east" alone, or "go to the east" -> the direction is the last meaningful word
            obj = DirectionWords.Contains(words[0]) ? words[0] : rest.LastOrDefault();
        }

        string? target = null;
        var idx = Array.FindIndex(words, 1, w => pack.Prepositions.Contains(w));
        if (verb is Verbs.Use or Verbs.Give && idx > 1)
        {
            obj = string.Join(' ', words[1..idx].Where(w => !pack.StopWords.Contains(w)));
            target = string.Join(' ', words[(idx + 1)..].Where(w => !pack.StopWords.Contains(w)));
        }
        if (verb == Verbs.Talk) { target = obj; obj = null; }
        return Done(new(verb, obj, target));
    }

    private static string? FindVerb(Localization.LanguagePack pack, string word)
    {
        foreach (var v in Verbs.All)
            if (pack.VerbWords.TryGetValue(v, out var list) && list.Contains(word)) return v;
        return null;
    }

    private static Task<ParsedCommand> Done(ParsedCommand c) => Task.FromResult(c);
}
