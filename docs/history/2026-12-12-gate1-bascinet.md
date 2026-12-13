# Bascinet, gate 1: silhouette variants (2026-12-12)

**Result:** Philipp picked **B, jumper** ("Let's go with B"), after asking for each variant to get its own leg
design ("the leg meshes are almost identical at different scales"). B is now `art/chassis/bascinet.py` with its
proportions in `MechChassis.BascinetBody`; A, C and D stay as `bascinet_a/c/d.py`.

Four grey blockouts, each a different answer to "what is the medium that jumps in with one hard-hitting gun". Same
loadout on the same hardpoints in all four (heavy cannon right arm, laser left arm, strike rack, chest small laser
left, chest machine gun right), shown with the real weapon models. Build one with
`tools/blender.sh --background --python art/build.py -- bascinet --variant a --review`; the comparison sheet is
`tools/gate1-sheet.sh bascinet ...` -> `art/out/bascinet_gate1.jpg`.

Today's box Bascinet: about 10.3 m tall, hips at 55 % of the height.

| | A soldier | B jumper | C brawler | D gunner |
|---|---|---|---|---|
| Plan | upright humanoid with a head | long-legged, V torso | hunched barrel, no head | gun arms on shoulder drums |
| Height / width (m) | 10.35 / 6.80 | 10.51 / 6.70 | 9.15 / 7.75 | 9.88 / 7.35 |
| Hips at | 51 % | 53 % | 52 % | 53 % |
| Stance (m) | 3.1 | 2.9 | 3.6 | 3.2 |
| Medium envelope | fits | fits (tall, narrow edge) | fits (low, wide edge) | fits |
| Arms | left fist, right gun forearm | two slim arms with fists, guns slung under | two heavy gun pods, no hands | the guns themselves, no elbows |
| Jump jets | pack on the back | two tall nacelles over the shoulders | stubs under the back | in the flared calves |
| Signature | helmet head between square pauldrons | the nacelles, the top of the outline | chest thrust forward over the hips | a T from the front |
| Gait work if picked | legs 6 % shorter | legs as long as today | legs 17 % shorter, stance 13 % wider | legs 7 % shorter, heavy shins |

## Lookalike check

- **A soldier.** Nearest: the genre's humanoid medium troopers with an arm cannon (Centurion, Enforcer, Griffin).
  Differs: no shield arm, a jump pack, a rack beside the head rather than a shoulder cylinder. Risk: low for any one
  design, but the most generic of the four.
- **B jumper.** Nearest: the jump-capable mediums with a pack or shoulder launcher (Wolverine, Shadow Hawk, Phoenix
  Hawk). Differs: two symmetric jet nacelles instead of one shoulder gun or winged pack, no hand-held rifle.
  Risk: low to moderate; a single over-shoulder cannon would tip it toward Shadow Hawk, so the gun stays on the arm.
- **C brawler.** Nearest: the hunched no-head mediums (Hunchback, Nova). Differs: no shoulder-mounted main gun, the
  cannon is an arm pod; symmetric pods rather than clustered forearm lasers. Risk: moderate on the barrel-torso read.
- **D gunner.** Nearest: the gun-arm designs (Blackjack, Rifleman, JagerMech). Differs: one long cannon and one short
  laser, not paired barrels; a low turret head, no radar dish; guns at chest height, not over the shoulders.
  Risk: moderate; paired over-under barrels or a dish would tip it over, so neither is used.

## Not judged here

Plates, panel lines, paint and detail come after the pick. The legs stand deeply bent because the variants reuse the
current chassis' standing pose; the pick is checked walking in the game before any detail goes on.
