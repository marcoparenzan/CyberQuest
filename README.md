# CyberQuest

An **engine for illustrated text adventures** in the Sierra style (Space Quest, King's Quest) with a cyberpunk mood
(Neuromancer, Cyberpunk 2077). Stories are written in **QBSharp**, the natural-language parser is
**Microsoft-Decision-1** (through RalfAI), and the scenes are pixel art drawn in the browser on a canvas.

<p align="center">
  <img src="docs/images/player.png" alt="The Player: a full-screen scene with the chat overlaid" width="48%">
  <img src="docs/images/studio-editor.png" alt="The Studio: scenes, Monaco editor with QBSharp, preview" width="48%">
</p>

Read the [architecture](ARCHITECTURE.md), the [usage guide](USAGE.md), the [roadmap](ROADMAP.md) and the
[open points](OPENPOINTS.md).

## The parts

| Part | Project | What it does |
|---|---|---|
| **Engine** | `src/CyberQuest.Engine` | Library (NuGet `CyberQuest.Engine`): loads a QBSharp story, plays the commands, computes the scenes, holds the parsers. No dependency on web or UI. |
| **Retro** | `src/CyberQuest.Retro` | The retro looks: draws a scene on a [Screen9](https://github.com/marcoparenzan/Screen9) card as **VGA 256 colours** (mode 13) or **EGA 16 colours** (mode 7), with palette cycling for the rain. |
| **UI** | `src/CyberQuest.UI` | Shared Razor class library: the `GameView` component (full-screen scene + chat), `ScenePreview`, a data-driven JavaScript renderer, Tailwind CSS, services and asset endpoints. |
| **Player** | `src/CyberQuest.Player` | The runtime: a Blazor Server app that plays a story. |
| **Studio** | `src/CyberQuest.Studio` | The editor: scene browser, Monaco for QBSharp code with live diagnostics, scene preview, *Play room* and *Play game*. |
| **Stories** | `stories/` | One folder per story. The first episode is `ep01-ghost-in-the-grid`. |
| **Tests** | `tests/CyberQuest.Engine.Tests` | 63 tests: the real story played to victory in English and in Italian, parsers, translations, diagnostics, scenes, and the retro renderers. |

```text
CyberQuest.slnx
src/    CyberQuest.Engine  CyberQuest.UI  CyberQuest.Player  CyberQuest.Studio
stories/ep01-ghost-in-the-grid/   story.bas  items.bas  rooms/*.bas  assets/{scenes,sprites}
tests/  CyberQuest.Engine.Tests
docs/   scene-prompts.md (prompts to generate the artwork)    ops/  pack.ps1
```

## A story in brief

A story is a folder: `.bas` files (QBSharp) and the images. The world is *declared* in QBSharp; the rules are
QBSharp *hooks*:

```vb
Dim r = Story.Room("street")
r.Title = "Neon Alley"
r.Exit("east", "club")
r.Contains("rattler")
r.Background("scenes/street.png")
r.NpcSprite("rattler", "sprites/rattler.png", 41, 80, 52).Bob(1.2)
r.Effect("rain").Set("density", 110)

Function OnVerb(g, verb, obj, target) As Boolean
    If verb = "buy" And g.Has("chip") Then
        g.Remove("chip")
        g.Give("icebreaker")
        g.Say("Rattler hands you a data cube.")
        Return True
    End If
    Return False
End Function
```

## Three looks

The same story can be shown in three ways: **HD** (the story's images, drawn in the browser), **VGA 256 colours** and
**EGA 16 colours**. The two retro looks are drawn on the server by a Screen9 card (mode 13 and mode 7, 320×200) and
sent to the browser as indexed frames; on VGA the rain animates by *palette cycling*, like the real hardware did.

<p align="center">
  <img src="docs/images/player-vga-256.png" alt="VGA 256 colours" width="48%">
  <img src="docs/images/player-ega-16.png" alt="EGA 16 colours" width="48%">
</p>

Pick it with `CyberQuest:Graphics` (`hd`, `vga`, `ega`), `?gfx=vga` in the Player URL, or the selector in the Studio.

## Languages

**Logic is English, texts can be any language.** A story is written in English (ids, verbs, flags, hooks and the text
itself), and each other language is a file `lang/<code>.bas` that maps every English text to its translation and adds
the words the player types:

```vb
Lang.Add("Neon Alley", "Vicolo Neon")
Lang.Add("Rattler hands you a data cube.", "Rattler ti passa un cubo di dati.")
Lang.Aliases("rattler", "venditore, ambulante")     ' Italian words for the entity "rattler"
```

Play in another language with `CyberQuest:Language` (or `?lang=it` in the Player URL, or the language selector in the
Studio). The engine messages and the local-parser vocabulary of English and Italian are built in; Decision-1
understands other languages by itself. `ep01` ships with `lang/it.bas`. See [USAGE.md](USAGE.md#translating-a-story).

## Quick start

You need .NET 11 (Player and Studio). `QBSharp.Core`, `RalfAI.*` and `Screen9` are restored from the public feed
`https://nuget.marcoparenzan.com/v3/index.json` (already set in [nuget.config](nuget.config)).

```powershell
dotnet test                                          # 63 tests
dotnet run --project src/CyberQuest.Player           # http://localhost:5100: plays ep01
dotnet run --project src/CyberQuest.Studio           # http://localhost:5200: edits the stories
```

Without credentials the game uses the local rule-based parser. For Microsoft-Decision-1:

```powershell
cd src/CyberQuest.Player
dotnet user-secrets set "CyberQuest:RalfConfigFile" "D:\Configurations\RalfAI\config.json"
```

(Player and Studio share the same secrets.) Details in [USAGE.md](USAGE.md).

## How it came about

CyberQuest started as a Blazor Server app with the world written in C#. Then the definition of the world and the story
moved into QBSharp, the core became a library (and a NuGet package), the app became the *player*, and the *Studio*
was born to write stories. The client for Decision-1 lives in RalfAI. The artwork is generated with image models from
the prompts in [docs/scene-prompts.md](docs/scene-prompts.md).

## Dependencies outside this repository

| What | Where | Note |
|---|---|---|
| **QBSharp.Core** `0.7.0-alpha.4.1`, **Screen9** `1.0.0.1` | `Screen9` repo, public feed | The story interpreter. |
| **RalfAI.Abstractions** `1.0.1.1`, **RalfAI.Providers** `1.0.5.1` | `RalfAI` repo, public feed | Provide `IDecisionClient` for Microsoft-Decision-1. |
| Monaco `0.52.2` | jsDelivr CDN | Studio only, needs the network. |
