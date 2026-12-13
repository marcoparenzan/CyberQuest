# Usage

## Requirements

- **.NET 11 SDK** for Player and Studio, runtime 10 for the engine and the tests (`net10.0`).
- The public feed `https://nuget.marcoparenzan.com/v3/index.json` for `QBSharp.Core 0.7.0-alpha.4.1`, `RalfAI.Abstractions 1.0.1.1`,
  `RalfAI.Providers 1.0.5.1` and `Screen9 1.0.0.1` (already set in [nuget.config](nuget.config)).
- Node.js **only** to regenerate Tailwind's CSS (the generated file is in the repository, so it is not needed to build
  and play).
- A network connection for the **Studio**: Monaco is loaded from the jsDelivr CDN.

## Running

```powershell
dotnet run --project src/CyberQuest.Player    # http://localhost:5100  (plays the configured story)
dotnet run --project src/CyberQuest.Studio    # http://localhost:5200  (editor)
dotnet test                                   # engine tests
```

`dotnet run` uses the `launchSettings.json` files (**Development** environment, ports 5100 and 5200). If you start the
binary by hand, set `ASPNETCORE_ENVIRONMENT=Development`: outside Development the libraries' assets (`_content/...`)
are not served and the page appears unstyled.

## Configuration

Section `CyberQuest` (appsettings or user-secrets):

| Key | Meaning | Default |
|---|---|---|
| `StoriesRoot` | folder that contains the stories (one sub-folder each, with `story.bas`) | the first `stories` folder found going up from the app |
| `Story` | the story the Player opens | the first one found (the Player is set to `ep01-ghost-in-the-grid`) |
| `RalfConfigFile` | path of a Ralf `config.json`: **only** its `AzureAIFoundry` group is read | — |
| `Graphics` | look of the scenes: `hd`, `vga` (256 colours, mode 13) or `ega` (16 colours, mode 7); the Player also accepts `?gfx=vga` in the URL | `hd` |
| `Language` | language of the texts and of what the player types: `en`, `it`, or any code with a `lang/<code>.bas` in the story (the Player also accepts `?lang=it` in the URL) | `en` |

There are two ways to use Microsoft-Decision-1:

```powershell
cd src/CyberQuest.Player
# 1) point to Ralf's config.json (recommended: no key is copied)
dotnet user-secrets set "CyberQuest:RalfConfigFile" "D:\Configurations\RalfAI\config.json"
# 2) or set the three keys directly
dotnet user-secrets set "AzureAIFoundry:Endpoint" "https://<resource>.services.ai.azure.com/api/projects/<project>"
dotnet user-secrets set "AzureAIFoundry:ApiKey" "..."
dotnet user-secrets set "AzureAIFoundry:DecisionModelId" "Decision-1"     # optional
```

Player and Studio share the same `UserSecretsId`. With none of the above the game works with the **local parser**.
The Player header shows `Parser: Microsoft-Decision-1` or `Parser: local` after every command.

## Playing

You type as you would speak; the parser understands free-form English (and, through Decision-1, other languages):

```text
take a look at the jacket            grab the computer from the table       take the chip
go through the door                  talk to the guy who sells stuff        buy the program that breaks ICE
give the money to the bartender      enter the net                          throw the program at the sphinx
```

