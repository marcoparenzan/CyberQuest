# CyberQuest — Prompts for generating the artwork

A document for generating the scene images with an image model (e.g. MAI-Image-2.5, gpt-image-2.5).
The prompts and the working notes are both in English.

## 1. Technical specifications

| Item | Value |
| --- | --- |
| Scene format | **16:10** (same ratio as the canvas). Generate at 1600×1000 or 1280×800 |
| Use | Full-screen background behind the chat overlay of the game view |
| Sprites | PNG with a transparent background, same scale as the scene (see §4) |
| Style | Retro 1990s pixel art (Sierra On-Line / Space Quest, EGA-VGA) with a cyberpunk mood |
| Consistency | Generate every scene in the **same session / style seed**, starting from the style prompt in §2 |

If the model does not produce true pixel art: generate at 320×200 (or 640×400) and enlarge with *nearest neighbour* interpolation to 1600×1000; alternatively generate a "painterly" image and apply CSS `image-rendering: pixelated` after downscaling it.

## 2. Style prompt (prepend to EVERY scene)

```
STYLE: retro 1990s point-and-click adventure game background in the style of Sierra On-Line
(Space Quest, King's Quest VI VGA), hand-painted pixel art, visible chunky pixels, limited palette
with dithering, 16:10 aspect ratio, side-on stage-like composition with a clearly visible floor
area where a character can stand. Cyberpunk mood in the vein of Neuromancer and Cyberpunk 2077:
perpetual night, acid rain, neon signs, holograms, grime and chrome. High contrast, glowing neon
light bleeding onto wet surfaces. No text overlays, no UI, no HUD, no watermark, no characters
unless explicitly stated. Orthographic front view, no strong perspective distortion, no
photorealism, no 3D render, no anime style, no smooth gradients/blur.
```

**Mandatory palette** (the same colours as the game):

| Name | Hex | Use |
| --- | --- | --- |
| Void black | `#05050A` | shadows, emptiness |
| Night | `#0B0B1E` | walls, sky |
| Deep indigo | `#14123A` | distant buildings |
| Purple | `#3B1A6B` | sky, glows |
| Neon magenta | `#FF2D95` | signs, main accents |
| Neon pink | `#FF77C8` | secondary lights |
| Neon cyan | `#00F0FF` | main accents, screens, grid |
| Electric blue | `#1E5BFF` | details |
| Matrix green | `#39FF88` | LEDs, terminals, hacking |
| Warning yellow | `#FFD23F` | lit windows, signs |
| Alert red | `#FF3040` | danger lights, ICE, Kuroda tower |
| Steel grey | `#4A4F6A` | structures, frames |

**Common negative prompt:** `text, letters, logo, watermark, UI, characters, people, photo, 3D render, blurry, smooth gradient, anime, oversaturated daylight, white background`

## 3. Scenes (backgrounds, 16:10)

Conventions: coordinates are percentages of the width (x) and the height (y), origin at the top left. **The walking area** is the strip at the bottom where Kai and the sprites are drawn.
Dynamic objects (deck, jacket, vendor, bartender, ICE) are generated **separately** as sprites (§4): the background must show the *empty spots* where they will appear.

### 3.1 `apartment` — Capsule 4411, Neo-Kowloon

Interior of a 6 m² living pod above a ramen fryer shop.

```
[STYLE] Interior of a tiny cramped capsule apartment, 6 square meters, above a noodle shop in a
megacity. Back wall in deep indigo with exposed pipes and cables. RIGHT-CENTER (x 60–90%, y 10–50%):
a large window with a thick steel frame looking out at a rainy night skyline of black skyscrapers
with scattered yellow lit windows; in the distance a single tall black corporate tower with a
blinking RED beacon on top; acid rain streaks on the glass; purple-magenta sky. LEFT (x 8–28%, y 12–35%):
a glowing neon-magenta framed poster on the wall with an abstract ghost/skull silhouette in cyan,
no readable text. TOP-LEFT corner: a small flickering pink neon ramen-bowl sign leaking pink light
through the wall. CENTER (x 30–55%, y 55–75%): an EMPTY low metal desk with a dark purple top and
two thin legs (nothing on it). LEFT-CENTER (x 18–27%, y 62–95%): an EMPTY simple metal chair (no
jacket on it). RIGHT (x 85–95%, y 54–80%): a sliding metal door, dark blue-grey, with a small cyan
glowing keypad on its right edge. FLOOR (y 75–100%): dark indigo tiled floor with purple reflections
and a subtle line where wall meets floor. Mood: lonely, cramped, neon light spilling in from the
window onto the floor. No characters.
```

