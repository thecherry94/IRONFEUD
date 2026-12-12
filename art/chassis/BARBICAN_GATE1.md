# Barbican, gate 1: silhouette variants (2026-12-12)

Four grey blockouts, each a different answer to "what is the assault: the wall". Same loadout in all four (siege
cannon right arm, heavy laser and small laser left arm, two chest lasers, strike rack), shown with the real weapon
models. Every variant has its own legs, feet, joints, arms and pelvis (`barbican_kit.py`). Build one with
`tools/blender.sh --background --python art/build.py -- barbican --variant a --review`.

| | A bastion | B carapace | C hammerhead | D ape |
|---|---|---|---|---|
| Plan | slab hull wider than tall | low sloped shell with an overhanging rim | wide beam with a cockpit prow | hunched, all shoulders and arms |
| Height / width (m) | 11.6 / 13.4 | 11.6 / 12.9 | 11.2 / 14.4 | 12.6 / 13.5 |
| Hips at | 46 % | 45 % | 47 % | 41 % |
| Assault envelope | fits | fits | 0.3 m under the minimum height, hips 1 % high | fits |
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
