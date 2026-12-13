using RalfAI.Decisions;
using CyberQuest.Engine.Parsing;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Scripting;
using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Tests;

/// <summary>Logic is English; the player's language only changes the texts and the words the parser understands.</summary>
public class LocalizationTests
{
    private const string Base = """
        Story.Title = "Tiny"
        Story.Intro = "Welcome."
        Story.Start = "a"
        Dim r = Story.Room("a")
        r.Title = "The Hall"
        r.Description = "A big hall."
        r.Background("scenes/a.png")
        r.Exit("east", "a")
        Dim key = Story.Item("key", "key", "A rusty key.")
        key.Aliases("key, latchkey")
        r.Contains("key")

        Function OnVerb(g, verb, obj, target) As Boolean
            If verb = "use" And obj = "key" Then
                g.Say("You found {0} credits.", 500)
                g.Say("Plain { braces } stay as they are.")
                Return True
            End If
            Return False
        End Function
        """;

    private const string Italian = """
        Lang.Add("The Hall", "La Sala")
        Lang.Add("A big hall.", "Una grande sala.")
        Lang.Add("Welcome.", "Benvenuto.")
        Lang.Add("key", "chiave")
        Lang.Add("A rusty key.", "Una chiave arrugginita.")
        Lang.Add("You found {0} credits.", "Hai trovato {0} crediti.")
        Lang.Aliases("key", "chiavetta")
        """;

    private static InMemoryStorySource Story(params (string, string)[] extra) =>
        new("t", new[] { ("story.bas", Base) }.Concat(extra).ToDictionary(x => x.Item1, x => x.Item2));

    [Fact]
    public async Task English_is_the_default_and_placeholders_are_filled()
    {
        await using var s = await GameSession.StartAsync(Story());
        Assert.Equal("en", s.Language);
        Assert.Equal("Welcome.", s.StartLines[0]);
        var t = await s.SubmitAsync("use the key");
        Assert.Equal(["You found 500 credits.", "Plain { braces } stay as they are."], t.Lines);
    }

    [Fact]
    public async Task A_language_file_translates_titles_names_and_dialogue_without_touching_the_logic()
    {
        await using var s = await GameSession.StartAsync(Story(("lang/it.bas", Italian)), null, new GameStartOptions { Language = "it" });
        Assert.Equal("Benvenuto.", s.StartLines[0]);
        Assert.Contains("== La Sala ==", s.StartLines[1]);
        Assert.Contains("Qui vedi: chiave.", s.StartLines[1]);
        Assert.Contains("Uscite: est.", s.StartLines[1]);

        // the player types Italian words (the translated name and the extra alias); the hook still sees the English id
        var t = await s.SubmitAsync("usa la chiavetta");
        Assert.Equal("Hai trovato 500 crediti.", t.Lines[0]);
        Assert.Equal("Plain { braces } stay as they are.", t.Lines[1]);      // no translation: the source text is shown...
        Assert.Contains("Plain { braces } stay as they are.", s.Loc.Missing);  // ...and reported
    }

    [Fact]
    public async Task Missing_translations_are_warned_about_by_the_check()
    {
        var diags = await StoryRuntime.CheckAsync(Story(("lang/it.bas", "Lang.Add(\"The Hall\", \"La Sala\")")));
        Assert.DoesNotContain(diags, d => d.IsError);
        Assert.Contains(diags, d => d.Code == "CQ0100" && d.File == "lang/it.bas" && d.Message.Contains("A big hall."));
        Assert.Contains(diags, d => d.Code == "CQ0100" && d.Message.Contains("Welcome."));
    }

    [Fact]
    public async Task A_broken_language_file_is_an_error_in_that_file()
    {
        var syntax = await StoryRuntime.CheckAsync(Story(("lang/it.bas", "Lang.Add(\"x\"")));
        Assert.Contains(syntax, d => d.IsError && d.File == "lang/it.bas");

        var runtime = await StoryRuntime.CheckAsync(Story(("lang/it.bas", "Lang.Verb(\"dance\", \"balla\")")));
        Assert.Contains(runtime, d => d.IsError && d.Message.Contains("Unknown verb"));
    }

    [Fact]
    public async Task A_language_without_a_file_falls_back_to_english_texts()
    {
        await using var s = await GameSession.StartAsync(Story(), null, new GameStartOptions { Language = "fr" });
        Assert.Equal("fr", s.Language);
        Assert.Equal("Welcome.", s.StartLines[0]);
        Assert.Contains("fr", StoryRuntime.AvailableLanguages(Story(("lang/fr.bas", "' empty"))));
    }

    [Fact]
    public async Task A_story_can_add_verb_synonyms_for_its_language()
    {
        var lang = Italian + "\nLang.Verb(\"take\", \"pigliare, arraffa\")";
        await using var s = await GameSession.StartAsync(Story(("lang/it.bas", lang)), null, new GameStartOptions { Language = "it" });
        var cmd = await new LocalParser().ParseAsync("arraffa la chiave", s);
        Assert.Equal(new ParsedCommand("take", "chiave", null, null, "local"), cmd);
        var t = await s.ExecuteAsync(cmd);
        Assert.Contains("Prendi: chiave.", t.Lines);
    }

    [Fact]
    public async Task Engine_messages_are_italian_out_of_the_box()
    {
        await using var s = await GameSession.StartAsync(Ep01Tests.Ep01(), null, new GameStartOptions { Language = "it", ShowIntro = false });
        Assert.Contains("Non vedi nulla del genere.", (await s.SubmitAsync("prendi il martello")).Lines);
        Assert.Contains("Non porti nulla con te.", (await s.SubmitAsync("inventario")).Lines);
        Assert.Contains("Non capisco", string.Join(" ", (await s.SubmitAsync("balla il tango")).Lines));
    }

    private sealed class Capture : IDecisionClient
    {
        public DecisionRequest? Last { get; private set; }
        public Task<DecisionResult> DecideAsync(DecisionRequest request, CancellationToken ct = default)
        {
            Last = request;
            var a = request.Questions.Keys.ToDictionary(q => q, q => new DecisionAnswer(DecisionQuestionType.Choice, q == "verb" ? "look" : "none", 0.9, null, null, new Dictionary<string, double>()));
            return Task.FromResult(new DecisionResult("fake", a, 1, 1));
        }
    }

    [Fact]
    public async Task The_decision_model_gets_english_logic_plus_the_players_words()
    {
        var client = new Capture();
        await using var s = await GameSession.StartAsync(Ep01Tests.Ep01(), null, new GameStartOptions { Language = "it", ShowIntro = false });
        await new DecisionParser(client).ParseAsync("guarda la giacca", s);

        var q = client.Last!.Questions;
        Assert.Contains("take, pick up or grab an object", q["verb"].Criteria!["take"]);      // logic stays English
        Assert.Contains("the language 'it'", q["verb"].Instructions);
        var deck = q["object"].Criteria!["deck"];
        Assert.Contains("A worn Ono-Sendai", deck);                                             // English description...
        Assert.Contains("Un Ono-Sendai Cyberspace 7 consumato", deck);                         // ...and what the player reads
        Assert.Equal("east", q["direction"].Criteria!.Keys.First());                            // ids/directions remain English
    }
}
