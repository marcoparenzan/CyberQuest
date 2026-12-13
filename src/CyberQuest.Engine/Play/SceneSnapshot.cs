using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Play;

/// <summary>What the renderer must draw right now. Image paths are relative to the story assets.</summary>
public sealed record SceneSnapshot(
    string Room,
    string Title,
    string? Background,
    IReadOnlyList<SpriteSnapshot> Sprites,
    PlayerSnapshot? Player,
    IReadOnlyList<EffectSnapshot> Effects);

public sealed record SpriteSnapshot(string Image, double X, double Y, double Height, double Alpha, double Bob, bool Flip);
public sealed record PlayerSnapshot(string Image, double X, double Y, double Height);
public sealed record EffectSnapshot(string Name, IReadOnlyDictionary<string, double> Parameters, string? Color, double[]? Region);

public static class SceneComposer
{
    private const double FloorRowX = 30, FloorRowStep = 6, FloorRowY = 96, FloorIconHeight = 7;

    public static SceneSnapshot Compose(StoryDefinition story, GameState state, string? roomId = null)
    {
        var room = story.Rooms[roomId ?? state.RoomId];
        var here = state.ContentsOf(room.Id);

        var background = room.Backgrounds.LastOrDefault(l => Holds(l.Conditions, room.Id, state))?.Image;

        var sprites = new List<SpriteSnapshot>();
        foreach (var l in room.Sprites.Where(l => Holds(l.Conditions, room.Id, state)))
            sprites.Add(new(l.Image, l.X, l.Y, l.Height, l.Alpha, l.Bob, l.Flip));

        // Items lying in the room that have an icon but no placed sprite go in a row on the floor.
        var placed = room.Sprites.Where(l => l.ItemId is not null).Select(l => l.ItemId!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var n = 0;
        foreach (var id in here)
        {
            if (placed.Contains(id) || !story.Entities.TryGetValue(id, out var e) || e.Icon is null) continue;
            sprites.Add(new(e.Icon, FloorRowX + n++ * FloorRowStep, FloorRowY, FloorIconHeight, 1, 0, false));
        }

        PlayerSnapshot? player = string.IsNullOrWhiteSpace(story.PlayerSprite)
            ? null : new(story.PlayerSprite, room.Player.X, room.Player.Y, room.Player.Height);

        var effects = room.Effects.Where(e => Holds(e.Conditions, room.Id, state))
            .Select(e => new EffectSnapshot(e.Name, e.Parameters, e.Color, e.Region)).ToList();

        return new(room.Id, room.Title, background, sprites, player, effects);
    }

    public static bool Holds(IEnumerable<Condition> conditions, string roomId, GameState state) =>
        conditions.All(c => Evaluate(c, roomId, state));

    private static bool Evaluate(Condition c, string roomId, GameState state)
    {
        var value = c.Kind switch
        {
            "item" => state.ContentsOf(roomId).Contains(c.Argument, StringComparer.OrdinalIgnoreCase),
            "has" => state.Has(c.Argument),
            "flag" => state.Flags.Contains(c.Argument),
            _ => false
        };
        return value != c.Negated;
    }
}
