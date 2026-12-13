# Architecture

CyberQuest separates three things: **the world** (data and rules, in QBSharp, inside a story's folder), **the engine**
(a .NET library that runs the story) and **the presentation** (Blazor + canvas, in the browser). The engine knows
nothing about the web, and the UI knows nothing about any particular story.

## Layers and dependencies

```text
                 ┌────────────────────┐   ┌────────────────────┐
   applications  │  CyberQuest.Player │   │  CyberQuest.Studio │   (net11, Blazor Server)
                 └─────────┬──────────┘   └─────────┬──────────┘
                           └──────────┬─────────────┘
                              ┌───────▼───────┐
   presentation               │ CyberQuest.UI │  GameView, ScenePreview, JS renderer, Tailwind,
                              └───────┬───────┘  StoryCatalog, GameSessionFactory, asset endpoint
                              ┌───────▼────────┐
   engine (NuGet)             │ CyberQuest     │  Story · Scripting · Play · Parsing        (net10)
                              │ .Engine        │
                              └───┬────────┬───┘
                      ┌───────────▼──┐  ┌──▼───────────────────┐
   external           │ QBSharp.Core │  │ RalfAI.Abstractions  │  (IDecisionClient)
                      └──────────────┘  └──────────────────────┘   RalfAI.Providers is used by the UI
```

- **Engine** is `net10.0` because `QBSharp.Core` is `net10.0`; the apps (`net11.0`) consume it without problems.
- **UI** is the only place that knows `RalfAI.Providers` (to build the Foundry client): the engine depends only on the
  `IDecisionClient` abstraction, so whoever uses the package chooses their own provider.
- Player and Studio have little code of their own: everything both need lives in the UI.

## A story

```text
stories/ep01-ghost-in-the-grid/
  story.bas        title, intro, start room, player sprite, Imports of items and rooms, global rules
  items.bas        items, scenery and characters (EntityDefinition)
  rooms/*.bas      one room per file: data + scene + hooks. The alias of the Import is the room id
  assets/          scenes/*.png (backgrounds), sprites/*.png
```

`story.bas` is an ordinary QBSharp script run by the engine with two global objects: **`Story`** (to *declare*) and
**`Game`** (to *act*, only inside the hooks). There is no separate data format: the world is the result of running the
script.

### Scripting surface

The surface is made of public C# classes, reached from QBSharp by reflection (PascalCase names, `String`/`Double`
arguments, every builder method returns the builder so calls can be chained):

| Object | Class | Role |
|---|---|---|
| `Story` | `StoryBuilder` | `Title`, `Intro`, `Start`, `PlayerSprite`; `Room(id)`, `Item(...)`, `Npc(...)` |
| room | `RoomBuilder` | `Title`, `Description`, `Exit`, `Contains`, `Background`, `Sprite`, `ItemSprite`, `NpcSprite`, `Effect`, `Player` |
| entity | `EntityBuilder` | `Name`, `Description`, `Takeable`, `Icon`, `Aliases`, `Fixed` |
| layer / effect | `LayerBuilder`, `EffectBuilder` | `When("item:x")`, `Alpha`, `Bob`, `Flip` / `Set`, `Color`, `Region`, `When` |
| `Game` | `GameApi` | `Say`, `Room`, `Previous`, `Moves`, `Has`, `InRoom`, `Flag`/`SetFlag`/`ClearFlag`, `Give`, `Remove`, `Spawn`, `SpawnIn`, `GoTo`, `Win`, `Lose` |

`ScriptSurface` derives the same description *by reflection*: the Studio uses it for autocompletion, so the editor
always shows the real API.

### Hooks

A room (or `story.bas`) can declare functions with fixed names:

| Hook | When | Signature |
|---|---|---|
| `OnVerb` | for every command; `True` = handled | `Function OnVerb(g, verb, obj, target) As Boolean` |
| `OnEnter` | on entering a room | `Function OnEnter(g, from)` |
| `OnDescribe` | after a room's description | `Function OnDescribe(g)` |
| `OnStart` | at start (`story.bas` only) | `Function OnStart(g)` |

Order for `OnVerb`: the **room's** hook, then the hook in **`story.bas`**, then the verb's **default behaviour**.
`obj` and `target` are entity ids (or `""`); for `go`, `obj` is the direction.

## The engine

### Loading: `StoryRuntime`

1. It creates a QBSharp `ScriptEngine` with its own `IModuleResolver` (`StoryModuleResolver`) that resolves `Import`
   relative to the importing file, inside an `IStorySource`: nothing outside the story, no stdlib on disk.
2. It registers `Story` and `Game` as `HostBindings` and runs `story.bas`. Running the `Import`s runs the rooms, which
   fill the `StoryDefinition`.
3. `StoryDefinition.Validate()` checks the references (exits, contents, sprites) → `StoryLoadException` with
   `StoryDiagnostic` (file, line, column).
4. **Hook discovery**: for every room and for the story, the *bare name is evaluated* (`street.OnVerb`); if QBSharp
   cannot find it, it is a runtime error, i.e. "no hook". This is done once at load time and remembered.