Canonical verbs (what the parser produces): `look`, `examine`, `go`, `take`, `drop`, `use`, `talk`, `give`, `buy`,
`jack_in`, `jack_out`, `inventory`, `help`, `unknown`. `help` shows the hints. The local fallback parser knows English
plus the vocabulary of the game language (Italian is built in; see [Translating a story](#translating-a-story)).

---

## Writing a story

### The folder

```text
stories/my-story/
  story.bas            required: the entry point
  items.bas            (optional, the name is free) items and characters
  rooms/room.bas       one room per file
  assets/scenes/*.png  16:10 backgrounds
  assets/sprites/*.png sprites with a transparent background
```

The folder name is the story's name (it shows up in the Studio's selector and in `CyberQuest:Story`).

### `story.bas`

```vb
Story.Title = "Ghost in the Grid"
Story.Intro = "YEAR 2087. You are Kai, a street netrunner..."
Story.Start = "apartment"                       ' id of the start room
Story.PlayerSprite = "sprites/kai.png"          ' path relative to assets/

Import "items" As Items                         ' runs items.bas
Import "rooms/apartment" As apartment           ' the alias MUST be the room id
Import "rooms/street" As street

' rules valid everywhere (optional)
Function OnVerb(g, verb, obj, target) As Boolean
    Return False
End Function
```

### Items, scenery, characters

```vb
Dim deck = Story.Item("deck", "cyberdeck", "A worn Ono-Sendai.")
deck.Aliases("deck, cyberdeck, computer, console")   ' words the player can use (also for the local parser)
deck.Icon = "sprites/deck.png"                        ' drawn on the floor if left there

Dim window = Story.Item("window", "window", "Down in the alley a drone scans the passers-by.")
window.Aliases("window, glass").Fixed()               ' scenery: you can look at it, not take it

Dim rattler = Story.Npc("rattler", "Rattler", "Plastic coat, chrome arm.")
rattler.Aliases("rattler, vendor, peddler")
```

**Ids** are identifiers (letters, digits, `_`). The **descriptions** also serve the parser: the clearer they are, the
better Decision-1 recognises the object.

### A room

```vb
Dim r = Story.Room("street")
r.Title = "Neon Alley"
r.Description = "Holographic signs bleed light onto the puddles."
r.Exit("west", "apartment")                   ' direction → room id
r.Exit("east", "club")
r.Contains("rattler")                          ' what is there at the start

r.Background("scenes/street.png")
r.Background("scenes/street_night.png").When("flag:night")        ' variant: the last one that holds wins
r.NpcSprite("rattler", "sprites/rattler.png", 41, 80, 52).Bob(1.2)   ' x%, y% (base), h%
r.ItemSprite("deck", "sprites/deck.png", 46, 57, 11)                 ' appears while the deck is in this room
r.Sprite("sprites/ice.png", 50, 73, 40).When("!flag:ice_broken").Alpha(0.9)
r.Effect("rain").Set("density", 110).Set("alpha", 0.3)
r.Effect("pulse").Color("255,45,149").Set("alpha", 0.06).Set("speed", 350).Region(0, 60, 100, 40)
r.Player(62, 96, 40)                           ' where the player stands: x%, y% (base), h%
```

- **Coordinates**: percentages of the scene. `x` is the centre, `y` the base of the sprite, `h` the height (the width
  follows from the proportions).
- **Conditions** (`When`, repeatable: all must hold): `item:x` (x is in this room), `has:x` (in the inventory),
  `flag:x`, with `!` to negate.
- **Available effects**: `rain` (`density`, `alpha`, optional `Region`), `pulse` (`Color` "r,g,b", `alpha`, `speed` in
  ms, `Region`). `windowRain` is an alias of `rain`, usually with a `Region`.
- If a room has no background, the check reports it.

### The rules: hooks

```vb
Function OnVerb(g, verb, obj, target) As Boolean
    If verb = "examine" And obj = "jacket" And Not g.Flag("chip_found") Then
        g.SetFlag("chip_found")
        g.Spawn("chip")                         ' puts the item in the room
        g.Say("Searching the inside pocket you find a credit chip!")
        Return True                             ' handled: the default command does not run
    End If
    Return False                                ' not handled: it is up to the next hook / the default
End Function

Function OnEnter(g, from)                       ' on entering the room
    g.Say("You smell ozone.")
End Function

Function OnDescribe(g)                          ' lines added to the description
    If Not g.Flag("ice_broken") Then
        g.Say("The ICE blocks your way.")
    End If
End Function
```

`verb` is one of the canonical verbs; `obj` and `target` are entity **ids** (or `""`); for `go`, `obj` is the
direction. For `give`, the object and the recipient may arrive swapped, so check both (see `rooms/club.bas`).

**`Game`** (the `g` parameter): `Say(text)`, `Room`, `Previous`, `Moves`, `Has(id)` (inventory), `InRoom(id)`,
`Flag(n)`, `SetFlag(n)`, `ClearFlag(n)`, `Give(id)` (into the inventory, from anywhere), `Remove(id)` (out of the
game), `Spawn(id)`, `SpawnIn(room, id)`, `GoTo(room)` (executed after the hook), `Win(text)`, `Lose(text)`.

### QBSharp tricks you meet right away

QBSharp has VB syntax but is not VB.NET (full specification: `docs/qbsharp/SPEC.md` in the Screen9 repo):

- One statement per line; **strings stay on one line** and have no escapes: `""` is a quote mark, no `\n`.
  For a long text with several paragraphs call `g.Say` several times.
- `If ... Then` is always multi-line, with no `ElseIf`: nest the `If`s.
- `And`/`Or` evaluate both sides; use `AndAlso`/`OrElse` for short-circuiting.
- `If`/`While` do **not** create a scope: two `Dim`s with the same name in the same function are an error, use
  different names or declare once.
- An imported `.bas` has an isolated scope: it sees `Story` and `Game`, not the variables of the other files.
- Variable and function names are case-insensitive, but **strings are not**: the engine passes the hooks the id *as you
  declared it*, so `obj = "Rattler"` does not match the id `rattler`. Always write ids the same way.

### The three looks

`hd` draws the story's images as they are. `vga` and `ega` are computed on the server from the same scene:

- the scene is scaled to **320×200**, its best palette is chosen (VGA: 256 colours, with the rain animated by palette
  cycling; EGA: 16 of the 64 hardware colours, no animation) and it is dithered;
- the first render of a story takes about a second (the images are decoded once), later scene changes a few hundred ms;
- nothing changes in the story: the same `.bas` files and images are used. Art that quantises well has clear shapes,
  strong contrast and few subtle gradients; check it in both looks in the Studio's selector.

---

## Translating a story

The **logic stays English** (ids, verbs, flags, hooks, and the text you write in the scripts); a language only changes
what the player reads and types. Texts are keyed by their **English source text**, gettext style, so scripts are
written once and never change per language.

```text
stories/my-story/lang/it.bas          one file per language, the file name is the language code
```

```vb
' lang/it.bas: the global Lang object is the only thing this file needs
Lang.Add("Neon Alley", "Vicolo Neon")                          ' a room title
Lang.Add("A worn Ono-Sendai Cyberspace 7.", "Un Ono-Sendai Cyberspace 7 consumato.")   ' a description
Lang.Add("cyberdeck", "cyberdeck")                              ' an entity name
Lang.Add("Rattler: «Looking for 'Mantis v2'?»", "Rattler: «Cerchi 'Mantis v2'?»")        ' a g.Say line
Lang.Add("You found {0} credits.", "Hai trovato {0} crediti.")  ' keep the {0} placeholders
Lang.Aliases("deck", "terminale, computer")                     ' Italian words for the entity with id "deck"
Lang.Verb("take", "pigliare, arraffa")                          ' extra local-parser verbs (take, go, use...)
Lang.Stop("il, lo, la")                                         ' filler words the local parser ignores
Lang.Preposition("su, contro")                                  ' words that introduce a second noun
```

- **What is translated**: the story intro, room titles and descriptions, entity names and descriptions, everything a
  hook says with `g.Say` / `g.Win` / `g.Lose`, and the engine's own messages ("You don't see anything like that.",
  "Exits:", direction words...). English and Italian engine messages are built in; a story can override any of them
  with a `Lang.Add` of the same English text.
