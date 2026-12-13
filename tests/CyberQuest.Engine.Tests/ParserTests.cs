using RalfAI.Decisions;
using CyberQuest.Engine.Parsing;
using CyberQuest.Engine.Play;

namespace CyberQuest.Engine.Tests;

public class ParserTests
{
    /// <summary>A decision client that answers with canned choices and remembers the request.</summary>
    private sealed class FakeClient(Dictionary<string, (string Choice, double Confidence)> answers) : IDecisionClient
    {
        public DecisionRequest? Last { get; private set; }

        public Task<DecisionResult> DecideAsync(DecisionRequest request, CancellationToken ct = default)
        {
            Last = request;
            var result = request.Questions.Keys.ToDictionary(
                q => q,
                q => answers.TryGetValue(q, out var a)
                    ? new DecisionAnswer(DecisionQuestionType.Choice, a.Choice, a.Confidence, null, null, new Dictionary<string, double>())
                    : new DecisionAnswer(DecisionQuestionType.Choice, "none", 0.9, null, null, new Dictionary<string, double>()));
            return Task.FromResult(new DecisionResult("fake", result, 1, 1));
        }
    }

    private static async Task<GameSession> Apartment() => await GameSession.StartAsync(Ep01Tests.Ep01(), null, new GameStartOptions { ShowIntro = false });

    [Fact]
    public async Task Decision_parser_maps_the_answers_to_a_command()
    {
        await using var s = await Apartment();
        var client = new FakeClient(new() { ["verb"] = ("take", 0.99), ["object"] = ("deck", 0.97) });
        var cmd = await new DecisionParser(client).ParseAsync("grab the computer from the table", s);
        Assert.Equal(new ParsedCommand("take", "deck", null, null, "Microsoft-Decision-1"), cmd);
    }

    [Fact]
    public async Task Decision_request_offers_only_what_exists_here()
    {
        await using var s = await Apartment();
        var client = new FakeClient(new() { ["verb"] = ("look", 0.99) });
        await new DecisionParser(client).ParseAsync("look around", s);

        var q = client.Last!.Questions;
        Assert.Equal(["verb", "object", "target", "direction"], q.Keys);
        var objects = q["object"].Criteria!.Keys;
        Assert.Contains("deck", objects);
        Assert.Contains("jacket", objects);
        Assert.DoesNotContain("rattler", objects);       // not in this room
        Assert.DoesNotContain("icebreaker", objects);    // nobody has it
        Assert.Equal(["east", "none"], q["direction"].Criteria!.Keys.Order());
    }

    [Fact]
    public async Task Decision_parser_ignores_entities_that_are_not_here_and_maps_talk_and_go()
    {
        await using var s = await Apartment();
        var go = await new DecisionParser(new FakeClient(new() { ["verb"] = ("go", 0.9), ["direction"] = ("east", 0.9) })).ParseAsync("leave", s);
        Assert.Equal("go", go.Verb);
        Assert.Equal("east", go.Object);

        var talk = await new DecisionParser(new FakeClient(new() { ["verb"] = ("talk", 0.9), ["object"] = ("ghost", 0.9) })).ParseAsync("talk", s);
        Assert.Equal("talk", talk.Verb);
        Assert.Null(talk.Object);
        Assert.Null(talk.Target);      // "ghost" does not exist here: dropped
    }

    [Fact]
    public async Task A_unsure_decision_falls_back_to_the_local_parser()
    {
        await using var s = await Apartment();
        var unsure = new DecisionParser(new FakeClient(new() { ["verb"] = ("take", 0.2) }));
        var cmd = await new FallbackParser(unsure, new LocalParser()).ParseAsync("take the deck", s);
        Assert.Equal("local", cmd.Source);
        Assert.Equal("take", cmd.Verb);
    }

    [Fact]
    public async Task Without_a_decision_parser_the_local_one_is_used()
    {
        await using var s = await Apartment();
        var cmd = await new FallbackParser(null, new LocalParser()).ParseAsync("look", s);
        Assert.Equal(new ParsedCommand("look", null, null, null, "local"), cmd);
    }

    [Theory]
    [InlineData("look", "look", null, null)]
    [InlineData("go to the east", "go", "east", null)]
    [InlineData("n", "go", "n", null)]
    [InlineData("take the deck", "take", "deck", null)]
    [InlineData("give the chip to mira", "give", "chip", "mira")]
    [InlineData("use the icebreaker on the ICE", "use", "icebreaker", "ice")]
    [InlineData("talk to rattler", "talk", null, "rattler")]
    [InlineData("enter the net", "jack_in", null, null)]
    [InlineData("jack out", "jack_out", null, null)]
    [InlineData("inventory", "inventory", null, null)]
    public async Task Local_parser_understands_the_basic_phrases(string input, string verb, string? obj, string? target)
    {
        await using var s = await Apartment();
        var cmd = await new LocalParser().ParseAsync(input, s);
        Assert.Equal(verb, cmd.Verb);
        Assert.Equal(obj, cmd.Object);
        Assert.Equal(target, cmd.Target);
    }

    [Fact]
    public async Task Gibberish_is_unknown_with_a_reply()
    {
        await using var s = await Apartment();
        var cmd = await new LocalParser().ParseAsync("dance the tango", s);
        Assert.Equal("unknown", cmd.Verb);
        Assert.NotNull(cmd.Reply);
    }
}
