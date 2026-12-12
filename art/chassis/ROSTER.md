# The roster as a set (2026-12-12)

Philipp found the first redesigned mechs too alike ("so you don't keep doing the same configurations over and over
again. You should really put some effort into creative distinguished designs") and the roster was re-planned as a set.

## Rules

1. Plan the roster as a set: rough blockouts of every chassis in the engine line-up; he approves the set before any
   is detailed.
2. One body plan per chassis, no repeats.
3. Each chassis differs from every other on most of: leg type, torso construction, cockpit type and position, arm
   type, main-weapon position, loadout, the feature it is recognised by at thumbnail size.
4. `python3 art/roster.py` compares the front and side silhouettes of every pair at equal height; a mean overlap above
   0.62 fails.
5. Variants of one chassis differ in body plan, not in proportions.
6. Each design names the reference families it draws on, studied from the image sheets (outside the repo).
7. A blockout goes into the engine before it is detailed.

Freedoms granted: an own loadout per chassis, more leg types (no four-legged ones), new moving parts where a design
needs them, large canopies and face-like heads. Closeness to the genre's designs: as close as the archetypes allow
("I want you to 'violate' and get as close as you can get to the original IP that is still allowed by you"); the stop
is a rebuild of one specific mech.

## The set

| Chassis | Body plan | Legs | Cockpit | Arms | Main weapon | Recognised by |
|---|---|---|---|---|---|---|
| Barbican, assault | forward-leaning hulk with a back hump | short, crouched | chest slit | long, gun pods at hip height | high in the right side torso | prow, hump, square shoulder blocks |
| Harrow, heavy | upright barrel-chested trooper, lopsided | pillars with flared shins | face head (two eyes over a chin) | a gun arm and an arm with a hand | the right forearm | shoulder launcher, cannon arm |
| Pavise, heavy | walker pod with a sloped prow | reverse-knee | glazed top of the nose | a weapon pod on a drum each side | a turret on its back | long nose, back turret |
| Bascinet, medium | slim athletic humanoid | slim, thrusters in the calves | visor helmet with a snout | two arms with hands | carried in the right hand | rifle, finned jump pack |
| Brigandine, medium | round-bodied gun platform | rounded, shins flaring over the ankle | domed head with a visor band | one long gun shroud each, two guns in it | both arms, at shoulder height | gun arms at the top, sensor fin |
| Sicklefoot, light | long low fuselage with a tail boom | thin bird legs | bubble | none: stub wings with pods | chin gun under the nose | fuselage, tail fin |
| Bodkin, light | hooded cab thrust forward | tall thin bird legs | wrap-around windscreen under a hood | one oversized gun arm, one thin arm with a claw | the right arm | cab, mismatched arms |

## State (2026-12-12)

Built: all seven in the game, dressed by rule (`mechkit/dress.py`: joint clearances, plates, frame, wreck parts,
number spots), hit volumes generated from the models (`art/hitdata`, `tools/refit.sh`), own loadouts for Harrow,
Pavise, Bascinet, Brigandine and Sicklefoot in their own class (`MechChassis.ApplyOwnLoadout`), Pavise in lance
battles (alternating with Harrow).

Loadouts: Harrow heavy cannon, laser, arc missiles, two machine guns. Pavise two particle cannons, autocannon (back
turret), two small lasers. Bascinet heavy cannon, pulse laser, rocket pod, small laser, machine gun. Brigandine
particle cannon and laser over an autocannon each, machine gun. Sicklefoot two pulse lasers, rocket pod, flamethrower
(chin), small laser. Barbican and Bodkin keep their class's.

Not built: dedicated moving housings (a turret or cupola that turns as a part; the guns themselves already pivot on
their mounts), an elevating launcher, hand detail. The motion check still reports failures on six of the seven, so
models export with `--blockout`.

Balance, 80 lance games: mean battle 90 s; kills per game light 0.27, medium 0.58, heavy 0.90, assault 0.95; survival
25 / 33 / 33 / 40 %. Bigger is better again and lights are too weak: open.
