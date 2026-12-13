# Barbican, gate 1: silhouette variants (2026-12-12)

**Result:** Philipp picked **B, carapace** ("Let's go with B now"). B is now `art/chassis/barbican.py` with its
proportions in `MechChassis.BarbicanBody` and its weapon layout in `ApplyDesign`; A, C and D stay as
`barbican_a/c/d.py`.

Four grey blockouts, each a different answer to "what is the assault: the wall". Same weapons in all four (siege cannon, heavy laser, small laser, two lasers, strike rack), shown with the real
weapon models, but each variant carries them differently (Philipp: "We need more weapon mounting slot variety"):
placement is part of the design (`MechChassis.Place`). Every variant has its own legs, feet, joints, arms and pelvis (`barbican_kit.py`). Build one with
`tools/blender.sh --background --python art/build.py -- barbican --variant a --review`.

| | A bastion | B carapace | C hammerhead | D ape |
|---|---|---|---|---|
| Plan | slab hull wider than tall | low sloped shell with an overhanging rim | wide beam with a cockpit prow | hunched, all shoulders and arms |
| Height / width (m) | 11.6 / 13.4 | 11.6 / 12.9 | 11.2 / 14.4 | 12.6 / 13.5 |
| Hips at | 46 % | 45 % | 47 % | 41 % |
| Assault envelope | fits | fits | 0.3 m under the minimum height, hips 1 % high | fits |
| Weapons | siege cannon built into the hull, low in the right side torso; lasers in the right casemate, heavy and small laser in the left | siege cannon on top of the shell over the right shoulder; a laser shroud each arm; two lasers as a chin battery | siege cannon and heavy laser in the end pods at shoulder height; two lasers under the prow, small laser on its roof | siege cannon and heavy laser low in the gauntlets; two lasers high on the shoulder humps |
| Arms | box casemates on trunnions | short arms under the rim, round gun shrouds | none: a gun pod on a drum at each end of the beam | ball shoulders, gauntlet forearms |
| Legs | round thigh, skirt plate, shielded square shin | flat plate thigh, ball knee, shin narrowing downward | two-beam thigh, I-beam shin | swelling thigh, pointed knee pad, block shin |
| Foot | round pad with toe blocks | long sled with an upturned toe | four claws in an X | cloven: two thick toes |

## Lookalike check

- **A bastion.** Nearest: the box-hull assaults (Annihilator, Awesome). Differs: casemate arms hanging from the hull
  ends, a brow slit instead of a head or a dome. Risk: low.
- **B carapace.** Nearest: the shelled wide assaults (King Crab, Stalker by its rounded hull). Differs: no claws, no
  cigar fuselage; an overhanging rim on upright legs. Risk: low to moderate on the "crab shell" read; claws or
  splayed crab legs would tip it over, so neither is used.
- **C hammerhead.** Nearest: the armless gun platforms (Stalker, Longbow by its pods). Differs: a horizontal beam
  rather than a fuselage or twin missile drums. Risk: low.
- **D ape.** Nearest: the big humanoid assaults (Atlas, Banshee). Differs: no skull head, shoulders above the head,
  forearms as large as its legs. Risk: moderate on the "broad humanoid" read; a round skull-like head would tip it
  over, so the head stays a small sunk block.

## Redesign (2026-12-12)

Philipp rejected the modelled B: "the silhouette of the updated Barbican is complete ass. It just looks weird with
this big fat rounded shoulders and flat underground." Three new variants, built from what the assault references
share and B lacked: a chest that steps down through a waist into armoured hips (never a flat underside), angular
stacked shoulder housings (no domes), a head sunk between the shoulders, legs as massive as the torso sections.

| | E warden | F hunch | G battery |
|---|---|---|---|
| Plan | upright brute, chest widening upward | forward-leaning prow with a reactor hump | wide hull, side torsos higher than the centre |
| Height / width (m) | 13.2 / 12.8 | 12.8 / 12.8 | 11.9 / 14.0 |
| Hips at | 42 % | 41 % | 45 % |
| Siege cannon | over the right shoulder, in a cradle on the side torso | built into the right side torso, high beside the cockpit | top of the right arm housing |
| Other weapons | both lasers in the right forearm, heavy and small laser in the left, rack on the left shoulder housing | lasers under the prow, a laser pod on each long arm, rack on the hump | a laser under each main gun, small laser under the turret, rack on the rear deck |
| Legs | columns with skirts and shin shields, pad feet | swelling thighs, pointed knee pads, cloven feet | two-beam thighs, I-beam shins, claw feet |

The picked variant goes into the engine line-up as a blockout before any detailing (B was picked from the grey sheet
alone).

**Result of the redesign:** Philipp picked **F, hunch** ("Let's go with F"). F is `art/chassis/barbican.py` (still the
grey blockout) with its proportions in `MechChassis.BarbicanBody`; E and G stay as `barbican_e/g.py`. The rejected
carapace model is in git history (commit 8b201b3).
