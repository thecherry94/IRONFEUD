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

## Answers (2026-12-13)
1. Raid first, "and see how it goes".
2. Target selection (T) and the orders above.
3. He flies a light; he wants to be told when a lancemate calls for help.

## Verdict
