using CyberQuest.Engine.Play;

namespace CyberQuest.Engine.Parsing;

/// <summary>Canonical verbs a parser can produce. Stories react to them in <c>OnVerb</c>.</summary>
public static class Verbs
{
    public const string Look = "look";
    public const string Examine = "examine";
    public const string Go = "go";
    public const string Take = "take";
    public const string Drop = "drop";
    public const string Use = "use";
    public const string Talk = "talk";
    public const string Give = "give";
    public const string Buy = "buy";
    public const string JackIn = "jack_in";
    public const string JackOut = "jack_out";
    public const string Inventory = "inventory";
    public const string Help = "help";
    public const string Unknown = "unknown";

    public static readonly string[] All =
    [
        Look, Examine, Go, Take, Drop, Use, Talk, Give, Buy, JackIn, JackOut, Inventory, Help, Unknown
    ];
}

/// <summary>A structured command extracted from the player's free text.</summary>
/// <param name="Object">Entity id (or raw noun when the parser could not resolve it) the verb acts on; for <c>go</c> the direction.</param>
/// <param name="Target">Second entity: recipient of a gift, target of a use, the character to talk to.</param>
/// <param name="Reply">Optional canned reply for <c>unknown</c>.</param>
/// <param name="Source">Which parser produced it ("local", "Microsoft-Decision-1").</param>
public sealed record ParsedCommand(
    string Verb,
    string? Object = null,
    string? Target = null,
    string? Reply = null,
    string Source = "local");

/// <summary>Turns the player's text into a <see cref="ParsedCommand"/>, knowing the current game situation.</summary>
public interface IGameParser
{
    Task<ParsedCommand> ParseAsync(string input, GameSession session, CancellationToken ct = default);
}
