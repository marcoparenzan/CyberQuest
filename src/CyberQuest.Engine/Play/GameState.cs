namespace CyberQuest.Engine.Play;

/// <summary>Everything that changes while playing. Plain data: serialisable and cheap to clone.</summary>
public sealed class GameState
{
    public string RoomId { get; set; } = "";
    public string PreviousRoomId { get; set; } = "";
    public List<string> Inventory { get; } = [];
    public Dictionary<string, List<string>> RoomContents { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
    public int Moves { get; set; }
    public bool Ended { get; set; }
    public bool Won { get; set; }

    public List<string> ContentsOf(string room) =>
        RoomContents.TryGetValue(room, out var l) ? l : RoomContents[room] = [];

    /// <summary>Removes an entity from wherever it is (inventory or any room).</summary>
    public void Detach(string id)
    {
        Inventory.RemoveAll(i => i.Equals(id, StringComparison.OrdinalIgnoreCase));
        foreach (var l in RoomContents.Values) l.RemoveAll(i => i.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    public bool Has(string id) => Inventory.Contains(id, StringComparer.OrdinalIgnoreCase);
    public bool InRoom(string id) => ContentsOf(RoomId).Contains(id, StringComparer.OrdinalIgnoreCase);
}

/// <summary>Where to start a session: the default is the story's start room with an empty inventory.</summary>
public sealed record GameStartOptions
{
    public string? Room { get; init; }
    public IReadOnlyList<string> Inventory { get; init; } = [];
    public IReadOnlyList<string> Flags { get; init; } = [];
    /// <summary>When false the story's intro text is not emitted (useful when testing a single room).</summary>
    public bool ShowIntro { get; init; } = true;
    /// <summary>Language of the texts the player reads and types: "en" (default), a built-in code ("it") or any code with a <c>lang/{code}.bas</c> file in the story.</summary>
    public string Language { get; init; } = "en";
}
