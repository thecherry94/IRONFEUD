# 03: mechs that fall, and wreckage that does not pop
Status: IN PROGRESS (agreed 2026-12-13: simulated topple, torso armour stays on burnt, wrecks keep blocking; a big mech may walk over a small wreck). Built; waits for him to look.

## Goal
A kill looks like a kill: the mech goes over in the direction it was hit and running, limbs limp, and lies there
as a wreck. A destroyed section tears apart instead of dropping its armour as whole blocks.

## Why now
Philipp, flying the raid (2026-12-13, two screenshots): "The armor simply popping off as block looks bad. Also the
mechs should tumble over as a ragdoll. Impulse and impact make it tumble in the direction of kill impact
especially." It is also part of "hits barely had an impact": the game does not show what a hit did.

## How it is now
- **Out:** the mech slumps on the spot over a fixed time, dropping its hips and rolling up to 0.6 rad to a random
  side (`MechLocomotion.Collapse`). The killing shot's direction, its weight and the mech's own speed play no part.
- **Section destroyed:** every model part of that section is copied, thrown outward from the torso on a ballistic
  arc with a spin, and stops dead where it first touches the ground (`Effects.Shed`). No bounce, no roll, no
  smaller pieces; a whole plate leaves as one block.

## Proposal
- **The fall is simulated in the logic library, not by the engine's ragdoll.** A wreck is still a thing in the
  battle (it blocks paths and shots), so where and how it lies must come from the same deterministic simulation
  that tests and replays run. The body topples as one rigid mass about its feet: pushed by the killing hit
  (damage x the weapon's impact, along the shot) and carried by its own speed, it tips, hits the ground, slides a
  little and settles on its front, back or side. Arms, torso twist and head go limp on the springs the motion
  system already has, and the legs buckle. That gives the ragdoll look with the project's own means (pillar 1).
- **Kinds of death read differently:** centre torso destroyed: thrown over by the hit. Pilot killed: powers down
  and falls the way it was moving. Both legs gone: drops straight onto its hull.
- **Destroyed sections:** an arm or a leg still comes off as a limb (that is the genre), but tumbling, bouncing and
  rolling to rest. Torso armour does not leave as blocks: the plates stay on as a blackened, torn wreck section,
  and what flies is a burst of small fragments with sparks and smoke.
- **Hit volumes and collision follow the fallen body**, so a wreck can be used as cover where it lies.

## Out of scope
- Falls of mechs that are not out (knockdown, tripping, getting up again): parked with "falls, melee".
- New wreck models, burn textures, fire that spreads.
- Sound beyond reusing what exists for the impact with the ground.

## Done when
Philipp watches a handful of kills (a command that starts a watch match shortly before one, for each kind of
death) and flies the raid once more.

## Stop and ask when
- The toppled pose needs joint limits or self-collision to stop limbs passing through the hull (then it is growing
  into a real ragdoll; decide how far to go).
- AI steering round fallen wrecks gets worse (wrecks are longer lying down than standing).

## Numbers that show it
- Fall direction against the killing shot's direction over 100 kills (should agree within about 45 degrees when the
  mech stood still, and lean toward its own heading when it ran).
- Time from the kill to rest (target 1.5-3 s by class: a light goes down fast, an assault slowly).

## Answers (2026-12-13)
1. Simulated topple. 2. Yes: torso armour stays on as a torn section, limbs come off whole. 3. Wrecks keep
blocking; added by him: "a big mech might walk over a wrecked small mech".

## Built (2026-12-13)

- **The fall** (`MechLocomotion.Topple`, `WreckShape`): an inverted pendulum about the feet. The push is the
  killing blow (damage x the weapon's impact over the chassis' stability budget, along the shot) plus the mech's
  own speed; it slides on with half its speed. It lands on whatever part of its hull touches the ground first
  (the corners of its fitted torso boxes), bounces once if it came down hard, and stays. The legs go over with
  the body and buckle; the arms hang toward the ground.
- **Kinds of death:** centre torso destroyed: thrown over along the shot. Pilot killed: falls the way it was
  moving (forward if it stood). Both legs gone: drops on the spot as before.
- **Wrecks in the battle:** a wreck blocks where it lies (`BattleUnit.Footprint`), not where it stood. A mech two
  weight classes up walks over a lying wreck (heavy over light, assault over light or medium); everyone else walks
  round it. Hit volumes follow the fallen body.
- **Sections:** the armour of a destroyed torso section or leg stays on, burnt black (the frame keeps its colour);
  a burst of small shards flies. Arms still come off whole. All debris now bounces and rolls to rest.
- Dust and a heavy thud when a hull lands.

Numbers (standing mech, killed by a cannon from the front): down after 1.5 s (Sicklefoot), 2.2 s (Bascinet),
2.3 s (Harrow), 2.1 s (Barbican), striking the ground at 6-10 m/s. Thrown along the killing shot in every tested
direction; a light killed at a run falls along its heading and slides on more than 3 m.

Seen in a capture, for his eye: a long-hulled light shot from the front sits back on its tail with the hull
pointing up at about 50 degrees. It is what its shape does; whether it looks right is his call.

To look at it:
- `godot --path . -- --range-demo "--select=Target B" --camera=orbit` (a light's torso kill up close; Target A is
  a pilot kill, Target C loses an arm and a leg).
- `godot --path . -- --watch=lance` and the raid.

Not done: legs do not come off (a mech still walks on a wrecked leg); no knockdown of live mechs; the assault
does not fall slower than the heavies.

## Verdict
