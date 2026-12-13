namespace CyberQuest.Engine.Play;

/// <summary>
/// Global <c>Game</c> object of a story script: what hooks (<c>OnVerb</c>, <c>OnEnter</c>...) can read and change.
/// Public members are the scripting surface; keep them simple (String/Boolean/Integer).
/// </summary>
public sealed class GameApi
{
    private GameSession? session;

    internal void Attach(GameSession s) => session = s;

    private GameSession S => session ?? throw new InvalidOperationException("Game is not available while the story is being loaded: use it only inside OnStart/OnVerb/OnEnter/OnDescribe.");

    /// <summary>
    /// Prints a line of narration. Write it in English: it is translated when the game language has a translation for it.
    /// </summary>
    public void Say(string text) => S.Emit(text, []);
    /// <summary>Like <c>Say</c>, with <c>{0}</c> filled by the argument after translation: <c>g.Say("You found {0} credits.", 500)</c>.</summary>
    public void Say(string text, object arg0) => S.Emit(text, [arg0]);
    public void Say(string text, object arg0, object arg1) => S.Emit(text, [arg0, arg1]);

    /// <summary>Id of the current room.</summary>
    public string Room => S.State.RoomId;
    /// <summary>Id of the room the player was in before the last move.</summary>
    public string Previous => S.State.PreviousRoomId;
    public int Moves => S.State.Moves;

    /// <summary>True when the item is in the inventory.</summary>
    public bool Has(string id) => S.State.Has(id);
    /// <summary>True when the entity is in the current room.</summary>
    public bool InRoom(string id) => S.State.InRoom(id);

    public bool Flag(string name) => S.State.Flags.Contains(name);
    public void SetFlag(string name) => S.State.Flags.Add(name);
    public void ClearFlag(string name) => S.State.Flags.Remove(name);

    /// <summary>Moves an entity into the inventory (from wherever it is).</summary>
    public void Give(string id) { S.RequireEntity(id); S.State.Detach(id); S.State.Inventory.Add(id); }
    /// <summary>Removes an entity from the game.</summary>
    public void Remove(string id) => S.State.Detach(id);
    /// <summary>Puts an entity in the current room.</summary>
    public void Spawn(string id) => SpawnIn(S.State.RoomId, id);
    public void SpawnIn(string room, string id) { S.RequireEntity(id); S.RequireRoom(room); S.State.Detach(id); S.State.ContentsOf(room).Add(id); }

    /// <summary>Moves the player to another room (runs its OnEnter and describes it).</summary>
    public void GoTo(string room) => S.MoveTo(room);

    /// <summary>Ends the game with a victory message.</summary>
    public void Win(string text) => S.End(true, text, []);
    public void Win(string text, object arg0) => S.End(true, text, [arg0]);
    /// <summary>Ends the game with a defeat message.</summary>
    public void Lose(string text) => S.End(false, text, []);
    public void Lose(string text, object arg0) => S.End(false, text, [arg0]);

    /// <summary>The language code of this game ("en", "it"...): for the rare rule that depends on it.</summary>
    public string Language => S.Language;
}
