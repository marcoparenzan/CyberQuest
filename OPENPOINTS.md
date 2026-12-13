# Open points

Known things, limits and questions still unanswered. Each one says what happens today and what is proposed.

## To decide

| # | Question | Today | Proposal |
|---|---|---|---|
| D1 | **Where the Decision client lives** | Added in `D:\Dev\MarcoParenzan\RalfAI` (`IDecisionClient` in Abstractions 1.0.1, `FoundryDecisionClient` and `DecisionClientFactory` in Providers 1.0.5), packages in the local feed. **The changes are not committed**, and the repo already had other pending changes. | Review and commit in RalfAI; then possibly also expose a `Decide(...)` function to QBSharp scripts (not done). |
| D2 | **How QBSharp arrives** | `QBSharp.Core 0.7.0-alpha.4` packed by hand from the Screen9 repo into the local feed (without touching Screen9). | Have the Screen9 repo publish the package with its own `ops`, so the version has a single origin. |
| D3 | **Engine version** | `0.1.0-alpha.1`, a prerelease because it depends on a prerelease. | Move to `0.1.0` when QBSharp is stable. |
| D4 | **Localisation model** | Logic is English; texts are keyed by their English source text (gettext style) in `lang/<code>.bas`. Changing the English wording of a text breaks its translations (they show as missing). | Keep English texts stable, or move to explicit keys (`Say("rattler.pitch")`) if stories grow large; the Studio's translation panel (roadmap) would make either safe. |
| D5 | **Target framework** | Engine `net10.0` (forced by QBSharp), apps `net11.0` (RC). | When .NET 11 is stable, consider moving the engine too (needs QBSharp for net11). |

## Known limits

| # | Limit | Effect | Note |
|---|---|---|---|
| L1 | **QBSharp is not a sandbox** | A malicious story can do whatever the surface and reflection allow. | Treat stories as trusted code. |
| L2 | **Position of reference errors** | `CQ0001` (e.g. an exit to a room that does not exist) points to `story.bas(1,1)`, not to the line that caused it. Syntax and runtime errors do have the correct file and line. | Roadmap 0.2. |
| L3 | **Hook discovery through an error** | The bare name (`street.OnVerb`) is evaluated and the error is read as "does not exist". It works, but an error of a completely different kind at the same point would be mistaken for a missing hook. | QBSharp exposes no "does this member exist?" API; ask Screen9 for one. |
| L4 | **One evaluation at a time** | Hooks cannot call other script in a nested way: that is why `GoTo` is queued. A long hook blocks the turn (limit of 1M steps per evaluation). | See ARCHITECTURE. |
| L5 | **Decision-1 and non-visible objects** | The options are only what is in the room and in the inventory: `buy icebreaker` works because `buy` may have an empty object and the script handles it, but a *non-visible* object cannot be named to the model. | For stories with shops: declare the goods as "visible" entities of the vendor, or a per-room `Wares` list. |
| L6 | **Confidence and latency** | A verb below 0.55 confidence is discarded. Every command costs a network call (a few hundred ms) and tokens. | Configurable threshold; cache for identical commands; an explicit "local only" mode. |
| L7 | **The local parser is simple** | Verb + nouns, English plus the game language's vocabulary, no sentence analysis: "take the deck and look at the window" is a single command. | See custom verbs; multiple commands ("and", "then") are not supported. |
| L8 | **Monaco from the CDN** | The Studio does not work offline; the version is pinned (`0.52.2`) but external. | Embed Monaco in `wwwroot` (npm) if offline use is needed. |
| L9 | **Generated Tailwind CSS is committed** | `src/CyberQuest.UI/wwwroot/cyberquest.css` is regenerated with `npm run build:css` (the build does it by itself if `node_modules` exists). Forgetting to regenerate it after adding classes leaves them unstyled. | Switch to Tailwind's standalone CLI (no Node), as in Screen9. |
| L10 | **One QBSharp instance per game** | Every `GameSession` reloads the story (parse + running `story.bas`): negligible for ep01, to be measured for large stories. | Cache the `StoryDefinition` for read-only games. |
| L11 | **Studio without automated tests** | The flow (open story, live diagnostics, preview, Play) is verified by driving a browser; the automated tests cover the engine (55) and the retro renderer (8). | Roadmap 0.2. |
| L12 | **Accessibility** | The canvas has no text equivalent besides the chat; no keyboard navigation in the Studio beyond the native one. | Alternative scene descriptions (`Room.Description` is already available). |
| L13 | **Feed path in `nuget.config`** | `D:\Dev\NuGetLocalFeed` is fixed: on another machine restoring the local packages fails. | An environment variable or a shared feed. |

