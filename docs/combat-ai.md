# Combat, damage and AI: how it works now

This is the reference for the current rules. Numbers live in the code and are named here so they can be found:
`WeaponSpec.cs` (weapons), `MechChassis.cs` (classes, chassis, loadouts), `AiPilot.cs` (pilot), `BattleSim.cs`
(battle and lance). Where this file and the code disagree, the code is right: fix the file.

How each rule came about, with every measurement, is in `docs/history/2026-12-12-combat-ai-log.md`. Read the matching
part of it before changing a rule: most were tuned against a specific failure and several obvious alternatives were
tried and dropped (list at the end).

The prototype (`reference/web-prototype/arena.html`) is the origin of the utility AI. Its numbers were tuned for
4 m/s mechs and no longer apply; its structure does.

## The battle

`BattleSim` runs the whole battle headless in plain C#: units (`MechSim` + `AiPilot` or player input), shells, beams,
missiles, damage, collision, outcome. `ArenaMap` holds the ground (`HeightField`), blocks, cover points and sight
rays. Godot only renders it (`Battlefield`). Battles are deterministic for a given map, seed and line-up.

Maps are point-symmetric through the centre, like the spawns, so neither side has a terrain advantage. No Man's Land
has a staging berm between each spawn and its trench.

## Weapons

- A chassis carries a `Loadout` of weapons on hardpoints (arms, shoulder rack, chest, centre); fire bit i = mount i.
  The player fires weapon groups (alpha or chain), the AI single weapons.
- Every weapon does full damage to its optimal range, then falls linearly to zero at its maximum range.
- Guns and racks carry ammunition. It sits in the mount's section, an arm weapon's in the side torso the arm hangs
  from. When that section is destroyed a share (`CookOffShare`) goes off into the centre torso's structure. Losing an
  arm alone cooks nothing off.
- Lasers burn for a time and apply their damage along wherever the gun points during the burn. Pulse lasers fire a
  short burst.
- Arm weapons aim along the arms' ray, which leads the torso inside a cone at a faster rate. Torso weapons follow the
  torso. Every gun pivots on its mount to hold the aim line (`WeaponGimbal`).
- Aim is stabilised (`AimStabilization`): the aim ray follows the pilot's line and only a small share of the torso's
  motion.
- Missiles: unguided rocket pod and strike rack; guided arc missiles that need a lock, climb, cruise high and dive.
  They steer on the lock's track, refreshed at `MissileTrackInterval` and extrapolated in a straight line, so a
  target that keeps turning shakes them. Point-defense turrets shoot down missiles near their mech and its neighbours.
- Specials: machine guns are weak against armour and strong against structure; flamethrower and incendiary rounds
  add heat to the target; a particle bolt ramps up over its first stretch and degrades the target's sensors briefly.

## Heat and stability

- Heat 0..1+. From 0.6 a mech runs hot: slower legs, less gun stabilisation. Own guns lock at 1. Outside heat and
  jets can push it to `ShutdownHeat`, where the reactor scrams for a few seconds. The restart flushes the coolant
  (`RestartHeat`, `CoolantFlushTime`) so a mech cannot be held in shutdown.
- Every hit drains a stability budget by damage x the weapon's impact. Drained, the aim wavers; emptied, the mech
  staggers, then refills half. Bigger classes have bigger budgets.

## Damage

- Eight sections: centre torso, two side torsos, two arms, two legs, cockpit. Each is armour over structure; the
  torso sections also have a thin rear plate. Class armour factors: `MechChassis.FittedArmour`.
- Hits strip armour first. Exposed structure degrades its section in proportion to what is left: legs limp, an arm's
  weapon cycles slower, torso heat sinks lose capacity, the cockpit's sensors blur.
