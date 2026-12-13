# Status

The one place for the current state. Updated at the end of every work package. History is in git and `docs/history/`.

## Now (2026-12-13)

**Direction:** a playable mission before anything else. The game has systems but no loop to judge them against:
everything so far was tuned in a symmetric 4 v 4 deathmatch, where lights have no job and bigger is better.

**Package in progress:** none started. Two drafts wait for Philipp's redline:
1. `docs/design/class-behaviour.md` (DRAFT): what each weight class should visibly do.
2. `docs/packages/01-first-mission.md` (DRAFT): the first mission, and what he plays at the end of it.

**Branch:** `visual-redesign` (the name is historical; it carries everything since 2026-12-11).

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
- **AI:** utility pilots on the player's `MechInput`, a lance coordinator, target focus, a plan for lights. Medium,
  heavy and assault have no class AI of their own yet.
- **Roster:** seven chassis as blockouts with generated hit volumes (`art/chassis/ROSTER.md`): Sicklefoot and Bodkin
  (light), Bascinet and Brigandine (medium), Harrow and Pavise (heavy), Barbican (assault). Barbican and Bodkin have
  no loadout of their own. Harrow was detailed once and that look was rejected.
- **Game modes:** firing range, AI-vs-AI watch modes, play 1v1 and 2v2, gait parade, line-up. Deathmatch only.
- **Maps:** two small symmetric maps (No Man's Land, arena with or without hills).
- **Audio:** synthesised placeholders.
- **Tools:** headless battles and A/B harness, bookmarks (B in a watch match), Blender build pipeline with
  `tools/refit.sh`, captures.

## Known weak spots (measured, not being worked on)

- Lights land few kills and their rear damage stays under 10 %; what their distraction is worth to a lance is unmeasured.
- Heavies and assaults lead kills in lance battles.
- The AI out-shoots a human player; pilot skill levels do not exist.
- Round first, the leg-rear goal and loiter are in the AI on thin evidence (the 320-battle re-check was not finished).
- The motion check fails on six of the seven blockouts, so they export with `--blockout`.

## Parked (ideas and open items; none is in a package)

- Class AI for medium, heavy and assault; specialisations as a layer on top (light scout / flanker / support, ...).
- AI pilot skill levels (Philipp: "novice, cadet, soldier, specialist, veteran, or something like that").
- Lancemate orders. Squad tactics (2v2+ pick cover independently).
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