### 3.2 `street` — Neon Alley

A busy alley at night in the rain, with an entrance on each side.

```
[STYLE] A narrow futuristic back-alley street at night in heavy acid rain, stage-like front view.
Background: two layers of dark indigo skyscraper silhouettes against a purple-to-black sky.
Covered with holographic and neon signs: top-left a cyan neon sign with Japanese-style katakana-like
glyphs (abstract, not readable), top-right a flickering magenta neon sign for a nightclub (abstract
glyphs, no readable text), center a small yellow "24h" convenience-store style sign (abstract).
LEFT EDGE (x 0–13%, y 45–72%): the entrance to a residential capsule block, a grey-blue metal door
with a glowing cyan strip. RIGHT EDGE (x 87–100%, y 45–72%): the entrance to a nightclub, a purple
door with a big glowing magenta neon doorway and a faint pink fog leaking out. CENTER-LEFT
(x 33–50%, y 50–75%): an EMPTY patch of sidewalk with a broken, torn red umbrella pole and a small
folding table frame (vendor stall, no vendor, no goods). GROUND (y 70–100%): black wet asphalt with
strong reflections of magenta and cyan neon and puddles, steam rising from a grate, scattered trash.
Overhead: tangled cables, a distant police drone silhouette with a tiny red light. Mood: dangerous,
gritty, alive. No characters.
```

### 3.3 `club` — Chrome Lotus

A night club with a bar counter, laser lights and a dance floor.

```
[STYLE] Interior of a cyberpunk nightclub called Chrome Lotus (abstract, no readable text), stage-like
front view. Back wall deep violet. Beams of magenta, cyan and yellow volumetric light fan out from the
ceiling over a smoky haze. RIGHT HALF (x 47–97%, y 30–75%): a long bar counter, top surface lit
with a thick glowing cyan strip, front panel in dark blue with a neon underline; on the shelf behind
it five tall glowing bottles in magenta, green, yellow, cyan and orange; the space BEHIND the bar
(x 68–78%, y 30–50%) is empty (bartender will be added as a sprite). LEFT HALF (x 3–45%, y 55–92%):
a dance floor with a checkerboard of two shades of purple tiles lit from below; leave it mostly
empty but add 2–3 small distant silhouettes of dancers with glowing implants in pink and cyan.
TOP-LEFT (x 3–25%, y 5–12%): a pink-white neon sign shaped like a lotus flower (no text).
Chrome and glass details, speakers, a DJ booth far in the background in dark silhouette.
Mood: loud, hot, hypnotic. The area in front of the bar must stay clear for the player character.
```

### 3.4 `net` — Cyberspace, Kuroda Grid

A virtual world: perspective grid view, a corporate tower guarded by ICE.

```
[STYLE, but WIREFRAME / VECTOR LOOK] Cyberspace in the style of Neuromancer and Tron: an infinite
black void with thousands of tiny cyan data-star particles in the upper half, and in the lower half
(from y 55% downward) a perspective neon-cyan wireframe grid floor converging to a vanishing point
at the center (x 50%, y 55%). CENTER (x 40–60%, y 15–55%): a tall rectangular black data-fortress tower
with a thin glowing RED top edge, covered in a lattice of small red rectangular lit windows (data
nodes); the fortress is the Kuroda Corp mainframe. At the base of the tower, in front of its portal
(x 44–56%, y 40–55%), leave a clear empty doorway area (the guardian ICE sphinx and the open-core glow
will be added as sprites). Distant floating cyan data cubes and thin streams of binary light. Mood:
cold, vast, dangerous. Dark overall with strong cyan/magenta emissive glow. No characters.
```