- Facing (`HitFacing`) is the torso's aim direction: twisting toward a threat protects the back.
- A destroyed arm or leg passes hits to its side torso, a side torso to the centre. A side torso takes its arm with it.
- Out: centre torso destroyed, cockpit destroyed (pilot killed, frame intact) or both legs. One leg lost caps speed.
- A mech that is out goes over (`MechLocomotion.Topple`): thrown along the killing shot (centre torso), the way it
  was moving (pilot killed), or dropping on the spot (legless). The wreck blocks paths where it lies
  (`BattleUnit.Footprint`); a mech two weight classes up walks over it (`StepsOver`). Its hit volumes lie with it.
- Hit volumes are a mix: one sphere per section, shrunk to the model, with boxes fitted to the model tested on top
  (`HitVolumes`, `BodyBoxes`; both generated into `art/hitdata/` by `tools/refit.sh`). The cockpit is a very small
  sphere on purpose. The AI's sight points, target size and missile track use the torso sphere.
- Section damage lives in `MechDamage` (plain data) and can be handed to a new `MechSim`, so it persists.

## Sensors

- A pilot sees a contact when a sight line from its cockpit reaches the target's torso centre, torso top or cockpit.
  Sight and radar range scale with the target's `Signature` (smaller classes are seen later). Firing or burning jets
  shows a mech at full size for `RevealTime`.
- Lancemates share sightings: where a contact is and how it moves, not sight of it. Firing needs one's own line of
  fire; a guided lock can use a teammate's sighting.
- Scans: holding a lock on a target writes a `ScanReport` (health, heat, whether anything is exposed) into the
  lance's intel. The AI reads enemy state only from scans; an unscanned enemy, or one whose scan is older than
  `IntelLifetime`, counts as healthy.
- Marks: lights carry a designator. A completed lock marks the target for the lance: spotted, faster to lock, seen
  at full size, aimed at more precisely, preferred. The marked pilot learns where the designator is.
- ECM (Sicklefoot): degrades, never blocks. Inside its bubble enemy locks take longer, radar reaches less far, shared
  sightings arrive late, and nearby enemies learn where the jammer is.

## The pilot (`AiPilot`)

The pilot writes only `MechInput`. It thinks every `ThinkInterval` (0.35 s) and controls every physics tick.

1. **Perceive.** Contacts with position, smoothed velocity, torso facing, leg heading and last-seen time. A hit gives
   the attacker's position.
2. **Pick a target.** A utility score per contact: visible, near, in reach, the lance's call, damage it is doing to
   me, close threats, things in my rear arc, kills on offer (from scans), a ward in danger.
   - The *primary target* is kept unless another beats it by `TargetMargin`, or the primary has been out of sight for
     `SightGrace` or is out of reach, or the lance calls another. Legs and plan follow the primary.
   - The *gun target* (`FireTarget`) is the best target that can be shot while the primary cannot.
3. **Pick an action** by utility: Engage, Cool, Flank, Retreat, Search, with a commitment bonus for the current one.
   Pressing: with a clear advantage the pilot closes in and does not retreat. Retreat is a fighting withdrawal to a
   new spot every few seconds, and loses its pull some time after the last hit.
4. **Pick a destination.** Firing positions scored for line of fire from the lowest working muzzle, legs hidden
   (hull-down), range, travel and height. Cooling goes to a cover point hidden from the target; retreating picks a
   new withdrawal spot every few seconds (`RetreatDestination`). Lights use their plan for both.
5. **Control.** Steering probes headings around the destination bearing with footprint tests (`BattleSim.WalkClear`),
   sees blocks and wrecks, and keeps to the detour side it took first. Torso aim leads the target with an aim error
   that grows with own speed, heat, the target's crossing rate and damaged sensors. Fire when the reticle is on the
   target within a tolerance set by the target's size and range, with a clear line past terrain and allies, and heat
   to spare; heavy guns wait for a slow-crossing or close target.

**Personality** (`Personality`: Brawler, Balanced, Sniper) sets preferred range, heat limit, aggression, reaction
time and aim error. **Role** comes from the weight class.

