# CyberQuest.Engine

The CyberQuest engine: a runtime for Sierra-style text adventures with illustrated scenes, **scripted in QBSharp**
and with a natural-language parser based on **Microsoft-Decision-1** (through RalfAI).

A story is a folder of `.bas` files (QBSharp) plus the images. The engine loads it, runs `story.bas` to build the
world (rooms, items, characters, scenes) and then plays the player's commands, calling your QBSharp hooks
(`OnVerb`, `OnEnter`, `OnDescribe`, `OnStart`) for the story-specific rules.

```csharp
using CyberQuest.Engine.Parsing;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;

var source = new DirectoryStorySource(@"stories\ep01-ghost-in-the-grid");
await using var game = await GameSession.StartAsync(source, new LocalParser());

foreach (var line in game.StartLines) Console.WriteLine(line);

var turn = await game.SubmitAsync("take the deck");        // parsing + rules + hooks
foreach (var line in turn.Lines) Console.WriteLine(line);

SceneSnapshot scene = game.Scene;                           // what to draw now (background, sprites, effects)
```

## What it contains

| Area | Main types |
|---|---|
| Story | `StoryDefinition`, `RoomDefinition`, `EntityDefinition`, `IStorySource` (`DirectoryStorySource`, `OverlayStorySource`, `InMemoryStorySource`) |
| QBSharp scripting | `StoryRuntime` (loads the story, finds the hooks), `ScriptSurface` (describes the API for editors), `StoryDiagnostic` |
| Game | `GameSession`, `GameState`, `GameStartOptions`, `TurnResult`, `SceneSnapshot` / `SceneComposer` |
| Languages | `LanguagePack`, `Localizer`, `BuiltInLanguages`, `LangBuilder` (the `Lang` object of a language file) |
| Parser | `IGameParser`, `LocalParser` (rules), `DecisionParser` (Microsoft-Decision-1), `FallbackParser` |

## Languages

Logic is English, texts are localised: a story is written in English and `lang/<code>.bas` maps each English text to a
translation (`Lang.Add("Neon Alley", "Vicolo Neon")`, `Lang.Aliases("deck", "terminale")`). Pick the language per game:

```csharp
await using var game = await GameSession.StartAsync(source, parser, new GameStartOptions { Language = "it" });
IReadOnlyCollection<string> untranslated = game.Loc.Missing;   // texts seen without a translation
IReadOnlyList<string> offered = StoryRuntime.AvailableLanguages(source);
```

English and Italian engine messages and parser vocabulary are built in (`BuiltInLanguages`).

## The parser

`DecisionParser` uses `RalfAI.Decisions.IDecisionClient`: Decision-1 does not generate text, it answers multiple-choice
questions (verb, object, target, direction) limited to what exists in the room. To get a client:

```csharp
// RalfAI.Providers package
IDecisionClient client = DecisionClientFactory.CreateFromConfigFile(@"D:\Configurations\RalfAI\config.json");
var parser = new FallbackParser(new DecisionParser(client), new LocalParser());
```

Without credentials (or when the model is unsure or does not answer) `FallbackParser` uses `LocalParser`.

## Requirements

- .NET 10 or later.
- Depends on `QBSharp.Core` and `RalfAI.Abstractions`, published in the feed `https://nuget.marcoparenzan.com/v3/index.json`: add it
  to the NuGet sources of the project that consumes the package.

Full documentation: README, ARCHITECTURE, USAGE, ROADMAP and OPENPOINTS in the repository root.