**Variant `net_open`** (same framing, after the ICE has been broken): *same prompt, but* the tower windows become **green** (`#39FF88`) instead of red, the band at the top is green, and in the middle of the portal (x 44–56%, y 40–55%) there is a pulsing, glowing green core shaped like a crystal.

## 4. Sprites and overlays (transparent PNGs)

Generate every sprite in the **same style** and at a consistent size; flat green `#00FF00` or transparent background (remove it afterwards).
Heights refer to a scene that is 1000 px tall.

| ID | Description | Size | Position (centre-base) |
| --- | --- | --- | --- |
| `kai` | The protagonist, seen **from behind / three-quarter back view** *and* a frontal 3/4 version: young netrunner, black leather jacket with neon-magenta trim, cyan visor over the eyes, short black hair, a jack cable behind the neck, dark jeans and boots. Full body, standing. | 120×260 px | variable (x 15–85%, y 78–92%) |
| `deck` | Worn Ono-Sendai cyberdeck, flat black keyboard with a scratched logo, a small screen glowing green, one cable coming out. | 150×90 px | on the table, `apartment` (x 40%, y 58%) |
| `jacket` | Black synthetic-leather jacket hanging from the chair, magenta thermal stitching. | 110×170 px | on the chair, `apartment` (x 22%, y 62%) |
| `rattler` | Street vendor: transparent grey-blue plastic coat, chrome left arm, a smile with three gold teeth, under a broken red umbrella; in front of him an open briefcase full of glowing green data cubes. | 280×300 px | `street` (x 42%, y 70%) |
| `mira` | Ex-netrunner bartender: electric-blue hair, a glowing **red mechanical left eye**, black tank top, arms with circuit tattoos, polishing a glass. Half bust behind the bar counter. | 190×230 px | `club` (x 72%, y 48%) |
| `ice` | ICE: a sphinx of obsidian-black code with glowing red eyes, a body made of fragmented black blocks/glyphs, red lines of code scrolling, in a crouching, menacing sphinx pose. | 320×300 px | `net` (x 50%, y 52%) |
| `core_open` | A glowing green data-core crystal, faceted and pulsing, with rings of green glyphs. | 200×200 px | `net_open` (x 50%, y 45%) |

Small objects for the inventory (128×128 icons, same palette): `chip` (golden credit chip with a circuit), `icebreaker` (green data cube with a mantis symbol), `shard` (crystalline cyan data shard).

**Template prompt for a sprite:**
```
[STYLE] Single character/object sprite on a flat pure green (#00FF00) background, full figure,
centered, no shadow on the ground, crisp pixel art edges, consistent light from the upper left with
neon rim light in magenta and cyan, transparent-ready. Subject: <description from the table>.
```

## 5. Special screens (optional)

- **Title:** a "CYBERQUEST" logo in a pixel font in magenta and cyan, with a glitch effect, above the Neo-Kowloon skyline with the Kuroda tower and rain. Prompt: *Title screen of a retro 1990s cyberpunk adventure game, huge chunky pixel logo reading "CYBERQUEST" in neon magenta with cyan outline and glitch offset, rainy megacity skyline behind with a tall black tower with red beacon, 16:10.*
- **Victory:** Kai (sprite) seen from behind in front of a panoramic window onto the green cyberspace, with the text "ID RESTORED" (the text to be generated separately).
- **Game over / disconnection:** a static white-red screen with horizontal glitch lines.

## 6. Integration

The images live in the story folder (for ep01: `stories/ep01-ghost-in-the-grid/assets/`):

1. Backgrounds in `assets/scenes/` (`apartment.png`, `street.png`, `club.png`, `net.png`, `net_open.png`), sprites in `assets/sprites/`.
2. Each room uses them in its own `rooms/<id>.bas` file, with percentage coordinates (as in the tables of this document):
   `r.Background("scenes/street.png")`, `r.NpcSprite("rattler", "sprites/rattler.png", 41, 80, 52)`.
3. Variants, and the places where a sprite appears, depend on the game state through `.When("flag:ice_broken")`, `item:`, `has:`.
4. To fine-tune the positions just change the numbers and look at the preview in the Studio: there is no code to touch.

See [USAGE.md](../USAGE.md) for the full syntax and [ARCHITECTURE.md](../ARCHITECTURE.md) for the renderer.
