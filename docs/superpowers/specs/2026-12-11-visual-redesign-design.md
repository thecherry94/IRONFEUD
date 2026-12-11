# Visual redesign: modelled mechs on the procedural rig (design, 2026-12-11)

## Intent

The six chassis are thin grey box stacks. Philipp finds them "extremely crude and cartoonish" and picked the visual
redesign as the next step because it "will make the most impression to people". The person to impress is a
BattleTech / MechWarrior fan: someone who reads weight class from a silhouette, counts the weapons on a model and
notices when a joint could not work.

The motion system (gait, IK, springs) is what makes this game special and it is not touched. This project replaces
the box dressing with modelled hard-surface parts that ride on the same rig joints. The numbers that feed the
motion may change (see "What a redesign may change").

Research behind this design: `docs/research/mech-genre/notes/mech_design_survey.md` (about 700 designs surveyed),
`visual_design_language.md` (principles), `blender_harness.md` (tooling evidence), `ip_boundaries.md`.

## Goals

1. A repeatable pipeline: a Python build script per chassis, run by headless Blender, exports a glTF whose parts
   attach to the existing `MechRig` joints. Models are regenerable from the repo; nothing is modelled by hand.
2. **Tooling before design work.** The harness (pinned Blender, rig data export, build library, validation, review
   sheets, in-engine capture) is complete and proven on a plain block model before any real shape work starts.
3. Harrow (heavy) redesigned first, through two approval gates, to a standard a genre fan accepts.
4. Then the other five chassis through the same gates, one at a time.
5. Models support: whole sections visibly lost, weapons as separate models on mounts, paint as base colour +
   pattern colour + marking per mech.

## Non-goals

- Four-legged, three-legged or transforming designs.
- Skinned meshes or canned animation. Every part is rigid and follows one joint.
- A cockpit interior, a mech lab screen, per-plate armour stripping, battle-damage decals.
- UV unwrapping and baked textures in the first pass (see "Materials" for when that changes).
- Replacing the hit-volume system. Hits stay one sphere per section plus cover boxes; the numbers are retuned to
  fit the new shapes.
- Image-to-3D generators (do not fit a 10 GB card, produce one fused mesh, carry a lookalike risk).

## Anti-goals (a result that fails even if it works)

- A machine a fan recognises as a specific franchise design. Generic devices are fine; a recognisable combination
  of body plan, signature device, cockpit shape and proportions is not.
- Theme-word gimmicks ("Bull", "Castle"). Rejected before as cringe.
- "Nicer boxes": simple primitives floating near each other. This is the documented typical failure of a language
  model writing Blender code, so the process below is built to catch it.
- Detail before proportions. No plates, vents or paint on a silhouette Philipp has not approved.
- A hand-edited `.blend` as the source, or any dimension typed in two places.
- Claude's own visual judgement as the only check.

## Constraints

- Original IP only. Reference images of franchise designs stay outside the repo.
- Rig joints (from `MechRig.Build`): Pelvis; per leg LegRoot, Hip, Knee, Hock (digitigrade only), Ankle; TorsoBase
  (twist ring), Torso, Head; per arm Shoulder, Elbow. Parts are authored in the rig's medium-size units; the
  pelvis carries the chassis scale.
- Godot convention: +Y up, forward -Z, the mech's left is -X. glTF export must land in this frame with no fix-up
  rotation in game code.
- Eight damage sections: Torso, TorsoLeft, TorsoRight, ArmLeft, ArmRight, LegLeft, LegRight, Cockpit.
- Logic stays in `IronFeud.Logic` with no Godot reference. `MechChassis` remains the single source of every
  dimension: leg lengths, hip width, shoulder and elbow offsets, mount anchors, hit volumes.
- Blender 5.2 LTS, the official blender.org build, installed outside the repo. The distro build cannot load its
  colour configuration (verified), so its lit renders are wrong. Blender's Python API changed between 4.x and 5.x;
  the builder checks the bundled API docs instead of writing calls from memory.
- Never hand-edit `.import` files; generated `.glb` files are committed and imported by Godot as usual.

## Approaches considered

**A. Blender build script, parts attached to the rig (chosen by Philipp).** Blender's bevel, boolean and normal
tools give the plates-over-machinery look; the output is regenerable and reviewable in git; a rebuild takes
seconds. Cost: a new pipeline before the first good-looking mech.

