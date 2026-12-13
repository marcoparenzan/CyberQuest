namespace CyberQuest.Engine.Story;

/// <summary>Kind of a thing that can exist in a room or in the inventory.</summary>
public enum EntityKind { Item, Npc }

/// <summary>An item, a piece of scenery or a character, as declared by the story script.</summary>
public sealed class EntityDefinition(string id, EntityKind kind)
{
    public string Id { get; } = id;
    public EntityKind Kind { get; } = kind;
    public string Name { get; set; } = id;
    public string Description { get; set; } = "";
    public bool Takeable { get; set; } = kind == EntityKind.Item;
    /// <summary>Image (relative to the story assets) drawn when the item lies on the floor and has no placed sprite.</summary>
    public string? Icon { get; set; }
    public List<string> Aliases { get; } = [];

    /// <summary>All the words that designate this entity: id, name and aliases.</summary>
    public IEnumerable<string> Words => new[] { Id, Name }.Concat(Aliases);
}

/// <summary>A visibility condition: <c>item:x</c> (x is in the current room), <c>has:x</c> (in the inventory), <c>flag:x</c>; prefix <c>!</c> negates.</summary>
public readonly record struct Condition(string Kind, string Argument, bool Negated)
{
    public static Condition Parse(string text)
    {
        var t = text.Trim();
        var neg = t.StartsWith('!');
        if (neg) t = t[1..].TrimStart();
        var i = t.IndexOf(':');
        if (i <= 0 || i == t.Length - 1)
            throw new ArgumentException($"Invalid condition '{text}': expected item:<id>, has:<id> or flag:<name>, optionally prefixed by '!'.");
        var kind = t[..i].Trim().ToLowerInvariant();
        if (kind is not ("item" or "has" or "flag"))
            throw new ArgumentException($"Invalid condition '{text}': unknown kind '{kind}' (use item, has or flag).");
        return new(kind, t[(i + 1)..].Trim(), neg);
    }

    public override string ToString() => $"{(Negated ? "!" : "")}{Kind}:{Argument}";
}

/// <summary>An image layer of a scene: a background variant or a sprite.</summary>
public sealed class LayerDefinition
{
    public required string Image { get; init; }
    public double X { get; set; } = 50;
    public double Y { get; set; } = 100;
    public double Height { get; set; } = 100;
    public double Alpha { get; set; } = 1;
    public double Bob { get; set; }
    public bool Flip { get; set; }
    /// <summary>When set, the sprite is the visual of this item (it is hidden from the floor-icon row).</summary>
    public string? ItemId { get; set; }
    public List<Condition> Conditions { get; } = [];
}

/// <summary>A procedural effect drawn over the scene by the renderer (rain, pulse...).</summary>
public sealed class EffectDefinition(string name)
{
    public string Name { get; } = name;
    public Dictionary<string, double> Parameters { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? Color { get; set; }
    /// <summary>Optional region in scene percentages: x, y, width, height.</summary>
    public double[]? Region { get; set; }
    public List<Condition> Conditions { get; } = [];
}

public sealed record PlayerPlacement(double X, double Y, double Height);

public sealed class RoomDefinition(string id)
{
    public string Id { get; } = id;
    public string Title { get; set; } = id;
    public string Description { get; set; } = "";
    /// <summary>Direction word -> room id.</summary>
    public Dictionary<string, string> Exits { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Entities present when the game starts.</summary>
    public List<string> Contents { get; } = [];
    public List<LayerDefinition> Backgrounds { get; } = [];
    public List<LayerDefinition> Sprites { get; } = [];
    public List<EffectDefinition> Effects { get; } = [];
    public PlayerPlacement Player { get; set; } = new(50, 94, 36);
}

public sealed class StoryDefinition
{
    public string Title { get; set; } = "Untitled story";
    public string Intro { get; set; } = "";
    public string StartRoom { get; set; } = "";
    public string PlayerSprite { get; set; } = "";
    public Dictionary<string, RoomDefinition> Rooms { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, EntityDefinition> Entities { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Checks references between rooms and entities; returns the problems found (empty when consistent).</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (Rooms.Count == 0) problems.Add("The story declares no rooms.");
        if (string.IsNullOrWhiteSpace(StartRoom)) problems.Add("Story.Start is not set.");
        else if (!Rooms.ContainsKey(StartRoom)) problems.Add($"Story.Start refers to unknown room '{StartRoom}'.");
        foreach (var room in Rooms.Values)
        {
            foreach (var (dir, target) in room.Exits)
                if (!Rooms.ContainsKey(target)) problems.Add($"Room '{room.Id}': exit '{dir}' leads to unknown room '{target}'.");
            foreach (var e in room.Contents)
                if (!Entities.ContainsKey(e)) problems.Add($"Room '{room.Id}': contains unknown entity '{e}'.");
            foreach (var l in room.Sprites.Concat(room.Backgrounds))
                if (l.ItemId is { } id && !Entities.ContainsKey(id)) problems.Add($"Room '{room.Id}': sprite '{l.Image}' refers to unknown entity '{id}'.");
            if (room.Backgrounds.Count == 0) problems.Add($"Room '{room.Id}': no background declared.");
        }
        return problems;
    }
}