**Skill** (`PilotSkill`: novice, cadet, soldier, specialist, veteran) is how good the pilot is at the craft. It
scales the aim error, the reaction time, how far off the guns may be when the trigger is pulled, the heat limit,
how soon a hit from outside its view makes it think again, how much "who is hurting me" and "who is behind me"
count in target choice, and the health at which it starts to pull back. Mistakes happen at the barrel: a round
that touches its target counts in full. A specialist is the pilot without any of this. The lead share is held at 1
for all levels (reason in `docs/packages/02-pilot-skill.md`). `BattleUnit.IncomingDamage` is separate: an open
difficulty factor on what one mech takes, set from outside, read by no pilot.

### Roles by class

| Class | Role | What it does now |
|---|---|---|
| Light | Skirmisher | Never parks; fights to the plan below. |
| Medium | Flex | Fights from firing positions and relocates when hit or after a while. Pop-up attacks with jets. Escorts a ward on call. |
| Heavy | Line | Holds a hull-down firing position; calls for help with a light on its back. |
| Assault | Anchor | The same as the heavy: the pilot treats Line and Anchor alike. |

Only the light has a plan of its own. Medium, heavy and assault share the general pilot; heavy and assault differ
only through their chassis. Their class AI is not written yet.

### The light's plan (`AiPilot.Plan`; parts switchable through `AiPilot.Doctrine`)

- Keeps its speed: the circle reverses only when coming about reaches the back sooner (`CircleSide`); throttle stays
  high through turns while the way ahead is clear.
- **Loiter:** nobody of its lance near the target: wait out at `LoiterRange` on the lance's side.
- **Harass:** the target's torso is on it and it is in the front arc: keep `Standoff`, crossing.
- **Strike:** on the flank or behind, or the target looks elsewhere: round to the back and in. Against a heavy or an
  assault the goal is the back of the legs, on the tightest circle that out-turns them. Through such a target's
  front arc it stays out at range (round first), and a lost sight line does not count as "not watching".
- **Break off:** two or more torsos on it within 280 m (one is enough while retreating), and a lancemate alive: 3 s
  away from them and toward the lance.
- Cooling and retreating use the same plan from further out.
- Prefers targets its lance is on and ones it is already behind; avoids the one watching it.

### Jump tactics (`AiPilot.Jumps.cs`, switchable through `BattleSim.JumpTactics`)

