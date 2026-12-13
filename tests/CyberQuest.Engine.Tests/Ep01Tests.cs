using CyberQuest.Engine.Parsing;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Scripting;
using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Tests;

/// <summary>Plays the real first episode (stories/ep01-ghost-in-the-grid) end to end.</summary>
public class Ep01Tests
{
    internal static DirectoryStorySource Ep01()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "stories"))) dir = Path.GetDirectoryName(dir);
        return new DirectoryStorySource(Path.Combine(dir ?? throw new DirectoryNotFoundException("stories/ not found"), "stories", "ep01-ghost-in-the-grid"));
    }

    private static async Task<(GameSession S, List<string> Log)> Start(string language = "en")
    {
        var s = await GameSession.StartAsync(Ep01(), null, new GameStartOptions { Language = language });
        return (s, [.. s.StartLines]);
    }

    internal static async Task<string> Say(GameSession s, string text)
    {
        var r = await s.SubmitAsync(text);
        return string.Join("\n", r.Lines);
    }

    [Fact]
    public async Task Story_and_its_translations_are_clean()
    {
        // no errors, and no warnings either: every text declared by the story is translated in lang/it.bas
        var problems = await StoryRuntime.CheckAsync(Ep01());
        Assert.Empty(problems);
    }

    [Fact]
    public async Task Definition_is_built_by_the_script()
    {
        await using var rt = await StoryRuntime.LoadAsync(Ep01());
        Assert.Equal("Ghost in the Grid", rt.Definition.Title);
        Assert.Equal(["apartment", "street", "club", "net"], rt.Definition.Rooms.Keys);
        Assert.True(rt.HasRoomHook("street", StoryRuntime.OnVerb));
        Assert.True(rt.HasRoomHook("net", StoryRuntime.OnDescribe));
        Assert.True(rt.HasStoryHook(StoryRuntime.OnVerb));
        Assert.False(rt.HasRoomHook("apartment", StoryRuntime.OnEnter));
    }

    [Fact]
    public async Task Start_describes_the_first_room()
    {
        var (s, log) = await Start();
        await using var _ = s;
        Assert.Contains("YEAR 2087", log[0]);
        Assert.Contains("Capsule 4411", log[1]);
        Assert.Contains("cyberdeck", log[1]);
        Assert.Contains("Exits: east.", log[1]);
        Assert.Equal("apartment", s.State.RoomId);
    }

    [Fact]
    public async Task Full_walkthrough_wins()
    {
        var (s, _) = await Start();
        await using var _ = s;

        Assert.Contains("two credit chips", await Say(s, "examine the jacket"));
        Assert.Contains("Taken: cyberdeck", await Say(s, "take the deck"));
        Assert.Contains("Taken: credit chip", await Say(s, "take the chip"));
        Assert.Contains("Taken: credit chip (spare)", await Say(s, "take chip2"));
        Assert.Contains("Neon Alley", await Say(s, "go east"));
        Assert.Contains("Mantis", await Say(s, "talk to rattler"));
        Assert.Contains("You get: icebreaker", await Say(s, "buy icebreaker"));
        Assert.Contains("Chrome Lotus", await Say(s, "go east"));
        Assert.Contains("credit chip", await Say(s, "talk to mira"));
        Assert.Contains("data shard", await Say(s, "give the chip to mira"));
        Assert.Contains("Neon Alley", await Say(s, "go west"));
        Assert.Contains("Cyberspace", await Say(s, "enter the net"));
        Assert.Contains("ICE", await Say(s, "look"));

        Assert.Contains("get past the ICE", await Say(s, "use the shard on the core"));
        Assert.Contains("disintegrates", await Say(s, "use the icebreaker on the ICE"));
        Assert.Contains("ice_broken", s.State.Flags);
        Assert.Equal("scenes/net_open.png", s.Scene.Background);

        var end = await Say(s, "use the shard on the core");
        Assert.Contains("YOU WIN", end);
        Assert.True(s.State.Won);
        Assert.Contains("over", await Say(s, "look"));
    }

    [Fact]
    public async Task Jack_out_returns_to_the_previous_room()
    {
        var (s, _) = await Start();
        await using var _ = s;
        await Say(s, "take the deck");
        Assert.Contains("Cyberspace", await Say(s, "enter the net"));
        Assert.Contains("Capsule", await Say(s, "jack out"));
        Assert.Equal("apartment", s.State.RoomId);

        // "go" / "leave" in the net is also a disconnection
        await Say(s, "enter the net");
        Assert.Contains("Capsule", await Say(s, "go west"));
    }

    [Fact]
    public async Task Verbs_without_the_right_items_are_refused()
    {
        var (s, _) = await Start();
        await using var _ = s;
        Assert.Contains("cyberdeck", await Say(s, "enter the net"));
        Assert.Contains("You can't take", await Say(s, "take the window"));
        Assert.Contains("don't see", await Say(s, "take the hammer"));
        Assert.Contains("can't go that way", await Say(s, "go west"));
    }

    [Fact]
    public async Task Scene_follows_the_state()
    {
        var (s, _) = await Start();
        await using var _ = s;

        var scene = s.Scene;
        Assert.Equal("scenes/apartment.png", scene.Background);
        Assert.Contains(scene.Sprites, x => x.Image == "sprites/deck.png");
        Assert.DoesNotContain(scene.Sprites, x => x.Image == "sprites/chip.png");
        Assert.Equal("sprites/kai.png", scene.Player?.Image);

        await Say(s, "take the deck");
        Assert.DoesNotContain(s.Scene.Sprites, x => x.Image == "sprites/deck.png");

        await Say(s, "examine the jacket");
        Assert.Equal(2, s.Scene.Sprites.Count(x => x.Image == "sprites/chip.png"));
    }

    [Fact]
    public async Task Play_a_single_room_with_a_prepared_inventory()
    {
        var opts = new GameStartOptions { Room = "net", Inventory = ["deck", "icebreaker", "shard"], ShowIntro = false };
        await using var s = await GameSession.StartAsync(Ep01(), null, opts);
        Assert.Equal("net", s.State.RoomId);
        Assert.DoesNotContain("YEAR 2087", string.Join("\n", s.StartLines));
        await Say(s, "use the icebreaker on the ICE");
        Assert.Contains("YOU WIN", await Say(s, "use the shard on the core"));
    }

    // ---- the same story in Italian: the logic is identical, only texts and words change ----

    [Fact]
    public async Task Italian_start_is_translated()
    {
        var (s, log) = await Start("it");
        await using var _ = s;
        Assert.Equal("it", s.Language);
        Assert.Contains("ANNO 2087", log[0]);
        Assert.Contains("Capsula 4411", log[1]);
        Assert.Contains("Qui vedi: cyberdeck.", log[1]);
        Assert.Contains("Uscite: est.", log[1]);
    }

    [Fact]
    public async Task Italian_walkthrough_wins_with_italian_sentences_and_no_missing_translation()
    {
        var (s, _) = await Start("it");
        await using var _ = s;

        Assert.Contains("due credit chip", await Say(s, "esamina la giacca"));
        Assert.Contains("Prendi: cyberdeck", await Say(s, "prendi il deck"));
        Assert.Contains("Prendi: credit chip", await Say(s, "prendi la chip"));
        Assert.Contains("Prendi: credit chip (riserva)", await Say(s, "prendi chip2"));
        Assert.Contains("Vicolo Neon", await Say(s, "vai a est"));
        Assert.Contains("Mantis", await Say(s, "parla con il venditore"));
        Assert.Contains("Ottieni: icebreaker", await Say(s, "compra icebreaker"));
        Assert.Contains("Chrome Lotus", await Say(s, "vai a est"));
        Assert.Contains("credit chip", await Say(s, "parla con la barista"));
        Assert.Contains("data shard", await Say(s, "dai i soldi alla barista"));
        Assert.Contains("Vicolo Neon", await Say(s, "vai a ovest"));
        Assert.Contains("Cyberspazio", await Say(s, "entra nella rete"));
        Assert.Contains("Prima devi superare", await Say(s, "usa la scheggia sul nucleo"));
        Assert.Contains("si disintegra", await Say(s, "usa l'icebreaker sull'ICE"));
        Assert.Contains("HAI VINTO", await Say(s, "usa la scheggia sul nucleo"));

        Assert.Empty(s.Loc.Missing);     // every text the player saw had a translation
    }

    [Fact]
    public async Task English_session_never_reports_missing_translations()
    {
        var (s, _) = await Start();
        await using var _ = s;
        await Say(s, "take the deck");
        Assert.Empty(s.Loc.Missing);
    }

    [Fact]
    public void Languages_of_the_story_are_listed()
    {
        var langs = StoryRuntime.AvailableLanguages(Ep01());
        Assert.Contains("en", langs);
        Assert.Contains("it", langs);
    }
}