Sources sit behind `IStorySource`: a folder on disk (`DirectoryStorySource`), memory (`InMemoryStorySource`), or an
**overlay** (`OverlayStorySource`) that lays the editor's unsaved buffers over the disk. The overlay is what lets the
Studio play "what you wrote" without saving.

### A turn: `GameSession`

```text
text ─► IGameParser ─► ParsedCommand(verb, object, target)
                              │
        ResolveEntity(object/target)  (exact id → longest alias, visible things first)
                              │
        the room's OnVerb ─► story.bas's OnVerb ─► the verb's default behaviour
                              │            (script)                   (C#: look, examine, go, take, drop, inventory, talk, help)
                              ▼
        queued moves (GoTo / exits) ─► OnEnter ─► description + OnDescribe
                              ▼
                 TurnResult(Lines, SceneChanged, Ended, Won)      +      Scene (SceneSnapshot)
```

Choices that matter:

- **`GoTo` is queued, not immediate.** QBSharp accepts only one evaluation at a time per session: a hook cannot start
  `OnEnter` while it is running. `GoTo` puts the room in a queue and `GameSession` applies it after the hook (with a
  limit of 8 chained moves against loops).
- **Game state is plain data** (`GameState`: room, inventory, room contents, flags, moves). Script variables carry no
  game state: this keeps save/load and "Play room" simple.
- **Hook arguments go through variables** (`__verb`, `__obj`, `__target`, `__from`) and not through strings
  concatenated into the expression: no injection, no escaping.
- **The engine has no story strings**: its own messages are English source texts that go through the same translation as the story (see Languages).

## The scenes

The engine does not draw: it computes. `SceneComposer.Compose(story, state)` returns a `SceneSnapshot`:

```text
SceneSnapshot { Room, Title, Background, Sprites[ {Image,X,Y,Height,Alpha,Bob,Flip} ], Player{...}, Effects[ {Name,Parameters,Color,Region} ] }
```

- **Backgrounds**: the last variant whose conditions hold (e.g. `net_open.png` when `flag:ice_broken`).
- **Sprites**: the ones declared in the room whose conditions hold. `ItemSprite` is tied to an item: it appears only
  while the item is in the room. Items lying around that have an `Icon` and no dedicated sprite end up in a row on the
  floor.
- **Conditions**: `item:x` (x is in the room), `has:x` (in the inventory), `flag:x`, with `!` to negate.
- **Coordinates**: percentages of the scene (centre x, base y, height) → independent of resolution.

The **renderer** (`renderer.js`) is plain class-based JavaScript and knows no story: `ImageCache` (loads and measures
the useful box of every sprite, ignoring margins and halos), `Effect` → `RainEffect`/`PulseEffect` (the `EFFECTS`
registry: adding an effect = one class and one line), `SceneRenderer` (loop, fade on room change, scanlines).
Logical resolution 960×600 (16:10), scaled by CSS. Blazor keeps one `GameCanvas` per canvas and hands it the snapshot
after every turn.

## The retro looks

`CyberQuest.Retro` turns a `SceneSnapshot` into what a VGA or EGA card would hold, using the Screen9 engine as the
"video card". It is a second renderer for the same snapshot: stories, hooks, languages and parsers do not know it exists.

```text
SceneSnapshot ─► compose at 320×200 in true colour ─► choose the palette ─► dither ─► PCCanvas (mode 13 | mode 7) ─► RetroFrame
                 (background + sprites + player          VGA: median cut                   SetDac / SetPalette,        indices + palette
                  with a box filter and alpha;           EGA: best 16 of the              PutPixels, PngFrame          (+ cycle range)
                  pulse as a tint)                       64 hardware colours
```

- **Per scene, not per image**: the whole composition is quantised, so the palette adapts to what is on screen (a
  night street and a neon club get different palettes). Floyd-Steinberg dithering maps the pixels.
- **VGA (mode 13)**: 256 entries with six bits per channel (the DAC), written with `SetDac`. When a scene has rain,
  8 entries are *reserved* as a ramp and the streak pixels use them; the browser rotates that range of the palette
  every 90 ms, so the highlights travel down the streaks without a pixel being redrawn.
- **EGA (mode 7)**: 16 colours picked among the 64 EGA hardware colours (2 bits per channel). Candidates are chosen
  greedily, each time the one that lowers the total error most; there is no animation (EGA has no DAC to cycle).
- **Transport**: the server renders (a few hundred ms, off the circuit's thread, with an image cache per story) and sends
  the indices and the palette as byte arrays; `IndexedRenderer` (JavaScript) paints them on the same canvas the HD
  renderer uses, scaled with nearest-neighbour, and dissolves between rooms. `CanvasFeeder` (UI) chooses the path.
- **Screen9** provides the card model (`PCCanvas`, the DAC and the EGA palette semantics, indexed PNG export): the
  retro frames are the same bytes a Screen9 game would have in video memory, so they could be shown by its other
  renderers too (a terminal renderer is on the roadmap).

## The parser

```text
FallbackParser ─► DecisionParser (Microsoft-Decision-1, via IDecisionClient)
              └─► LocalParser  (rules: verb + nouns; English plus the vocabulary of the game language)   ← if missing, wrong or unsure
```

Microsoft-Decision-1 **does not generate text**: it receives a `state` (the sentence) and typed questions, and answers
with the chosen option and the probability of each. `DecisionParser` asks **in a single request** four `choice`
questions:

| Question | Options |
|---|---|
| `verb` | the canonical verbs, each with a description ("pick up, collect or grab an object") |
| `object` | the *visible* entities (room + inventory) with name and description, plus `none` |
| `target` | same |
| `direction` | the room's exits (with the destination's title), plus `none` |

