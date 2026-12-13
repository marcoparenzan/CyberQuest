using CyberQuest.Engine.Parsing;

namespace CyberQuest.Engine.Localization;

/// <summary>
/// Everything a language adds to a story: translated texts, the words the local parser understands, extra aliases for
/// entities. Logic (ids, verbs, flags, hooks) is always English; only what the player reads and types is localised.
/// Texts are keyed by their <b>English source text</b>, gettext style: a story is written in English and a language pack
/// maps each English string to its translation.
/// </summary>
public sealed class LanguagePack(string code)
{
    public string Code { get; } = code;

    /// <summary>English source text -> translation (ordinal, case-sensitive).</summary>
    public Dictionary<string, string> Texts { get; } = new(StringComparer.Ordinal);
    /// <summary>Canonical verb -> synonyms in this language (for the local parser).</summary>
    public Dictionary<string, List<string>> VerbWords { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Entity id -> extra words in this language.</summary>
    public Dictionary<string, List<string>> EntityAliases { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> StopWords { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Words that introduce a second noun ("use X <i>on</i> Y").</summary>
    public HashSet<string> Prepositions { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEnglish => Code.Equals("en", StringComparison.OrdinalIgnoreCase);

    public void AddVerb(string verb, IEnumerable<string> words)
    {
        if (!Verbs.All.Contains(verb)) throw new ArgumentException($"Unknown verb '{verb}'. Verbs: {string.Join(", ", Verbs.All)}.");
        if (!VerbWords.TryGetValue(verb, out var list)) VerbWords[verb] = list = [];
        foreach (var w in words.Select(w => w.Trim().ToLowerInvariant()).Where(w => w.Length > 0))
            if (!list.Contains(w)) list.Add(w);
    }

    public void AddAliases(string entityId, IEnumerable<string> words)
    {
        if (!EntityAliases.TryGetValue(entityId, out var list)) EntityAliases[entityId] = list = [];
        foreach (var w in words.Select(w => w.Trim()).Where(w => w.Length > 0))
            if (!list.Contains(w, StringComparer.OrdinalIgnoreCase)) list.Add(w);
    }

    /// <summary>A deep copy, so a story can extend a built-in pack without changing it.</summary>
    public LanguagePack Clone()
    {
        var c = new LanguagePack(Code);
        foreach (var (k, v) in Texts) c.Texts[k] = v;
        foreach (var (k, v) in VerbWords) c.VerbWords[k] = [.. v];
        foreach (var (k, v) in EntityAliases) c.EntityAliases[k] = [.. v];
        foreach (var w in StopWords) c.StopWords.Add(w);
        foreach (var w in Prepositions) c.Prepositions.Add(w);
        return c;
    }
}

/// <summary>Translates source texts for one play-through and remembers what had no translation.</summary>
public sealed class Localizer(LanguagePack pack)
{
    private readonly HashSet<string> missing = new(StringComparer.Ordinal);

    public LanguagePack Pack { get; } = pack;
    public string Code => Pack.Code;
    public bool IsEnglish => Pack.IsEnglish;

    /// <summary>Source texts that were asked for in this language but have no translation (empty for English).</summary>
    public IReadOnlyCollection<string> Missing => missing;

    /// <summary>The translation of an English source text, or the text itself.</summary>
    public string T(string source)
    {
        if (string.IsNullOrEmpty(source) || Pack.IsEnglish) return source;
        if (Pack.Texts.TryGetValue(source, out var t)) return t;
        missing.Add(source);
        return source;
    }

    /// <summary>Translates, then fills <c>{0}</c>, <c>{1}</c>... with the arguments.</summary>
    public string T(string source, params object?[] args) =>
        args.Length == 0 ? T(source) : string.Format(System.Globalization.CultureInfo.InvariantCulture, T(source), args);

    public IEnumerable<string> ExtraAliases(string entityId) =>
        Pack.EntityAliases.TryGetValue(entityId, out var l) ? l : [];
}

/// <summary>The languages the engine knows by itself: the messages of the engine and the words of the local parser.</summary>
public static class BuiltInLanguages
{
    public static readonly string[] Codes = ["en", "it"];

    public static LanguagePack English() => WithEnglishParser(new LanguagePack("en"));

    /// <summary>The pack for a code: Italian is built in; any other code starts with the English vocabulary and no texts.</summary>
    public static LanguagePack Get(string? code)
    {
        var c = string.IsNullOrWhiteSpace(code) ? "en" : code.Trim().ToLowerInvariant();
        return c switch
        {
            "en" => English(),
            "it" => Italian(),
            _ => WithEnglishParser(new LanguagePack(c)),
        };
    }

    public static bool IsBuiltIn(string code) => Codes.Contains(code, StringComparer.OrdinalIgnoreCase);

    private static LanguagePack WithEnglishParser(LanguagePack p)
    {
        p.AddVerb(Verbs.Look, ["look", "l"]);
        p.AddVerb(Verbs.Examine, ["examine", "inspect", "check", "search", "read", "x"]);
        p.AddVerb(Verbs.Go, ["go", "walk", "enter", "exit", "n", "s", "e", "w", "north", "south", "east", "west"]);
        p.AddVerb(Verbs.Take, ["take", "get", "grab", "pick"]);
        p.AddVerb(Verbs.Drop, ["drop", "leave", "put"]);
        p.AddVerb(Verbs.Use, ["use", "activate", "launch", "insert", "run", "throw"]);
        p.AddVerb(Verbs.Talk, ["talk", "speak", "ask", "greet"]);
        p.AddVerb(Verbs.Give, ["give", "hand", "offer"]);
        p.AddVerb(Verbs.Buy, ["buy", "purchase"]);
        p.AddVerb(Verbs.JackIn, ["jack", "connect", "plug"]);
        p.AddVerb(Verbs.JackOut, ["disconnect", "unplug"]);
        p.AddVerb(Verbs.Inventory, ["inventory", "inv", "i"]);
        p.AddVerb(Verbs.Help, ["help", "?"]);
        foreach (var w in new[] { "the", "a", "an", "to", "at", "on", "onto", "with", "in", "into", "of", "from", "toward", "towards", "against", "for", "my", "that", "this" })
            p.StopWords.Add(w);
        foreach (var w in new[] { "on", "onto", "to", "with", "at", "into", "against" })
            p.Prepositions.Add(w);
        return p;
    }

    /// <summary>Engine messages and parser vocabulary in Italian. Stories add their own texts in <c>lang/it.bas</c>.</summary>
    private static LanguagePack Italian()
    {
        var p = WithEnglishParser(new LanguagePack("it"));   // English words keep working, Italian ones are added
        var t = p.Texts;
        t["The game is over."] = "La partita è finita.";
        t["You don't see anything like that."] = "Non vedi nulla del genere.";
        t["There is nowhere to go from here."] = "Da qui non si va da nessuna parte.";
        t["Where do you want to go?"] = "Dove vuoi andare?";
        t["You can't go that way."] = "Da lì non si passa.";
        t["You can't take: {0}."] = "Non puoi prendere: {0}.";
        t["You already have it."] = "Ce l'hai già.";
        t["You don't have anything like that."] = "Non hai niente del genere.";
        t["Taken: {0}."] = "Prendi: {0}.";
        t["Dropped: {0}."] = "Lasci: {0}.";
        t["You are carrying nothing."] = "Non porti nulla con te.";
        t["You are carrying: {0}."] = "Porti con te: {0}.";
        t["There is nobody to talk to."] = "Non c'è nessuno con cui parlare.";
        t["{0} has nothing to say to you."] = "{0} non ha niente da dirti.";
        t["You see here: {0}."] = "Qui vedi: {0}.";
        t["Present: {0}."] = "Presenti: {0}.";
        t["Exits: {0}."] = "Uscite: {0}.";
        t["Nothing happens."] = "Non succede nulla.";
        t["north"] = "nord"; t["south"] = "sud"; t["east"] = "est"; t["west"] = "ovest";
        t["I don't understand what you want to do."] = "Non capisco cosa vuoi fare.";
        t["Tell me what you want to do."] = "Dimmi cosa vuoi fare.";
        t["I don't understand. Try a simple verb (look, take, go...)."] = "Non capisco. Prova con un verbo semplice (guarda, prendi, vai...).";
        t["Try: look, examine <thing>, take, go east, talk to <someone>, buy <thing>, use <thing> on <thing>, enter the net. Free sentences work too: 'have a look at the window'."] =
            "Prova: guarda, esamina <cosa>, prendi, vai a est, parla con <qualcuno>, compra <cosa>, usa <cosa> su <cosa>, entra nella rete. Anche le frasi libere funzionano: 'dai un'occhiata alla finestra'.";

        p.AddVerb(Verbs.Look, ["guarda", "osserva"]);
        p.AddVerb(Verbs.Examine, ["esamina", "ispeziona", "controlla", "fruga", "frugare", "leggi"]);
        p.AddVerb(Verbs.Go, ["vai", "va", "entra", "cammina", "muoviti", "esci", "nord", "sud", "est", "ovest", "o"]);
        p.AddVerb(Verbs.Take, ["prendi", "raccogli", "afferra"]);
        p.AddVerb(Verbs.Drop, ["lascia", "posa", "butta"]);
        p.AddVerb(Verbs.Use, ["usa", "attiva", "lancia", "inserisci"]);
        p.AddVerb(Verbs.Talk, ["parla", "chiedi", "saluta"]);
        p.AddVerb(Verbs.Give, ["dai", "consegna", "offri"]);
        p.AddVerb(Verbs.Buy, ["compra", "acquista"]);
        p.AddVerb(Verbs.JackIn, ["connetti", "collegati"]);
        p.AddVerb(Verbs.JackOut, ["scollegati", "disconnetti"]);
        p.AddVerb(Verbs.Inventory, ["inventario"]);
        p.AddVerb(Verbs.Help, ["aiuto"]);
        foreach (var w in new[] { "il", "lo", "la", "le", "i", "gli", "un", "una", "a", "al", "alla", "con", "su", "di", "da", "nel", "nella", "in", "verso", "per",
                                   "l", "d", "all", "sull", "nell", "dell", "dall", "sul", "sulla", "sullo", "sui", "sugli", "sulle", "contro" })
            p.StopWords.Add(w);
        foreach (var w in new[] { "su", "a", "al", "alla", "all", "con", "in", "nel", "nella", "nell", "contro", "sul", "sulla", "sullo", "sull", "sui", "sugli", "sulle" })
            p.Prepositions.Add(w);
        return p;
    }
}