**B. A richer shape kit in C# inside `MechRig`.** No pipeline and live tuning, but it means re-implementing
bevels, booleans and normal weighting by hand, and the ceiling is nicer boxes.

**C. Interactive modelling through the Blender MCP server, `.blend` files as source.** Freest for one-off shaping,
but not reproducible, not reviewable, and six chassis would drift apart in style.

A was chosen because Philipp will not edit in Blender himself, so a script can be the only source, and because
only A reaches the quality bar while keeping models in version control. The Blender MCP session is used only to
look at what the script built.

## Decisions from the conversation (Philipp, 2026-12-11)

- **Taste:** he named no favourite designs: "draw inspiration from as many designs as possible", two-legged only.
  So gate 1 offers several variants and he judges. The reference set (666 lead images, 328 game renders, contact
  sheets, the scripts that fetched them) is in `/mnt/HDD/hobbies/tools/ironfeud-refs/`, outside the repo.
- **Look:** gritty military: painted armour, bare metal joints, wear and grime.
- **Art may change gameplay dimensions**, followed by a balance re-run.
- **Body plans may change** where it helps the class read. Names, roles and loadouts stay.
- **Arms:** hands and gun forearms both exist; decided per chassis.
- Whole sections visibly lost: yes. Weapons as separate models: yes. Paint as base + pattern + marking: yes.
- He will not edit in Blender himself. Two gates per chassis. Harrow first. Official Blender build: approved.

## What a redesign may change

Open, per chassis: leg segment lengths, hip width, stance, ankle height, foot size, overall scale, plantigrade or
digitigrade legs, torso and shoulder offsets, mount anchor positions, hit sphere offsets and radii, cover boxes
(shape, position, or none), hands or gun forearms.

Fixed: the chassis name, class and role; the loadout (which weapons on which hardpoints); class speeds and
handling; the locomotion code.