Limiting the options to what exists is the important part: the model cannot invent an object, and everything else
("I dance the tango") ends up in `unknown`. If the confidence on the verb is below 0.55 it throws and `FallbackParser`
switches to the local parser. The engine then resolves the ids and applies defensive rules (if there is only one
character in the room, "talk" with no recipient addresses them). Because the questions are semantic, Decision-1 also
understands other languages than English.

The abstraction is `RalfAI.Decisions.IDecisionClient`; the Foundry client lives in `RalfAI.Providers` (endpoint
`/providers/microsoft/v1/systemone`, `api-key` key, deployment `Decision-1`).

## Languages

**Logic is English; texts are localised.** Nothing in a story's logic depends on the language: ids, verbs, flags, hook
names and exit directions are English, and `OnVerb` always receives the English verb and entity ids.

```text
story.bas / rooms / items   (English texts)           lang/it.bas   (Lang.Add("English text", "testo italiano"))
            │                                                   │
            └── StoryDefinition (English) ──► GameSession.Loc (Localizer) ◄── LanguagePack("it") = built-in pack + lang file
                                                   │
                       Say / Title / Description / Name / engine messages  ──►  T(source)  ──►  text shown
```

- **`LanguagePack`** (per language): `Texts` (English source → translation), `VerbWords`, `StopWords`,
  `Prepositions` (for the local parser) and `EntityAliases`. `BuiltInLanguages` provides English and Italian (engine
  messages plus parser vocabulary); any other code starts from the English vocabulary.
- **`lang/<code>.bas`** runs in its own module scope with a global `Lang` (`LangBuilder`) bound to a *clone* of the
  built-in pack, so a story extends or overrides a language without touching the built-in one. It is imported by
  `StoryRuntime` right after `story.bas` (`Import "lang/it" As __lang`); errors keep that file's name and line.
- **`Localizer.T(source)`** returns the translation, or the source text and records it in `Missing`. `T(source, args)`
  translates and then formats (`{0}`), and does not format when there are no arguments.
- **Entity matching**: `GameSession.WordsOf(id)` = id, English name and aliases, plus the translated name and the
  language's own aliases, so the local parser resolves "la chiavetta" to the entity `key`.
- **Decision-1**: the questions, the verb descriptions and the option keys stay English; the instruction says the
  player writes in the game language, and each entity option carries the English description plus the translated one.
- **Checking**: `StoryRuntime.CheckAsync` loads each language file and warns (`CQ0100`) for declared texts without a
  translation; runtime texts are tracked by `Localizer.Missing` and shown by the Studio's Play panel.

## The Studio

`StudioSession` (one per browser tab) holds the open story, the file **buffers**, the diagnostics and the last valid
`StoryDefinition`. The flow:

```text
Monaco ─(350 ms)─► SetBuffer ─(600 ms)─► RefreshAsync:  CheckAsync(overlay)  ─► markers in the editor + problems list
                                                         LoadAsync(overlay)   ─► StoryDefinition ─► scene list, preview
Play room / Play game ─► GameSession.StartAsync(overlay, GameStartOptions{Room, Inventory, Flags})
```

- `CheckAsync` parses **every** `.bas` with QBSharp's parser (errors with line and column) and only if that is clean
  does it load the story, so it also gets the reference errors.
- Monaco keeps **one model per file** (undo history and cursor survive switching files); the `qbs` language (colours,
  comments, brackets) and the completion are registered by `monaco-host.js`.
- The file explorer is a collapsible tree (`FileTree`) built from the story's relative paths: folders first, the
  ancestors of the open file open by themselves, a ● marks unsaved files.
- A room's preview uses the same `SceneComposer` with a state built from the checkboxes (items in the room, items in
  the inventory, flags): the checkboxes are derived from the conditions the room actually uses.

## NuGet package

`CyberQuest.Engine` (`0.1.0-alpha.2`) is packed with `ops/pack.ps1` into the local feed. It depends on `QBSharp.Core`
(alpha, which is why the version is a prerelease) and `RalfAI.Abstractions`. A consumer (verified with a console app
outside the repository) needs only the feed and a `PackageReference`; the example is in the package README.

## Security and known limits

- QBSharp **is not a sandbox**: a story can do everything its surface and reflection allow. Stories must be treated as
  trusted code.
- The on-disk `IStorySource` rejects paths that leave the story folder; the asset endpoints accept only story names
  that exist in the catalog.
- The Foundry key never enters the repository: it comes from user-secrets or from Ralf's configuration file, read only
  from the `AzureAIFoundry` group.
