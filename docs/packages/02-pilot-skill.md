# 02: pilots that make mistakes (skill levels)
Status: DRAFT (needs Philipp's agreement before any code)

## Goal
An enemy pilot is beatable by a human, and a player's lance can win against more mechs than it has, because enemy
pilots are worse than the player's, visibly and believably. Pilots get a skill level; low skill means human
mistakes, not hidden dice.

## Why now
Philipp flew the raid (2026-12-13): "Hits too soft ... felt like it barely had an impact", and: in missions the
player fights superior numbers, so the AI should be "intentionally bad", perhaps with less damage to the player;
AI against AI may also be better slowed down by believable mistakes. Measured the same day:
- AI pilots hit with about half of all shots (lights 52 %, mediums 48 %, heavies 53 %, assaults 35 %; the raid's
  defenders 46 %). In a 4 v 4 the first mech is out after 23 s on average and the battle is over after 94 s.
- A light has 350 hit points and 7.6 damage/s sustained; the raid's guards have 655 and 826. Killing one from the
  front with perfect aim takes a light well over a minute. That part is the class, not the pilots.

## What a skill level changes (proposal)
Five levels, his names: **novice, cadet, soldier, specialist, veteran**. Today's pilots are about "specialist".
Everything below happens in the world where the player can see it; nothing is rolled after the shot.

| What | Low skill looks like | Mechanism (exists today unless marked new) |
|---|---|---|
| Aim | Tracers go wide, more so at range and on crossing targets | Aim error factor |
| Tracking | Leads a moving target badly, shoots where it was | Lead quality (new): share of the true lead it applies |
| Reaction | Slow first shot at a fresh contact, slow to re-acquire | Reaction time |
| Trigger | Fires when not quite on, wastes shots and heat | Fire tolerance factor (new) |
| Heat | Runs itself hot, sometimes into shutdown | Heat limit above the safe line (new for the top end) |
| Awareness | Slow to notice what is behind it; keeps shooting its target while something else hurts it | Delay on the "hit from outside my view" re-think; lower weight on new threats (new) |
| Nerve | Stands too long in a bad spot, or breaks off early | Hold time, retreat threshold |

## Two things I would do differently from your message
- **"A chance to miss a shot that would have hit":** I would not roll it after the fact. The same result comes from
  where the barrel points (aim, tracking, trigger above), and then you see the shot go wide instead of a hit that
  silently does nothing. It also keeps the rule that AI and player use the same guns.
- **Less damage from AI to the player:** workable, but as an open difficulty setting (a number in the battle
  set-up, shown as "difficulty"), not hidden inside the AI. I would build it in this package and leave it at 1.0
  until the skill levels have been flown: if cadets are beatable as they are, it is not needed.

## In scope
- `PilotSkill` in the logic library: the numbers above per level; `AiPilot` reads it next to its personality.
- The mechanisms marked new.
- An incoming-damage factor for the player's mech in the battle set-up (difficulty), default 1.0.
- The raid uses it: guards cadets, the relief lance soldiers, the player's wing specialists (to be redlined).
- The watch modes get a key to change the selected pilot's skill, and the panel shows it.
- Headless numbers (below).

## Out of scope
- Class balance (light hit points and firepower, the flat hit points of medium, heavy and assault): its own package.
- Hit feedback for the player (seeing and hearing that a hit landed, a damage readout on the target): its own
  small package, probably next; part of "barely had an impact" is that the game does not show the impact.
- Pilot records, experience, hiring (campaign).

## Done when
Philipp flies `godot --path . -- --mission=raid` again in the light and can say whether the guards now feel like
pilots he can outfly, and watches `--watch=lance` with one side set to cadets.

## Stop and ask when
- A mechanism needs the pilot to know something a pilot could not (pillar 2).
- Low skill reads as broken rather than as green (stands still, never fires): show him a bookmark first.

## Numbers that show it
- Hit rate per level against a crossing medium at 200 m (today about 50 %; proposal: novice 20, cadet 30,
  soldier 40, specialist 50, veteran 60).
- Seconds from first sight to first shot per level.
- Headless: four novices against two veterans of the same chassis should be about even (the "superior numbers"
  case); 4 v 4 of soldiers should last clearly longer than today's 94 s.
- The raid matrix again with the guards as cadets.

## Questions for Philipp
1. The five levels and their names as above, and guards as cadets, relief lance as soldiers, your wing as specialists?
2. No rolled misses, mistakes at the barrel instead: agreed?
3. The damage factor as an open difficulty setting, left at 1.0 until you have flown the skill levels: agreed, or do
   you want it lower from the start (for example 0.7)?
4. Should the same skill levels apply to your own lancemates later (a green wingman who misses), or are they
   always good for now?

## Verdict
