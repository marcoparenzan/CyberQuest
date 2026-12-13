using System.Reflection;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;

namespace CyberQuest.Engine.Scripting;

/// <summary>One member of the scripting API (a method or a property of a builder or of <c>Game</c>).</summary>
public sealed record ScriptMember(string Owner, string Name, string Kind, string Signature, string Returns);

/// <summary>A hook a story can declare, with a ready-to-insert template.</summary>
public sealed record ScriptHook(string Name, string Description, string Template);

/// <summary>
/// Describes what a story script can use: the global objects, their members and the hooks. Built by reflection over the
/// public builder classes, so editors (Studio) always show the real API.
/// </summary>
public static class ScriptSurface
{
    public static IReadOnlyList<string> Globals { get; } = ["Story", "Game", "Lang"];

    public static IReadOnlyList<ScriptHook> Hooks { get; } =
    [
        new(StoryRuntime.OnVerb, "Rule for a command; return True when handled.",
            "Function OnVerb(g, verb, obj, target) As Boolean\n    Return False\nEnd Function"),
        new(StoryRuntime.OnEnter, "Runs when the player enters the room (from = previous room id).",
            "Function OnEnter(g, from)\nEnd Function"),
        new(StoryRuntime.OnDescribe, "Adds lines after the room description.",
            "Function OnDescribe(g)\nEnd Function"),
        new(StoryRuntime.OnStart, "Runs once when the game starts (story.bas only).",
            "Function OnStart(g)\nEnd Function"),
    ];

    private static readonly (string Owner, Type Type)[] Types =
    [
        ("Story", typeof(StoryBuilder)), ("Room", typeof(RoomBuilder)), ("Entity", typeof(EntityBuilder)),
        ("Layer", typeof(LayerBuilder)), ("Effect", typeof(EffectBuilder)), ("Game", typeof(GameApi)), ("Lang", typeof(LangBuilder)),
    ];

    public static IReadOnlyList<ScriptMember> Members() => Types.SelectMany(t => Describe(t.Owner, t.Type)).ToList();

    private static IEnumerable<ScriptMember> Describe(string owner, Type type)
    {
        foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            yield return new(owner, p.Name, "property", $"{p.Name} As {Friendly(p.PropertyType)}{(p.CanWrite ? "" : " (read-only)")}", Friendly(p.PropertyType));

        foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(m => !m.IsSpecialName))
        {
            var args = string.Join(", ", m.GetParameters().Select(a => $"{a.Name} As {Friendly(a.ParameterType)}"));
            yield return new(owner, m.Name, "method", $"{m.Name}({args})", Friendly(m.ReturnType));
        }
    }

    private static string Friendly(Type t) =>
        t == typeof(string) ? "String" : t == typeof(double) ? "Double" : t == typeof(int) ? "Integer" :
        t == typeof(bool) ? "Boolean" : t == typeof(void) ? "(nothing)" :
        t.Name.EndsWith("Builder", StringComparison.Ordinal) ? t.Name[..^"Builder".Length] : t.Name;
}