- **Placeholders**: `g.Say("You found {0} credits.", 500)` fills `{0}` *after* translating, so each language orders
  the sentence as it needs. Texts without arguments are never formatted, so a literal `{` is safe.
- **What the player types**: the translated entity name and the `Lang.Aliases` words are matched by the local parser;
  with Decision-1 the model receives the English description *and* the translated one, so it understands the player's
  own words. Exits are English words (`east`); the parser also maps `est`, `ovest`... and the engine shows them
  translated in "Exits:".
- **Checking**: the Studio's **Check** (and `StoryRuntime.CheckAsync`) loads every `lang/<code>.bas`, reports script
  errors in that file, and gives a **warning `CQ0100`** for each declared text with no translation (intro, titles,
  descriptions, names). Texts spoken by hooks are only known at run time: the Studio's Play panel lists the
  **untranslated texts it saw** in the selected language, and `GameSession.Loc.Missing` has the same list.
- **Unknown codes**: a language with no file (and no built-in pack) plays with the English texts and the English parser.

---

## The Studio

<p align="center"><img src="docs/images/studio-play.png" alt="The Studio with Play room" width="80%"></p>

1. Pick a **story** from the menu at the top, the **language** to play in, and the **look** of the scene (HD, VGA 256 colours, EGA 16 colours: it applies to the scene preview and to Play) (the list is `en`, the built-in languages and every `lang/<code>.bas` of the story).
2. On the left: the **scenes** (a thumbnail per room: click = select and open `rooms/<id>.bas`), the **file tree**
   (folders that open and close, the open file stays highlighted, ● on modified files; a click on a script opens it in
   the editor, on an image shows its preview) and the **new room (id)** field (creates the file from a template and
   adds the `Import` to `story.bas`).
