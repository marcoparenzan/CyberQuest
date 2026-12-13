using CyberQuest.Engine.Play;
using CyberQuest.Engine.Scripting;
using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Tests;

public class StoryTests
{
    private static InMemoryStorySource Tiny(string story, params (string Path, string Text)[] more) =>
        new("tiny", new[] { ("story.bas", story) }.Concat(more).ToDictionary(x => x.Item1, x => x.Item2));

    private const string Valid = """
        Story.Title = "Tiny"
        Story.Start = "a"
        Dim r = Story.Room("a")
        r.Title = "A"
        r.Background("scenes/a.png")
        """;

    [Fact]
    public async Task A_minimal_story_loads_and_plays()
    {
        await using var s = await GameSession.StartAsync(Tiny(Valid));
        Assert.Equal("a", s.State.RoomId);
        Assert.Contains("== A ==", s.StartLines.Last());
    }

    [Fact]
    public async Task A_syntax_error_is_located()
    {
        var diags = await StoryRuntime.CheckAsync(Tiny("Story.Title = \"x\"\nDim = 3\n"));
        var d = Assert.Single(diags, x => x.IsError);
        Assert.Equal("story.bas", d.File);
        Assert.Equal(2, d.Line);
    }

    [Fact]
    public async Task A_syntax_error_in_a_room_module_names_that_file()
    {
        var src = Tiny(Valid + "\nImport \"rooms/a\" As a", ("rooms/a.bas", "Dim r = Story.Room(\"a\")\nIf Then\n"));
        var diags = await StoryRuntime.CheckAsync(src);
        Assert.Contains(diags, d => d.IsError && d.File == "rooms/a.bas");
    }

    [Theory]
    [InlineData("Story.Start = \"zzz\"\nDim r = Story.Room(\"a\")\nr.Background(\"x.png\")", "unknown room 'zzz'")]
    [InlineData("Story.Start = \"a\"\nDim r = Story.Room(\"a\")\nr.Exit(\"n\", \"nowhere\")\nr.Background(\"x.png\")", "unknown room 'nowhere'")]
    [InlineData("Story.Start = \"a\"\nDim r = Story.Room(\"a\")\nr.Contains(\"ghost\")\nr.Background(\"x.png\")", "unknown entity 'ghost'")]
    [InlineData("Story.Start = \"a\"\nDim r = Story.Room(\"a\")", "no background")]
    [InlineData("Story.Start = \"a\"", "no rooms")]
    public async Task Broken_references_are_reported(string story, string expected)
    {
        var diags = await StoryRuntime.CheckAsync(Tiny(story));
        Assert.Contains(diags, d => d.IsError && d.Message.Contains(expected, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_missing_story_file_is_reported()
    {
        var diags = await StoryRuntime.CheckAsync(new InMemoryStorySource("empty", new Dictionary<string, string>()));
        Assert.Contains(diags, d => d.Code == "CQ0002");
    }

    [Fact]
    public async Task An_invalid_condition_is_a_script_error_with_a_position()
    {
        var diags = await StoryRuntime.CheckAsync(Tiny(Valid + "\nr.Sprite(\"x.png\", 1, 2, 3).When(\"colour:red\")"));
        Assert.Contains(diags, d => d.IsError && d.Line == 6 && d.Message.Contains("unknown kind"));
    }

    [Fact]
    public async Task The_overlay_source_lets_unsaved_text_win()
    {
        var overlay = new OverlayStorySource(Ep01Tests.Ep01(), new Dictionary<string, string>
        {
            ["rooms/apartment.bas"] = File.ReadAllText(Path.Combine(Ep01Tests.Ep01().Root, "rooms", "apartment.bas"))
                .Replace("Capsule 4411, Neo-Kowloon", "Capsule MODIFIED"),
        });
        await using var s = await GameSession.StartAsync(overlay);
        Assert.Contains("Capsule MODIFIED", s.StartLines.Last());
    }

    [Fact]
    public async Task Hooks_can_end_the_game_move_the_player_and_spawn_items()
    {
        var story = Valid + """

            Dim b = Story.Room("b")
            b.Title = "B"
            b.Background("scenes/b.png")
            Dim gem = Story.Item("gem", "gem", "It sparkles.")
            gem.Icon = "sprites/gem.png"

            Function OnVerb(g, verb, obj, target) As Boolean
                If verb = "use" Then
                    g.Spawn("gem")
                    g.GoTo("b")
                    g.Win("fine")
                    Return True
                End If
                Return False
            End Function
            """;
        await using var s = await GameSession.StartAsync(Tiny(story));
        var t = await s.SubmitAsync("use something");
        Assert.Equal("b", s.State.RoomId);
        Assert.True(t.Ended && t.Won);
        Assert.Contains("fine", t.Lines);
    }

    [Fact]
    public async Task Floor_items_with_an_icon_are_drawn_when_they_have_no_placed_sprite()
    {
        var story = Valid + """

            Dim gem = Story.Item("gem", "gem", "It sparkles.")
            gem.Icon = "sprites/gem.png"
            r.Contains("gem")
            """;
        await using var s = await GameSession.StartAsync(Tiny(story));
        Assert.Contains(s.Scene.Sprites, x => x.Image == "sprites/gem.png");
        await s.SubmitAsync("take the gem");
        Assert.DoesNotContain(s.Scene.Sprites, x => x.Image == "sprites/gem.png");
    }

    [Fact]
    public void Conditions_parse_and_reject_nonsense()
    {
        Assert.Equal(new Condition("item", "deck", false), Condition.Parse("item:deck"));
        Assert.Equal(new Condition("flag", "x", true), Condition.Parse(" ! flag:x "));
        Assert.Throws<ArgumentException>(() => Condition.Parse("deck"));
        Assert.Throws<ArgumentException>(() => Condition.Parse("colour:red"));
    }

    [Fact]
    public void The_script_surface_describes_the_real_api()
    {
        var members = ScriptSurface.Members();
        Assert.Contains(members, m => m.Owner == "Game" && m.Name == "Say" && m.Kind == "method");
        Assert.Contains(members, m => m.Owner == "Game" && m.Name == "Room" && m.Kind == "property");
        Assert.Contains(members, m => m.Owner == "Story" && m.Name == "Room" && m.Signature.Contains("id As String"));
        Assert.Contains(members, m => m.Owner == "Room" && m.Name == "ItemSprite");
        Assert.Contains(ScriptSurface.Hooks, h => h.Name == "OnVerb");
    }
}