| L14 | **Missing translations of hook texts are found only at run time** | `CheckAsync` warns for the texts the story declares (intro, titles, descriptions, names); `g.Say` lines are reported by `Localizer.Missing` while playing (the Studio lists them). | Static extraction of `g.Say("...")` literals (roadmap: translation panel). |
| L15 | **One string per source text** | No plurals, gender or per-language word order beyond `{0}` placeholders; dynamic text built with `&` is not translatable (use `g.Say("... {0} ...", value)`). | Roadmap. |
| L16 | **Only English and Italian are built in** | Another language works (Decision-1 understands the player; texts come from `lang/<code>.bas`) but the engine messages ("Exits:", "You can't go that way."...) stay English until the file adds them with `Lang.Add`. | Add built-in packs, or ship a `lang/<code>.bas` template listing the engine messages. |

| L17 | **Retro frames cost CPU on the server** | The first render of a story decodes the images (about a second); after that a scene change takes 125-400 ms (composition, median cut or greedy choice, dithering), off the circuit's thread. Many simultaneous players multiply it. | Cache the `RetroFrame` per (story, scene state); render ahead for the exits of the room. |
| L18 | **The palette changes between scenes** | Each scene gets its own palette, so a fade between rooms recolours the whole picture (the HD look does not). On real VGA this is what games did, but a smarter shared palette per room would be steadier. | Per-room palette in the story, computed once. |
| L19 | **Not every effect exists in the retro looks** | `rain` is palette cycling on VGA and absent on EGA; `pulse` is a static tint; sprite `Bob` and the scanline/vignette overlay do not apply. | Roadmap: retro polish. |
| L20 | **Screen9 is packaged from the Screen9 repository, unmodified** | `Screen9 1.0.0` was packed into the local feed like QBSharp; the repository has no published package. The retro frames use only its public API (`PCCanvas`, `PngFrame`). | Publish it from Screen9's own pipeline. |
| L21 | **Art quantises unevenly** | Fine detail (lit windows, reflections) disappears at 320×200 and EGA flattens dark scenes; characters in dark rooms can nearly vanish. | Author or retouch sprites for the retro looks; check both looks in the Studio. |

## Cleanup to do

- `src/CyberQuest/` contains only the `.vs` folder (Visual Studio's, locked while the project was open):
  **delete the `src/CyberQuest` folder after closing Visual Studio.** The old project was moved to
  `src/CyberQuest.Player`.
- The old secrets (`Foundry:ConnectionString`) were removed from user-secrets; the new setup uses
  `CyberQuest:RalfConfigFile`. The API key had appeared in a chat: if you want, **regenerate it** in the Foundry portal.
- **Lost: Ralf's character reference sheets.** Ralf generated eight sheets (`src/CyberQuest/wwwroot/img/reference/*.png`)
  and a legend in `USAGE.md` at about 11:00; the old app folder (including `wwwroot`) was deleted when it became
  `src/CyberQuest.Player`, and `USAGE.md` was then rewritten. The PNGs cannot be recovered; the legend is partly
  recovered in [docs/reference-sheets.md](docs/reference-sheets.md). Regenerate the sheets with Ralf from
  `stories/ep01-ghost-in-the-grid/assets/sprites/`.
- The sprites `kai_front.png` and `core_open.png` are in the story but unused.
