# 02: pilots that make mistakes (skill levels)
Status: IN PROGRESS (agreed 2026-12-13: five levels, mistakes at the barrel only, damage factor at 1.0, lancemate skill later). Built; waits for him to fly it.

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

## Answers (2026-12-13)
1. Five levels with those names; guards cadets, relief lance soldiers, his wing specialists: yes.
2. Mistakes at the barrel only, no rolled misses ("that is what I originally meant").
3. Damage factor stays at 1.0 for now. 4. Skill for his own lancemates: later.

## Built (2026-12-13)

`PilotSkill` scales aim error, reaction time, trigger discipline, heat limit, how soon an attacker outside the
pilot's view is noticed, how much "who is hurting me" counts, and when it breaks off. A specialist is the pilot as
it was. The lead share exists but is held at 1 (see the finding below). Watch modes: J changes the selected
pilot's skill, `--skill=bravo:cadet` sets a side's, bookmarks keep both. Mission: `--skill=<level>` sets the
garrison's, `--difficulty=0.7` the damage factor on the player's mech.

A medium holding its ground, firing for a minute at a medium 200 m off (6 seeds each):

| Level | Standing target: hits, damage/s | Crossing at 5 m/s | Crossing at 15 m/s | First shot after |
|---|---|---|---|---|
| Novice | 41 %, 4.2 | 39 %, 3.9 | 7 %, 2.6 | 1.6 s |
| Cadet | 52 %, 5.7 | 43 %, 5.0 | 3 %, 0.2 | 0.7 s |
| Soldier | 68 %, 7.7 | 46 %, 5.3 | 4 %, 0.2 | 0.6 s |
| Specialist | 81 %, 8.5 | 49 %, 7.0 | 5 %, 0.2 | 0.3 s |
| Veteran | 87 %, 8.6 | 51 %, 7.7 | 5 %, 0.4 | 0.3 s |

What they say:
- On a target that stands or moves slowly, a novice does half a specialist's damage. That is the intended effect.
- **A target crossing fast is hit by nobody** (about 5 %, 0.2 damage/s), at any level. Cause, from a trace: the
  pilot lays every weapon on one lead, the main gun's shell flight, so its lasers and machine guns land 6-9 m
  behind a medium crossing at 15 m/s, and the main gun itself holds fire on a fast crosser. Novices do "better"
  there only because their sloppy trigger lets the cannon fire. This predates the package and is the reason the
  lead share is held at 1: leading less made pilots hit more (novice 29 %, specialist 5 %).
- **Skill does not buy numbers.** Four novices against two veterans (mediums, 40 battles): the four win 37. Four
  cadets or four soldiers win all 40. A 4 v 4 lasts 137 s with novices against 94 s with specialists; the first
  mech is out after 23 s either way.
- The raid with a cadet garrison (20 runs per row, noise about ±4): mixed lance 18-19 of 20 (before: 30-32 of
  40), three lights together 18 of 20 (before 29 of 40), three assaults 6-7 of 20 (unchanged).

## Open, for Philipp
1. **Each weapon on its own lead** (lasers at the target, shells ahead of it). It is a fault in the pilot, and with
   it fixed the lead share becomes the most visible skill mistake (green pilots shoot where you were). It also
   makes good pilots dangerous to anything that crosses fast, lights first, which changes balance. In or out?
2. Beating superior numbers needs more than green pilots: the damage factor, class numbers, or the wing doing
   more of the work. To be decided after he has flown against cadets.

## Verdict