Consequence: leg and scale numbers feed `FitGaitToLegs`, the IK and the locomotion regression tests, and
`HarrowBody()` records that a wider stance once broke foot placement in craters. So moving a gate-1 pick into
`MechChassis` is its own step: measure the gait first (stride, step rate, pose quality on No Man's Land), change
the numbers, re-measure, and re-pin the regression tests only where the new values are deliberately different.
A variant that cannot walk cleanly goes back to gate 1.

## Design

### Data flow

```
MechChassis (C#)  --RigExport-->  art/rigdata/<chassis>.json  --build.py (Blender)-->  assets/mechs/<chassis>.glb
      ^                                                               |                         |
      |                                                         art/out/ review sheets          v
      +---- proportions and anchors are edited here only                            MechRig attaches parts to joints
```

- **RigExport** (a small console project referencing `IronFeud.Logic`): writes one JSON per chassis with the joint
  hierarchy and rest offsets, segment lengths, foot dimensions, mount anchors with their hardpoint and weapon, hit
  spheres and cover boxes, class and scale, and a set of named poses solved by the real `MechPoseSolver` (stand,
  mid-stride left and right, run, full twist both ways, aim up and down, deepest crouch). A unit test fails when a
  committed JSON is stale.
- **build.py**: `blender --background --python art/build.py -- <chassis> [--variant X] [--review] [--export]`.
  Loads the rig data, creates an empty per joint, runs the chassis script, finishes the meshes, validates, writes
  review sheets and exports.
- **Game**: `MechRig.Build` looks for `assets/mechs/<model>.glb`. If present it attaches the parts; if not, or with
  `--boxes`, it uses the existing `Dress*` code. The box code stays until all six are modelled.
- **Off-class pairings** *(my call)*: the game can still build any body in any class (`MechChassis.Create(cls,
  model)`, the `--light|--heavy|--assault` flags, L / M cycling, range targets). Those change the loadout and leg
  lengths, so a model only fits its native class. A modelled chassis is used for its native class only; every
  off-class pairing keeps the box dressing. Whether to retire the pairings is a separate decision for later.

### Naming contract between Blender and the game

- Part: `<Joint>__<Section>__<name>`, for example `Torso__TorsoLeft__plate_upper`, `KneeL__LegLeft__cap`. The
  joint says which rig node the mesh is parented to; the mesh data is in that joint's local space, so the part's
  transform is identity. The section is one of the eight or `None`.
- A name ending in `__wreck` marks a part shown only after its section is destroyed (a stump, a stripped frame).
- Mounts: an empty `Mount__<index>` at each loadout anchor, with the hardpoint and weapon id as custom properties
  (they arrive in Godot as glTF extras).
- Pistons span two joints, so they are the one exception to "a part follows one joint": a pair of empties
  `Piston__<name>__A` and `Piston__<name>__B`, each parented to its joint, with the radii as custom properties.
  The game stretches a ram between them with the existing `AddPiston` code. Hoses and cables stay within one
  joint in the first pass. *(My call.)*
- Decal anchors: empties `Decal__<name>` on flat plates (shoulder, chest, shin), for markings.
- Weapons: one file per weapon type, `assets/weapons/<id>.glb`, origin at the mount, firing along -Z. Weapons are
  true size on every chassis, not scaled with the chassis *(my call: a fan notices a cannon that changes
  calibre)*.

### The Python library (`art/mechkit/`)

| Module | Job |
|---|---|
| `rig.py` | load rig data, build joint empties, apply a named pose |
| `prims.py` | chamfered box, sloped plate, wedge, tapered block, prism, drum, barrel, shell from a profile |
| `greebles.py` | vents, grilles, bolt rows, tube grids, pistons, hoses, lamps, antennas, handrails |
| `finish.py` | small bevel, cleanup of degenerate faces, triangulate, weighted normals, mirror |
| `masks.py` | vertex-colour masks: paint region, edge wear from curvature, cavity |
| `validate.py` | hard checks, see below; a failed check fails the build |
| `review.py` | review sheets, see below |
| `export.py` | glTF export in the game's frame with names and extras |

Construction rule: armour is separate chamfered plates with thickness, floating a little above an inner machinery
body and overlapping like shingles; plates may intersect each other freely. Booleans are used only to cut vents
and bores. No subdivision surfaces, no remeshing, no hand-built Geometry Nodes.

### Validation (asserted, not judged)

- Every part name parses; every joint has parts or is listed as intentionally empty.
- Part transforms are identity; mount empties sit on the rig data anchors within 1 mm.
- Bounding box of the standing pose against the class envelope (height, shoulder width, depth, stance width,
  legs as a share of height), with tolerances. The envelope numbers per class are set at gate 1 and recorded.
- Mesh health: no zero-area faces, no loose geometry, consistent normals, declared symmetry holds.
- Triangle budget: 80,000 per chassis without weapons, 3,000 per weapon *(my call; eight mechs on screen)*.
- Clipping: in every named pose, parts on different joints may overlap only in pairs on an allow-list (joint drums
  inside their sockets).
- Hit-volume fit: from front and side, the share of the model's silhouette covered by its section spheres and the
  share of sphere area lying outside the model. Thresholds are set on Harrow and then apply to all.

### Review sheets (for eyes)

1. **Silhouette**: black on white from front, side, back and three-quarter, at 64 px and 256 px, beside the other
   five chassis at common scale.
2. **Clay**: Workbench matcap with cavity shading, six views. Shape only, no paint.
3. **Poses**: the named poses side by side, to see clipping and how the shape moves.
4. **Hit volumes**: the spheres and cover boxes drawn over the model, with the two fit numbers.
5. **Lit**: EEVEE with the paint masks, once materials exist.
6. **In engine**: a capture script runs `--lineup` and `--parade` at a fixed camera and builds a before/after sheet.

Claude uses these to catch obvious faults. Philipp's two gates decide.

### Materials

First pass: no UVs. `masks.py` writes vertex colours (paint region: bare metal, base, pattern; edge wear; cavity).
One shared Godot shader, extending the existing painted-armour shader, reads them and takes per-mech parameters:
base colour, pattern colour, marking. Grime and scratches are triplanar. The team accent becomes the pattern colour.
Emissive lenses and glass are a second material.

Marking, first pass *(my call)*: a unit number, drawn at run time into a texture and projected with Godot Decal
nodes at the `Decal__` anchors. Insignia and hazard stripes use the same anchors later. Base and pattern colours
come from the team for now (`Battlefield.TeamAccent` supplies the pattern colour, the base is one house grey-green
per team); they move into unit data records when the campaign layer exists.

If the first chassis reads as flat plastic at gate 2, the fallback is a headless Cycles bake to one texture atlas
per chassis. That is a decision at gate 2, not built up front.

### Section loss

- Arm destroyed: the arm's parts hide, a `__wreck` shoulder stump shows.
- Side torso destroyed: its armour plates hide and its `__wreck` inner frame shows.
- Leg destroyed: armour plates hide, the frame stays (the mech is crippled, not legless).
- Cockpit destroyed: glass goes dark.

This replaces today's `SyncSectionVisibility`, which only hides arms. Debris and sparks reuse the existing effects.

### Hit volumes and balance

Art changes proportions, so `MechChassis` numbers change with it: offsets, widths, hit sphere centres and radii,
cover boxes, mount anchors. After each chassis passes gate 2, the hit volumes are retuned against the fit numbers,
the existing pose and cockpit-exposure tests are run, and the balance reports are re-run with 20+ seeds per matchup
(CLAUDE.md "Lessons learned"). Balance fixes follow the standing rule: buff the weaker side.

### The two gates, per chassis

**Gate 1, silhouette.** Three or four variants as grey blockouts, each a different answer drawn from the survey
(body plan, mass distribution, signature device, arms as hands or guns). For each variant: silhouette, clay and pose
sheets, and a written lookalike check naming the three nearest franchise designs and what differs. A variant may
override rig proportions in its own file; those overrides exist only in Blender. Philipp picks one (or asks for
another round). The pick's proportions are then moved into `MechChassis`, and the blockout is checked walking and
running in the game before any detail is added.

*(Change from what I said in chat: all variants are compared as renders; only the chosen one is put in the game,
because each variant in game would need its own chassis data.)*

**Gate 2, finished.** Plates, machinery, greebles, weapon models, paint, section loss. Shown in the in-game lineup,
the parade and a lance fight. Checked against the fan checklist:

- class is readable from the 64 px silhouette, and against the other five
- the torso reads as centre plus two sides; shoulders are housings; arms hang clear
- every mounted weapon can be found and identified on the model
- the cockpit is visible and its position matches the cockpit hit volume
- joints look like they can make the motion they make; nothing clips in the parade
- three values: dark joints, mid armour, lighter pattern
- scale cues present (rails, lamps, vents, markings)

Nothing starts on the next chassis before gate 2 passes.

## Stages

0. **Tooling.** Download and pin the official Blender 5.2 LTS build (only the broken distro build is installed); RigExport and its test; the library skeleton; validation; review sheets; glTF
   attach in `MechRig` with fallback; capture script. Proven by building Harrow as plain blocks that match today's
   proportions, importing it and seeing it walk in `--parade` with the validator green. No design work in this stage.
1. **Harrow gate 1.**
2. **Harrow gate 2**, including the shader, weapon models for Harrow's loadout, section loss, hit volumes, balance.
3. **The other five**, one at a time, order decided after Harrow. Each gets its own short plan.

The implementation plan written next covers stages 0 to 2. Stage 3 is planned after Harrow, with what it taught.

## Left to the builder

- Exact JSON schema, module internals and the review sheet layout.
- Where the Blender install lives and how the wrapper finds it (an environment variable with a documented default).
- The class envelope numbers and the validation thresholds, proposed at gate 1 and recorded in the repo.
- The primitive and greeble set beyond what Harrow needs: grow it per chassis, do not build it speculatively.

## Risks

| Risk | Answer |
|---|---|
| Shapes come out crude despite the tooling | Variants at gate 1, proportions before detail, Philipp decides |
| Claude misjudges its own renders | Asserted checks for everything measurable; renders for the rest; two human gates |
| Parts clip in motion | Named poses from the real solver, clipping check, parade capture |
| Flat plastic look without textures | Decided at gate 2 on the first chassis; bake fallback defined |
| Blender API drift, broken distro build | Pinned official build, version check in the wrapper, API docs consulted |
| New hit volumes upset balance | Retune and re-run the reports per chassis, not at the end |
| A design drifts toward a franchise machine | Written lookalike check at gate 1 |
| Scope: six chassis | One at a time; stage 3 planned only after Harrow |
