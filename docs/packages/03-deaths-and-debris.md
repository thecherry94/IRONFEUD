# 03: mechs that fall, and wreckage that does not pop
Status: DRAFT (needs Philipp's agreement before any code)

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

## Questions for Philipp
1. Simulated topple with limp limbs (as above), or do you want a true per-limb physics ragdoll even if it is only
   for show and the wreck in the simulation lies differently from what you see?
2. Torso armour staying on as a torn wreck section with small fragments flying, arms and legs coming off whole:
   is that what you would rather see than the blocks?
3. Should a fallen wreck keep blocking and giving cover where it lies (my proposal), or may mechs walk through it?

## Verdict
