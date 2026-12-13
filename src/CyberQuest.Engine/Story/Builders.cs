namespace CyberQuest.Engine.Story;

// The classes below are the *scripting surface* of the engine: QBSharp reaches public instance members by
// reflection, so names are PascalCase, arguments are String/Double and every builder method returns the builder
// to allow chaining:  Story.Room("street").Exit("est", "club").Background("scenes/street.png")

/// <summary>Global <c>Story</c> object of a story script.</summary>
public sealed class StoryBuilder(StoryDefinition definition)
{
    public string Title { get => definition.Title; set => definition.Title = value; }
    public string Intro { get => definition.Intro; set => definition.Intro = value; }
    public string Start { get => definition.StartRoom; set => definition.StartRoom = value; }
    public string PlayerSprite { get => definition.PlayerSprite; set => definition.PlayerSprite = value; }

    /// <summary>Declares (or reopens) a room.</summary>
    public RoomBuilder Room(string id)
    {
        Ids.Check(id, "room");
        if (!definition.Rooms.TryGetValue(id, out var room)) definition.Rooms[id] = room = new RoomDefinition(id);
        return new RoomBuilder(room);
    }

    /// <summary>Declares an item (takeable by default).</summary>
    public EntityBuilder Item(string id, string name, string description) => Entity(id, EntityKind.Item, name, description);

    /// <summary>Declares a non-player character (never takeable).</summary>
    public EntityBuilder Npc(string id, string name, string description) => Entity(id, EntityKind.Npc, name, description);

    private EntityBuilder Entity(string id, EntityKind kind, string name, string description)
    {
        Ids.Check(id, kind.ToString().ToLowerInvariant());
        var e = new EntityDefinition(id, kind) { Name = name, Description = description };
        definition.Entities[id] = e;
        return new EntityBuilder(e);
    }
}

public sealed class EntityBuilder(EntityDefinition entity)
{
    public string Name { get => entity.Name; set => entity.Name = value; }
    public string Description { get => entity.Description; set => entity.Description = value; }
    public bool Takeable { get => entity.Takeable; set => entity.Takeable = value; }
    public string Icon { get => entity.Icon ?? ""; set => entity.Icon = string.IsNullOrWhiteSpace(value) ? null : value; }

    /// <summary>Adds words the player can use to refer to this entity (comma separated: "deck, computer, console").</summary>
    public EntityBuilder Aliases(string words)
    {
        foreach (var w in words.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (!entity.Aliases.Contains(w, StringComparer.OrdinalIgnoreCase)) entity.Aliases.Add(w);
        return this;
    }

    /// <summary>Makes the entity scenery: visible and describable but not takeable.</summary>
    public EntityBuilder Fixed() { entity.Takeable = false; return this; }
}

public sealed class RoomBuilder(RoomDefinition room)
{
    public string Title { get => room.Title; set => room.Title = value; }
    public string Description { get => room.Description; set => room.Description = value; }

    public RoomBuilder Exit(string direction, string roomId) { room.Exits[direction] = roomId; return this; }

    /// <summary>Places an entity in the room at the start of the game.</summary>
    public RoomBuilder Contains(string entityId) { room.Contents.Add(entityId); return this; }

    /// <summary>Adds a background image; with several, the last whose conditions hold is drawn.</summary>
    public LayerBuilder Background(string image) => Add(room.Backgrounds, new LayerDefinition { Image = image, X = 50, Y = 100, Height = 100 });

    /// <summary>Adds a sprite: x = centre %, y = base %, h = height % of the scene.</summary>
    public LayerBuilder Sprite(string image, double x, double y, double h) => Add(room.Sprites, new LayerDefinition { Image = image, X = x, Y = y, Height = h });

    /// <summary>Sprite that depicts an item while the item lies in this room.</summary>
    public LayerBuilder ItemSprite(string itemId, string image, double x, double y, double h)
    {
        var l = Sprite(image, x, y, h);
        l.Definition.ItemId = itemId;
        return l.When("item:" + itemId);
    }

