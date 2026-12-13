# Character reference sheets (recovered notes)

> **Status: the images are gone.** Ralf generated eight reference sheets in `src/CyberQuest/wwwroot/img/reference/`
> (2026-10-26, about 11:00). That folder was deleted when the old app folder was converted into `src/CyberQuest.Player`,
> and the PNGs are not in the repository, in Ralf's undo store or anywhere else on disk. These notes are what Ralf's
> session log (`.ralfai/session.md`) still holds of the legend it wrote to `USAGE.md`; the last ~1,100 characters of
> that legend were not logged. The sheets can be regenerated with Ralf from the original sprites in
> `stories/ep01-ghost-in-the-grid/assets/sprites/`.

The sheets were **artistic references, not runtime atlases**: no transparency, no certified crop coordinates, no
animation timing. The original sprites were not modified and nothing was wired into the renderer.
PNG 1536×1024 with an indigo background and a visible grid.

## Files and how to read them

Each character had `<name>_directions.png` and `<name>_actions.png`. The action sheets have six columns and six rows:
read each row left to right as a sequence of key poses (not all sequences are cycles).

| Character | Action rows, top to bottom |
| --- | --- |
| Kai | Idle; dialogue; picking up a chip; picking up a shard; using the cyberdeck / hacking; hit and disconnection / fall |
| Rattler | Idle and umbrella; dialogue; opening the case; offering a data cube; payment; alarm and retreat |
| Mira | Idle and blinking; cleaning a glass; dialogue; preparing / offering a drink; warning; examining a shard and a terminal |
| ICE | Idle; waking up / alert; challenge and charge; attack; damage from hacking; dissolving into code |

The directional sheets have eight columns for a rotation around the character. The requested order was: front,
three-quarter towards the right of the screen, right profile, back-right, back, back-left, left profile, front-left.
**Check the real orientation of every figure**, especially Mira: the generator did not always respect the order and
the anatomy.

- **Kai**: four effective rows, idle and three rows of walking poses. Four walking phases had been requested besides
  the idle, but the generator left one out; several poses look very similar. Not a validated full cycle.
- **Rattler**: three rows, idle and two walking poses; umbrella included. Key frames, not a complete walk cycle.
- **Mira**: three half-length rows, rest, glass / cloth, gestures... *(the rest of the legend was not logged)*
