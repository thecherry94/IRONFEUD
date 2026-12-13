# 01: first mission (two-site raid)
Status: IN PROGRESS (agreed 2026-12-13 with his changes: target selection, four orders, call notices, a light first)

## Goal
One mission Philipp plays from the cockpit with two AI lancemates: destroy two targets that lie far apart before
enemy reinforcements arrive. Win and lose come from the objective, not from killing everything.

## Why now
It is the first thing the weight classes can be judged against. Two sites further apart than a slow mech can cover
in the time force the lance to split, which gives a fast mech a job no assault can do, and the guarded site gives a
big mech a job no light can do (pillar 4). It also shows what is missing for a player (orders, instruments) by
playing instead of by guessing.

## In scope
- A larger asymmetric map (about 1.5 x 1 km) built from the existing terrain generator, one fixed seed, hand-placed
  sites and spawns.
- Two objectives: a static target at each site that takes damage and is destroyed (new: a destructible object in
  `BattleSim`).
- A mission clock with an announced reinforcement lance at the end of it. Win: both targets destroyed and the player
  alive. Lose: player out, or the clock runs out with a target standing and the reinforcements win the fight.
- Defenders: a guard at each site that stays near it and reacts to what it sees (new: a guard order on the existing
  pilot). Site A heavy guard, site B light guard.
- The player's lance: the player's chassis by flag (`--model`, a light by default: he flies a light first), two
  lancemates from a fixed list.
- Target selection: look at or near an enemy and press T; the selected enemy is marked on the HUD.
- Orders for lancemates, on keys (his list): **form on me** (follow in formation), **attack my target**, **hold this
  position** (in formation; they still shift about to dodge fire, the lighter the more), **free** (back to their
  own judgement). Added by me: **go to the other objective**, because the mission is built on splitting the lance.
- HUD: objective markers with distance, the clock, the selected target, order feedback, and a notice when a
  lancemate calls for help (who and where).
- A headless run of the same mission (AI in the player's seat) over a few lance compositions, to see that it can be
  won and lost.

## Out of scope
- Campaign, money, salvage, a mission select screen, a briefing screen.
- Mission generation, more mission types, more maps.
- Class AI rework, balance changes, new weapons, model work.
- Tonnage or drop-cost rules (the line-up is fixed by flags for now).
- Zoom, radar, target readout (noted if they hurt while playing; built later).

## Done when
Philipp starts `godot --path . -- --mission=raid --model=<chassis>` and plays it three times with different
chassis. He can say whether the choice of mech changed how he had to play it, and what annoyed him most.

## Stop and ask when
- The map or the sites need more than placing things on generated terrain.
- Lancemates following orders needs changes inside the pilot's decision logic beyond a destination and a target.
- After the first playable version, before any tuning: he plays it rough.

## Numbers that show it
- Headless, 40 runs per line-up: win rate of three lights, three assaults and a mixed lance. The mission works if
  the mixed lance wins clearly more often than either pure one.
- Time the fastest and the slowest chassis need from site A to site B (sets the clock).

## First playable version (2026-12-13), not tuned

Built as agreed; one addition (`--lead=ai`, an AI flies the leader so a run can be watched or captured). Keys: T
selects what the reticle is near (enemy or objective), E wing attacks it, Z form on me, H hold here, Y free, N wing
takes the objective the leader is further from. Lancemates: Bascinet (medium) and Harrow (heavy). Guards: Pavise
and Brigandine at A, a Bodkin at B. Clock 240 s, then a relief lance of four. Structures 450 points each.

Headless, an AI in the leader's seat, 40 runs per row (noise about ±6 wins). "Together": all three to A, then B.
"Split": the leader alone to B, the wing to A.

| Lance | Plan | Won | A down | B down | Median A / B down (s) |
|---|---|---|---|---|---|
| Light, medium, heavy | together | 32 | 38 | 32 | 61 / 136 |
| Light, medium, heavy | split | 30 | 34 | 30 | 78 / 134 |
| Three lights | together | 29 | 33 | 29 | 94 / 154 |
| Three lights | split | 4 | 6 | 8 | 194 / 158 |
| Three assaults | together | 12 | 27 | 12 | 61 / 182 |
| Three assaults | split | 9 | 33 | 9 | 64 / 118 |

What they say:
- It can be won and lost. Three assaults lose it (too slow to B, and caught on the way): the anti-goal holds here.
- The mixed lance is **not** clearly ahead of three lights (32 against 29 is inside the noise). Not shown yet.
- **The clock does nothing so far**: every win came well before 240 s, so nothing forces the lance to split, and
  splitting gains the mixed lance nothing. This is the first thing to tune after he has flown it (a shorter clock,
  or a stronger site A), not before.
- A to B in a straight line at top speed: light 21 s, medium 34 s, heavy 45 s, assault 68 s (748 m).

Not checked by me: flying it by hand. The order keys were checked by injecting key presses in a headless run.

## Played by Philipp (2026-12-13), first notes

- Camera far too shaky: measured and fixed the same day (steady chase view; the cockpit view was broken for all
  modelled chassis and now works, carrying 60 % of the stride).
- Aiming erratic: the guns' convergence jumped with the aim ray's reach over rough ground; fixed
  (`ConvergenceTracker`). Open: the reticles' 0.2-0.5 degree wander while running (gun stabilisation).
- "Light mechs are way too weak", meaning **hits too soft**: many hits, little visible effect. Led to the draft
  `02-pilot-skill.md`; class numbers and hit feedback are parked as their own packages.
- No verdict yet on the question the package asks (did the chassis change how he had to play).

## Answers (2026-12-13)
1. Raid first, "and see how it goes".
2. Target selection (T) and the orders above.
3. He flies a light; he wants to be told when a lancemate calls for help.

## Verdict