    /// <summary>Sprite that depicts a character while the character is in this room.</summary>
    public LayerBuilder NpcSprite(string npcId, string image, double x, double y, double h) => ItemSprite(npcId, image, x, y, h);

    public EffectBuilder Effect(string name)
    {
        var e = new EffectDefinition(name);
        room.Effects.Add(e);
        return new EffectBuilder(e);
    }

    /// <summary>Where the player sprite stands in this room (x centre %, y base %, h height %).</summary>
    public RoomBuilder Player(double x, double y, double h) { room.Player = new PlayerPlacement(x, y, h); return this; }

    private static LayerBuilder Add(List<LayerDefinition> list, LayerDefinition l) { list.Add(l); return new LayerBuilder(l); }
}

public sealed class LayerBuilder(LayerDefinition layer)
{
    internal LayerDefinition Definition => layer;

    /// <summary>Adds a visibility condition (all must hold): "item:deck", "has:chip", "flag:ice_broken", "!flag:x".</summary>
    public LayerBuilder When(string condition) { layer.Conditions.Add(Condition.Parse(condition)); return this; }
    public LayerBuilder Alpha(double alpha) { layer.Alpha = alpha; return this; }
    /// <summary>Gentle vertical oscillation, in scene pixels.</summary>
    public LayerBuilder Bob(double amount) { layer.Bob = amount; return this; }
    public LayerBuilder Flip() { layer.Flip = true; return this; }
}

public sealed class EffectBuilder(EffectDefinition effect)
{
    public EffectBuilder Set(string parameter, double value) { effect.Parameters[parameter] = value; return this; }
    public EffectBuilder Color(string cssColor) { effect.Color = cssColor; return this; }
    public EffectBuilder Region(double x, double y, double w, double h) { effect.Region = [x, y, w, h]; return this; }
    public EffectBuilder When(string condition) { effect.Conditions.Add(Condition.Parse(condition)); return this; }
}

internal static class Ids
{
    public static void Check(string id, string what)
    {
        if (string.IsNullOrWhiteSpace(id) || !(char.IsLetter(id[0]) || id[0] == '_') || id.Any(c => !(char.IsLetterOrDigit(c) || c == '_')))
            throw new ArgumentException($"Invalid {what} id '{id}': use letters, digits and underscore (it is also the script alias).");
    }
}

/// <summary>
/// Global <c>Lang</c> object of a language file (<c>lang/it.bas</c>): the translations and the vocabulary of one
/// language. The logic of a story stays English; this file only holds what the player reads and types.
/// </summary>
public sealed class LangBuilder(Localization.LanguagePack pack)
{
    /// <summary>The language code of the file being loaded.</summary>
    public string Code => pack.Code;

    /// <summary>Translates an English source text. <c>{0}</c>, <c>{1}</c> placeholders must be kept in the translation.</summary>
    public LangBuilder Add(string english, string translation) { pack.Texts[english] = translation; return this; }

    /// <summary>Adds words the local parser understands for a verb (<c>take</c>, <c>go</c>...), comma separated.</summary>
    public LangBuilder Verb(string verb, string words)
    {
        pack.AddVerb(verb, words.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return this;
    }

    /// <summary>Adds words that designate an entity in this language (the id is always English).</summary>
    public LangBuilder Aliases(string entityId, string words)
    {
        pack.AddAliases(entityId, words.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return this;
    }

    /// <summary>Adds filler words the local parser ignores ("the", "a"...).</summary>
    public LangBuilder Stop(string words)
    {
        foreach (var w in words.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) pack.StopWords.Add(w);
        return this;
    }

    /// <summary>Adds words that introduce a second noun ("use X <i>on</i> Y").</summary>
    public LangBuilder Preposition(string words)
    {
        foreach (var w in words.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) pack.Prepositions.Add(w);
        return this;
    }
}