3. In the centre the **Monaco editor** with QBSharp colours, API completion (`Story.`, `Game.`/`g.`, builders, hooks)
   and **live diagnostics**: errors and warnings underlined, listed at the bottom (click = go to the line). `Ctrl+S`
   saves the file, *Save all* saves everything. The ● dot marks unsaved files. *Check* re-runs the verification on
   demand.
4. On the right the **scene preview** with checkboxes for items in the room, items in the inventory and flags (derived
   from the room's conditions), so you see every background and sprite variant.
5. **▶ Play room** starts a game from that room with the preview's inventory and flags (no intro); **▶▶ Play game**
   starts from the beginning. Both play **what is in the editor, even unsaved**. *Restart* repeats the last start.
   The panel shows the current room, flags and inventory.

Play is disabled while the story has errors.

---

## Using the engine as a NuGet package

```powershell
.\ops\pack.ps1            # runs the tests and publishes CyberQuest.Engine into the local feed
```

In another project (with `D:\Dev\NuGetLocalFeed` among the NuGet sources):

```xml
<PackageReference Include="CyberQuest.Engine" Version="0.1.0-alpha.2" />
```

```csharp
using CyberQuest.Engine.Parsing;
using CyberQuest.Engine.Play;
using CyberQuest.Engine.Story;

var source = new DirectoryStorySource(@"stories\ep01-ghost-in-the-grid");
await using var game = await GameSession.StartAsync(source, new LocalParser());

foreach (var line in game.StartLines) Console.WriteLine(line);
var turn = await game.SubmitAsync("take the deck");
foreach (var line in turn.Lines) Console.WriteLine(line);
Console.WriteLine(game.Scene.Background);            // what to draw
```

With Decision-1: `new FallbackParser(new DecisionParser(client), new LocalParser())`, where `client` is an
`IDecisionClient` (`RalfAI.Providers`: `DecisionClientFactory.CreateFromConfigFile(...)`). To validate a story without
playing it: `await StoryRuntime.CheckAsync(source)` returns the diagnostics (empty = a sound story).

## Generating the artwork

The prompts for the backgrounds and sprites (style, palette, composition, coordinates) are in
[docs/scene-prompts.md](docs/scene-prompts.md). The images go in the story's `assets/scenes` (16:10) and
`assets/sprites` (transparent PNGs); positions are tuned in the `.bas`, without touching code.

## Troubleshooting

| Symptom | Cause and remedy |
|---|---|
| Unstyled page, an "error" box at the top | The app is not running in Development: use `dotnet run` (or `ASPNETCORE_ENVIRONMENT=Development`). |
| The Player shows "Could not load the story" | The message gives the file, line and column of the error; open it in the Studio. |
| `Parser: local` even with credentials | `CyberQuest:RalfConfigFile` or `AzureAIFoundry:*` were not read, or the model was unsure: check the log (`Decision parser unavailable or unsure`). |
| Empty editor in the Studio | Monaco did not load from the CDN (offline): the network is needed. |
| Missing Tailwind styles after adding classes | `cd src/CyberQuest.UI; npm install; npm run build:css` (or a normal build with `node_modules` present). |
| The build does not copy the exe ("in use") | A Player/Studio instance is running: close it. |