Pop-up (mediums: rise over a crest, fire, drop), vault (a lone light over a heavy or assault, landing facing its
back), traverse (jump a wall inside jet reach), dodge (hop out of a heavy shell's path), jink and bound (lights).
Lights and mediums with a guided salvo inbound run flat out and weave (`Evading`).

### The lance (`BattleSim.Coordinate`, once a second)

- **Focus call:** one enemy for the lance, scored by damage shown, how many pilots see it and whether it is marked.
  The call stands while anyone saw that enemy within the grace time, unless another beats it by `FocusMargin` (0
  switches the hold off).
- **Escorts** (`BattleSim.Escorts`): each medium has a ward (an assault first). It fights freely until an enemy
  threatens the ward, then intercepts off the ward's line of fire.
- **Support calls** (no switch): a pilot taking damage fast, or a heavy or assault with a light on its back, calls;
  the free teammate that can be there soonest (within 20 s; never an assault) comes and hunts the attacker.
- **Spotters:** a light takes an observation post for a guided-missile mech whose target nobody else sees.
- **Umbrella** (decided by the pilot, `UnderUmbrella`): a medium, heavy or assault that is locked on or has a guided
  volley inbound closes on a teammate with point defense. Only assaults carry a turret.
- Radar sharing, spotters, umbrella and marks are switchable per team through `BattleSim.Tactics`.

## Orders (`PilotOrder`, `AiPilot.Orders.cs`)

A commander (the player, a mission) gives a pilot an order with `AiPilot.Give`. An order sets where the legs go
and, for two of them, what the guns are for. Aiming, fire discipline, steering, heat and jumps stay the pilot's.

| Order | Legs | Guns |
|---|---|---|
| Free | The pilot's own plan (everything above). | Own choice. |
| Follow | A formation slot behind a leader (the slot swings with the leader's legs, damped). | Own choice, from the slot. |
| Hold | A point. Under fire, or with missiles inbound, it shifts to a new spot near the point every 2-4 s, within `DodgeRadius` (light 45 m ... assault 8 m). A light with an enemy in sight never stands. | Own choice. |
| Attack | Own plan, with that enemy as the target until it is out; then back to the order before (`Then`). The target's position comes with the order while the lance sees it. | That enemy. |
| Guard | Own plan, kept within a leash of a point; with nothing known, it patrols inside the leash. | Own choice. |
| Raze | To a firing position on a structure (straight there from afar). An enemy within 220 m, or one hurting it, is fought near the structure instead; hurt or hot, it looks after itself. | The structure whenever no enemy is in its sights. |

Pilots under Follow, Hold, Attack or Raze are not sent to a lancemate's call for help (`PilotOrder.Releases`).

## Structures and the raid (`Structure`, `RaidMission`)

- A structure is a box with hit points on one side's team. The other side's shells, beams and missiles damage it;
  it stops shots and mechs and does not block sight. Destroyed, it is rubble that mechs still walk round.
- `RaidMission` owns its `BattleSim` (step the mission, not the battle). Map `ArenaMap.Raid`: 1500 x 1000 m, not
  symmetric; start in the south-west, site A about 600 m off (a heavy and a medium on guard), site B about 750 m
  beyond A (one light). A relief lance of four comes in at the north-east edge when the clock runs out and is sent
  to the nearest raider every 5 s (it is told where they are; it does not have to find them).
- Won: both structures down and the leader standing. Lost: the leader is out. The clock ends nothing by itself.
- The leader is the player, or an AI flying a `RaidPlan` for headless runs (`MissionDiag`).

## Measuring

- Lance report (symmetric, shows class roles): `IRONFEUD_BALANCE=1 IRONFEUD_SEEDS=40 dotnet test tests/ --filter BalanceTests --logger "console;verbosity=detailed"`.
- A/B (a lance with a change against one without; the only setup that says whether a behaviour helps):
  `IRONFEUD_DIAG=1 IRONFEUD_AB=<name> dotnet test tests/ --filter BalanceDiag.Ab --logger "console;verbosity=detailed"`.
  320 battles by default, noise about ±18 wins; `IRONFEUD_AB=nothing` is the control and must come out even.
- Traces and class numbers: `BalanceDiag.LightTrace` (`IRONFEUD_SEED`, `IRONFEUD_MAP`), `Lights`, `Classes`, `Sight`.
- Skill levels: `SkillDiag.HitRates` (hit rate and damage per level on a standing and a crossing target),
  `SkillDiag.Levels` (few good against many green; battle length per level), `SkillDiag.Baseline`.
- The raid headless: `MissionDiag.Matrix` (lance compositions under both plans), `MissionDiag.Trace` (one run).
- Rules for using them are in `CLAUDE.md` ("Evidence").

## Tried and dropped (do not rebuild without a new reason)

| Idea | Why it went |
|---|---|
| Closed-loop aim that cancels torso sway | Duels lasted ~15 s at ~75 % hits |
| Leashed escort standing between ward and threat | Blocked the ward's shots once weapons were stabilised |
| Proximity fuse on arc missiles | Philipp prefers rounds that hit by flying well |
| ECM that blocks locks | The genre's mandatory pick; changed to degrading |
| Jumping every steep slope | Doubled the damage lights took |
| Hard 8 s target lock | Lance lost (80 battles, weak evidence) |
| Guns held on a target out of sight | Lance lost (80 battles, weak evidence) |
| Light ignores a nearby light that is not on it; light strikes from closer | No difference |
| Medium ducks behind cover when three enemies are on it | No difference (80 battles) |
| Firing positions chosen by reachable ground and sight lines | Lost (143-165 of 320) |

In the code on thin evidence (80 battles, no measurable effect, kept for how they look): round first, the leg-rear
goal, loiter as a single part. The 320-battle re-check was not finished.
