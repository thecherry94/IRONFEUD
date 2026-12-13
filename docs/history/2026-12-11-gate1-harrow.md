# Harrow, gate 1: silhouette variants (2026-12-11)

**Result:** Philipp picked **D, gun shoulder** ("Let's pick D. But B is also very good design. Keep it for a new
one."). D is now `art/chassis/harrow.py` with its proportions in `MechChassis.HarrowBody`; B stays as
`art/chassis/harrow_b.py` for a future chassis; A and C are in git history (commit cf14207).

Four grey blockouts, each a different answer to "what is the heavy line mech". Same loadout on the same hardpoints
in all four (heavy cannon right arm, heavy laser left arm, arc-missile rack, chest laser left, chest machine gun
right). Build one with `tools/blender.sh --background --python art/build.py -- harrow --variant a --review`; the
comparison sheet is `tools/gate1-sheet.sh harrow ...` -> `art/out/harrow_gate1.jpg`.

Today's Harrow (block stand-in of the current chassis data): 9.7 m tall, 8.4 m wide, hips at 62 % of the height:
shorter than the mediums and the leggiest read in its class.

| | A trooper | B prow | C low line | D gun shoulder |
|---|---|---|---|---|
| Plan | upright humanoid | walker pod, reverse-knee | wide low hulk | upright, asymmetric |
| Height / width (m) | 11.2 / 10.0 | 11.3 / 9.1 | 10.5 / 10.4 | 12.0 / 9.7 |
| Hips at | 49 % | 59 % | 49 % | 47 % |
| Stance (m) | 4.3 | 4.6 | 4.6 | 4.1 |
| Heavy envelope | fits | breaks it on purpose (leggy, 8.1 m long) | fits (at its low, wide edge) | fits (at its tall edge) |
| Arms | two gun forearms | weapon pods on trunnions | short arms, oversized gun forearms | right arm is the cannon, left has a fist |
| Signature | shoulder housings wider than the chest | long sloped prow | carapace wider than tall | one huge gun arm |
| Gait work if picked | legs 9 % shorter, stance 10 % wider | new leg layout: the largest re-fit | legs 15 % shorter, stance 18 % wider | legs 8 % shorter |

## Lookalike check

Nearest franchise designs by plan and device, and what differs. None of the four uses a recognisable franchise
cockpit shape; all four keep the cockpit as a plain slit sunk into the hull.

- **A trooper.** Nearest: the genre's upright heavy troopers with a shoulder launcher and an arm cannon
  (Thunderbolt, Orion, Black Knight). Differs: no head at all, symmetrical gun forearms instead of one gun arm and
  one hand, a three-block chest with stepped side torsos, a box rack rather than a shoulder cylinder. Risk: low for
  any single design, but it is the most generic of the four.
- **B prow.** Nearest: the pod walkers with arm pods (Marauder, Timber Wolf, Mad Dog). Differs: a long flat
  glacis instead of a bulbous glazed nose, one centred rack on the rear deck instead of twin shoulder boxes, no
  dorsal cannon, pods on mid-fuselage trunnions. Risk: moderate. The family resemblance is real; twin "ear"
  launchers or a nose canopy would tip it over, so those stay out.
- **C low line.** Nearest: the wide hulks (King Crab, Dire Wolf). Differs: no claws, an angular carapace in three
  sections with a brow slit, ordinary short arms with gun forearms, a centre rack. Risk: low.
- **D gun shoulder.** Nearest: the one-big-shoulder-gun designs (Hunchback, and gun-arm heavies such as
  Cataphract). Differs: the gun is the arm itself with a long barrel, not a stubby bore in a torso hump; the cockpit
  is offset away from it; the rack balances it on the other shoulder. Risk: moderate, on the "big right-shoulder gun"
  read alone; a short fat barrel would tip it over, so the barrel stays long.

## Not judged here

Plates, panel lines, vents, paint and weapon models come after the pick (gate 2). The legs stand deeply bent because
the variants reuse the current chassis' standing pose; the pick is then checked walking in the game before any
detail goes on.
