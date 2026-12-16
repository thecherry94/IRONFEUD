# Status

The one place for the current state. Updated at the end of every work package. History is in git and `docs/history/`.

## Now (2026-12-13)

**Direction:** a playable mission before anything else. The game has systems but no loop to judge them against:
everything so far was tuned in a symmetric 4 v 4 deathmatch, where lights have no job and bigger is better.

**Package in progress:** `docs/packages/01-first-mission.md` (two-site raid, agreed 2026-12-13). The first
playable version is built and he has flown it (2026-12-13, notes in the package): camera and aim were fixed, packages
02 and 03 came out of it. **Waits for his verdict** on the question it asks: did the chassis change how he had to
play (`godot --path . -- --mission=raid`). The mission is not tuned, by agreement. `docs/design/class-behaviour.md` is agreed; no class AI is built from it in this package.

**Also in progress:** `docs/packages/02-pilot-skill.md` (agreed 2026-12-13): pilots with five skill levels that
make their mistakes at the barrel, and an open difficulty factor on damage to the player (at 1.0). Built; **waits
for Philipp to fly the raid against the cadet garrison** and to answer the two open points in the package (each
weapon on its own lead; what else the player needs against superior numbers).

**Also in progress:** `docs/packages/03-deaths-and-debris.md` (agreed 2026-12-13): wrecks topple in the direction
of the kill and lie where they fall, destroyed sections stay on burnt with shards flying. Built; **waits for
Philipp to look** (commands in the package).

**Parked from the same flights:** class numbers (lights have half the hit points of every other class; medium,
heavy and assault are nearly level), hit feedback for the player, the reticles' wander while running.

**Open with Philipp:** his favourite and disliked mech designs with reasons, and paint-overs on line-up captures
(asked 2026-12-13 for the "meh" blockouts; he asked to be reminded).

**Branch:** `main`. `visual-redesign` was merged into it on 2026-12-16 and is no longer used; the redesign itself is
about half done (the roster is at blockout).

## Frozen until the first mission is played

- Balance numbers (armour, damage, heat, speeds, turn rates).
- New weapons, new systems, new chassis.
- AI behaviour that is not needed by the mission package.
- Model detailing: the roster stays at blockout. Silhouette picks are allowed (they cost Philipp minutes).

## What exists

- **Locomotion:** procedural gait, analytic IK, springs, terrain, running, jump jets; plantigrade, digitigrade and
  reverse-knee legs (`docs/locomotion.md`).
- **Combat:** four weight classes at genre speeds, about fifteen weapons on hardpoints with ammunition, weapon groups,
  heat with shutdown, stability and stagger, eight damage sections with armour over structure, facing, sensors with
  scans, marks and ECM, missiles and point defense (`docs/combat-ai.md`).
- **AI:** utility pilots on the player's `MechInput`, a lance coordinator, target focus, a plan for lights, five
  skill levels (novice to veteran). Medium,
  heavy and assault have no class AI of their own yet.
- **Roster:** seven chassis as blockouts with generated hit volumes (`art/chassis/ROSTER.md`): Sicklefoot and Bodkin
  (light), Bascinet and Brigandine (medium), Harrow and Pavise (heavy), Barbican (assault). Barbican and Bodkin have
  no loadout of their own. Harrow was detailed once and that look was rejected.
- **Game modes:** firing range, AI-vs-AI watch modes, play 1v1 and 2v2, gait parade, line-up, and the raid mission
  (player with two lancemates under orders; `--lead=ai` to watch an AI fly it).
- **Mission pieces:** structures that can be shot down, pilot orders (follow, hold, attack, guard, raze), target
  selection, a mission HUD (clock, objective and lance markers, radio, calls for support).
- **Maps:** two small symmetric maps (No Man's Land, arena with or without hills) and the raid map (1.5 x 1 km).
- **Audio:** synthesised placeholders.
- **Tools:** headless battles and A/B harness, bookmarks (B in a watch match), Blender build pipeline with
  `tools/refit.sh`, captures.

## Known weak spots (measured, not being worked on)

- Lights land few kills and their rear damage stays under 10 %; what their distraction is worth to a lance is unmeasured.
- Heavies and assaults lead kills in lance battles.
- Pilots lay all weapons on the main gun's lead: a target crossing fast is hit by almost nothing (about 5 %).
- Skill does not offset numbers: four novices beat two veterans 37 of 40.
- Round first, the leg-rear goal and loiter are in the AI on thin evidence (the 320-battle re-check was not finished).
- The motion check fails on six of the seven blockouts, so they export with `--blockout`.

## Parked (ideas and open items; none is in a package)

- Class AI for medium, heavy and assault; specialisations as a layer on top (light scout / flanker / support, ...).
- Skill levels for the player's own lancemates (he said: later).
- Squad tactics (2v2+ pick cover independently). Orders for single lancemates (now the whole wing gets each order).
- Mission: structures do not block sight; the relief lance is told where the raiders are; an AI lancemate "free"
  with nothing known wanders toward the map centre; a held light in the open dies quickly.
- Falls, melee, stumble steps (capture point). Destructible cover.
- Player instruments: zoom, radar or minimap, target readout.
- Chassis data files (`.tres`) for editor tuning. Loadouts for Barbican and Bodkin. Chassis variants.
- Real sounds; photographed textures (needs Philipp's OK to download).
- Dedicated moving housings on models (turrets, an elevating launcher).
- The campaign layer.
- The full list against the genre: `docs/genre-gaps.md`.

## Roadmap

1. First mission, played by Philipp (package 01).
2. What the mission showed to be missing (expected: lancemate orders, player instruments, class AI for the classes
   in it).
3. Mission matrix: more mission types, checked headless against lance compositions (pillar 4: no composition wins
   every type).
4. Models: detail the chassis one at a time once their hit volumes and loadouts have stopped moving.
5. Campaign layer.
