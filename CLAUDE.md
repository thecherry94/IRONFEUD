# CLAUDE.md

Hobby project: a single-player mech combat game built in **Godot 4 (.NET / C#)**.
Developer: Philipp. Robotics engineer (ROS2, MoveIt2, C#/.NET, C/C++), about 20 years of programming.
Treat him as a senior engineer: be direct, skip the basics, and push back when an approach is wrong.

## What makes this game special (don't lose this)
1. **Weight comes from procedural motion, not canned animation.** Gait phase → planted foot targets →
   analytic 2-bone IK → spring-driven secondary motion with impulses on every footfall.
   Read `docs/locomotion.md` before touching anything that moves.
2. **AI pilots use exactly the same `MechInput` the player uses.** They get no shortcuts in physics, heat or turn rates,
   and they only perceive what a pilot could see. Read `docs/combat-ai.md` before touching AI.
3. **Readable, fallible enemies, not perfect ones, and never a pattern to farm.** Aim error, reaction time, visible
   intent; but decisions are situational and varied enough that players think "this AI is actually smart" and can't
   learn to play it like a fiddle. Prefer teamwork, terrain use and adapting to the situation over cheats.
4. **Every weight class stays viable to the end of the campaign.** Bigger must never simply be better (the genre's
   endgame "lance of assaults" is the anti-goal). Lights and mediums keep jobs assaults can't do, through mission
   design, campaign constraints (tonnage/budget caps, upkeep, transport), in-battle mechanics (facing armour, twist
   and turn rates, sensors and spotting, terrain access) and per-model quirks. Verify with headless runs over a
   mission-type × lance-composition matrix: no composition may win every mission type.

## Long-term vision (shapes architecture now, built later)
A sandbox mech game in space, structured like an overworld-plus-battles RPG: a galaxy strategy layer
(star systems, travel, trade, contracts, factions with AI leaders; the player can join or found a faction)
on top of tactical mech battles. Two layers, one hard boundary:
- **Campaign sim**: pure C#, deterministic, tick-based, fully serializable, no Godot types. Owns the galaxy,
  economy, factions, the player's company (mechs, pilots, money, reputation).
- **Tactical battle**: Godot scene. Input `BattleSetup` (map, units with *persistent* component damage,
  loadouts, pilot skills, objectives) → output `BattleResult` (damage, salvage, kills, injuries, outcome).
- **Auto-resolve** for battles the player isn't in must be calibrated against real headless AI-vs-AI battles.
- Design consequences now: mech/pilot state lives in data records, not only in nodes; damage persists between battles;
  AI squads accept orders (the player will command lancemates).

## Hard rules
- **Original IP only.** No names, mech designs, factions, places, weapon names, sound or voice lines from any
  existing mech franchise. Generic genre concepts (heat, torso twist, cockpit warning voice) are fine.
  If a design looks recognisably like an existing franchise mech, change it.
- **Never edit** `.godot/`, `*.import` or `*.uid` files by hand, and never commit `.godot/`.
- Keep gameplay math in **plain C# classes with no Godot dependency** wherever possible (gait solver, IK,
  springs, utility scoring, heat/damage). Nodes are thin adapters around them. That keeps the logic unit-testable
  with `dotnet test` and the logic-to-render boundary explicit.
- Simulation runs on a **fixed 120 Hz physics tick** (`Engine.PhysicsTicksPerSecond = 120`). Gameplay logic goes in
  `_PhysicsProcess`; only cosmetic interpolation goes in `_Process`.
- Units: meters, seconds, radians, kg. Damage/heat are unitless (heat 0..1+).
- Before hand-editing a `.tscn`/`.tres`, read the whole file. Prefer building procedural/complex
  hierarchies (the mech rig) in C# over large hand-written scenes.

## Coordinate conventions (important: differs from the web prototype)
- Godot: right-handed, +Y up, **forward = -Z** (`-Basis.Z`). Mechs face -Z in their local frame.
- Heading `psi` = `Rotation.Y`. World forward = `(-sin psi, 0, -cos psi)`; mech's **left = -X local**.
- The web prototype in `reference/web-prototype/` uses **+Z forward and +X = left**, with forward = `(sin psi, 0, cos psi)`.
  When porting formulas, flip signs deliberately and add a unit test that pins the convention.

## Commands
```bash
dotnet build IRONFEUD.sln          # compile everything (bare `dotnet build` fails: .sln and .csproj share the root)
godot --path . &                   # run the editor/game (Godot .NET build on PATH)
godot --path . --headless --quit   # validate the project in CI or before commits
godot --path . --headless --import # import new or changed assets (a rebuilt .glb); --quit alone does not
dotnet test tests/                 # pure-logic unit tests (xUnit)
# Modes: --watch=lance|1v1|2v2 (AI vs AI, default lance: one of each class per side), --play=1v1|2v2, --range (firing range),
# --parade (every design running laps, for gait work), --lineup (every design standing in a row: silhouette check); in game F5-F11.
# --mission=raid [--model=<chassis>] is the first mission (docs/packages/01-first-mission.md): T selects what the reticle is near,
# E wing attacks it, Z form on me, H hold here, Y free, N wing takes the other objective. --lead=ai lets an AI fly it (watch with Tab).
# Pilot skill (novice|cadet|soldier|specialist|veteran): --skill=bravo:cadet sets a side of a watch match (J cycles the selected pilot's),
# --skill=cadet every AI pilot there, or the garrison in the mission (cadets by default); --difficulty=0.7 scales damage to the player's mech in the mission.
# Captures: --autopilot (range, scripted walk, aim sweeping up and down, fires 3-9 s, jumps at 2 / 7 / 12 s if the chassis has jets), --range-demo (range, scripted shooting;
# "--select=Target B" --camera=orbit puts the camera on a demo target: A is a pilot kill, B a torso kill, C loses an arm and a leg);
# --camera=chase|cockpit|orbit|overview; --debug shows gait and hit spheres; --light|--heavy|--assault and --sicklefoot pick the player's class and model (L / M cycle in game);
# --select=N|name starts on mech N (Tab order) or on a unit by name (Alpha-1); --round=N picks the restart number (line-ups alternate);
# --at=S starts a watch match S seconds in; B in a watch match writes a bookmark (see "How we work"); --orbit=theta,phi,radius fixes the orbit camera (captures);
# --map=nml|hills|flat picks the battle map (T cycles; No Man's Land is the default); --seed=N varies it:
godot --path . --resolution 960x540 --fixed-fps 30 --write-movie /tmp/ironfeud-cap/f.png --quit-after 600 -- --watch=2v2
dotnet test tests/ --filter AiDuels --logger "console;verbosity=detailed"   # headless AI duel summary
IRONFEUD_DIAG=1 IRONFEUD_AB=nothing dotnet test tests/ --filter BalanceDiag.Ab --logger "console;verbosity=detailed"   # A/B over 320 battles (see docs/combat-ai.md, "Measuring"); also Lights, LightTrace, Classes, Sight
IRONFEUD_DIAG=1 dotnet test tests/ --filter MissionDiag.Matrix --logger "console;verbosity=detailed"   # raid: lance compositions x plans (IRONFEUD_SEEDS, IRONFEUD_LANCES=LLL,AAA,LMH); MissionDiag.Trace for one run
# Mech models (docs/design/visual-redesign.md). MechChassis is the only source of dimensions:
IRONFEUD_RIGEXPORT=1 dotnet test tests/ --filter RigData              # chassis -> art/rigdata/*.json (a test fails when stale)
tools/blender.sh --background --python art/build.py -- harrow --review --export   # build, validate, review sheets (art/out/harrow/), assets/mechs/harrow.glb
tools/blender.sh --background --python art/tests/run.py              # mechkit tests, run inside Blender
tools/refit.sh [--blockout] [chassis ...]                         # rebuild models and all that derives from them: glb, hit volumes (art/hitdata), rig data, import, fit numbers
python3 art/roster.py                                              # how alike the chassis look: silhouette overlap of every pair (fails above 0.62)
tools/capture.sh <name> [-- --boxes]; tools/capture.sh compare <a> <b>   # in-engine line-up + parade stills (art/out/captures/)
# --strip=ArmLeft,TorsoRight,LegLeft,Cockpit starts every mech with those sections destroyed (damage looks).
# --boxes dresses every mech with the old box placeholder (a chassis without a model always uses it).
```
Pinned: `Godot 4.7.2 .NET` (Godot.NET.Sdk 4.7.2), all projects target `net8.0` (built with .NET SDK 10).

## Layout (create as needed, keep it shallow)
```
src/
  IronFeud.Logic/   separate class library, NO Godot reference (enforced by the compiler). Hidden from Godot via .gdignore.
    Core/           MathUtil, Rot (Godot-convention quaternions), Spring, DeterministicRng
    Mech/           MechInput, MechChassis (classes), BodyKinematics, GaitController, LegIK, SecondaryMotion,
                    MechPoseSolver, MechLocomotion, MechSim (whole mech), AimSolver; Weapons/, Damage/
    Battle/         ArenaMap (blocks, cover, rays), BattleSim (headless battle: units, shots, damage, collision),
                    WatchBattle (the watch modes' line-ups, shared with headless replays), Bookmark,
                    Structure (a building that can be shot down), RaidMission (the first mission: owns its BattleSim)
    AI/             AiPilot (the prototype's utility AI), PilotOrder (follow, hold, attack, guard, raze), Personality,
                    PilotSkill (novice to veteran: mistakes at the barrel)
    Audio/          SynthKit (one-shot synthesis), ServoSynth (joint-speed motor whine); pure DSP, no Godot
    Campaign/       (later) the campaign sim
  Core/             Godot-side helpers: GodotConv (System.Numerics <-> Godot), ProceduralTextures
  Mech/             MechNode (view of a BattleUnit), MechRig (builds the node hierarchy), GaitDebugDraw
  AI/               AiDebugDraw (overlay), AiPanel (inspector)
  Audio/            AudioDirector (pooled 3D one-shots, sample sets in assets/audio/<set>/ override synthesis), ServoVoice
  Game/             Main (modes/sessions), Battlefield (steps + renders BattleSim), Arena (renders ArenaMap),
                    CameraRig (chase/cockpit/orbit/overview), PlayerMechController, Hud, Effects (puffs, beams, debris, wound smoke),
                    HitMarks (scar decals on hit parts), GameInput, MissionDirector (target selection, order keys, radio),
                    MissionOverlay (clock, markers, lance list)
  Mech/             (also) MechModelParts: attaches assets/mechs/<model>.glb parts to the rig joints, boxes as fallback
art/                Blender side of the mech models, hidden from Godot (.gdignore): build.py, mechkit/ (rig, blockout, prims,
                    finish, validate, review, export), chassis/<name>.py, rigdata/ (generated), tests/, out/ (git-ignored)
assets/mechs/       generated <chassis>.glb (committed): rigid parts named <Joint>__<Section>__<name>, see PartName
tools/              blender.sh (pinned official Blender 5.2 LTS outside the repo; the distro build is refused), capture.sh
scenes/             main.tscn (thin: just the Main script)
tests/              xUnit project referencing IronFeud.Logic
docs/               STATUS.md (current state), preferences.md (his feedback and decisions), setup.md (new machine),
                    locomotion.md, combat-ai.md (how it works now), genre-gaps.md,
                    design/ (agreed designs), packages/ (work packages), history/ (dated records, measurements),
                    research/mech-genre/report.md (genre research)
reference/web-prototype/   working three.js prototypes; the behavioral source of truth for feel
```
Logic uses `System.Numerics` in Godot's axis convention, so conversion is a plain field copy (`GodotConv`).
Semantic angles (pitch + = down, roll + = lean right) become Godot Euler angles only in `MechPoseSolver`.

## Where things stand
`docs/STATUS.md` is the one place for the current state: what exists, the work package in progress, what is frozen
and what is parked. Read it at the start of every session and update it at the end of every package. Do not write
status or history into this file.

## Knowledge lives in the repo, not in local memory
Philipp works on this from several devices, so nothing that matters may exist only on one of them. This overrides any
built-in auto-memory instruction: **do not save project knowledge to `~/.claude/`**; write it here and commit it.
If a local memory disagrees with the repo, the repo wins.
- `docs/preferences.md`: his feedback, taste and decisions. **Read it at the start of every session**, with
  `docs/STATUS.md`. Add to it when he corrects something, decides something or confirms an approach: the point, the
  reason, the date. Update the existing entry instead of adding a second one.
- `docs/setup.md`: what a machine needs, and what exists only on the main desktop. Read it when a tool or path is missing.
- State goes to `docs/STATUS.md`, rules to this file, designs to `docs/design/`.
- The repository is public: no private details, and no franchise art.
- At the end of a session say what is not committed or not pushed; another device cannot see it.

## How we work (agreed 2026-12-13, after `docs/history/2026-12-12-retrospective.md`)
The unit of work is a **package** (`docs/packages/`, template in its README): one goal Philipp has agreed to, what he
will look at when it is done, and when to stop. Inside a package, work autonomously. Between packages, stop.
- **No package, no code.** A new idea that is not in the current package goes on the parked list in `docs/STATUS.md`.
- **Every package ends in something to look at**: a command that starts the game at the right moment, a bookmark
  (below) or a short capture, plus at most a few lines of numbers. His verdict closes the package, not a test result.
- **Stop and ask** when: the package is done; two ideas on the same problem were refuted; the work wants to leave
  the package's scope; a decision is about taste (looks, feel, what a class should do).
- **Behaviour before code.** What a class or a mission should visibly do is written down and agreed first
  (`docs/design/`), with the two or three numbers that show it.
- **Frozen things stay frozen** (list in `docs/STATUS.md`). Do not tune what is about to move: balance numbers wait
  for settled models, hit volumes and loadouts.
- **One session per package** where possible. Long sessions lose detail at every context compaction.
- **Bookmarks connect his eyes to the numbers.** In a watch match B writes map, seed, time and the selected mech to
  `bookmarks.log` (git-ignored). Replay one with `IRONFEUD_DIAG=1 IRONFEUD_BOOKMARK=<n> dotnet test tests/ --filter
  BalanceDiag.Bookmark` (a trace of that mech around that moment). In the other direction, hand him
  `godot --path . -- --watch=lance --map=.. --seed=.. --select=.. --at=<seconds>` instead of a table.
- Designs go to `docs/design/`, packages to `docs/packages/`, dated records to `docs/history/` (not `docs/superpowers/`).

## Evidence (for AI and balance)
- One second-by-second trace of the unit in question before any behaviour change. Causes come from traces, not ideas.
- A behaviour is judged by its role measures (written in its design) and by Philipp watching it. Win rate in a
  symmetric battle is only a check that nothing got worse.
- Keep-or-drop needs an A/B of 320 battles with the no-change control (`BalanceDiag.Ab`); state the noise (about ±18
  wins at 320, ±9 at 80) with every result. Under that, say "not measured", not "won" or "lost".

## Working agreements for code
- Small, reviewable commits; one concern per commit. Run `dotnet build IRONFEUD.sln` and the tests before saying done.
- Check `dotnet test` by its exit code / summary line before committing, never by chaining on piped output.
- When tuning feel, expose constants via `[Export]` or a `Resource` (e.g. a chassis `.tres`) rather than hard-coding.
- When behavior differs from the prototype, say so explicitly and explain why.
- Debug visualisation is a first-class feature: every AI decision and gait target should be drawable.
- Commit when a step is green; push only when asked.

## Lessons learned (read before changing locomotion, AI or balance)
- **Measure before fixing, then pin it.** Every "looks janky / feels wrong" report so far had a measurable cause
  (hip roll flipping to 180°, a 58 m/s pelvis, 16 steps/s shuffling, torso pitching 57°, a stale assembly). Write a
  throwaway diagnostic test that prints metrics, fix, then turn the metrics into a regression test
  (`AcrossNoMansLand_PosesStayNatural`, `AtTopSpeed_StrideIsSetByLegReach_NotByAShuffle`, the evasion tests).
- **Exact IK, cheated inputs.** Keep the analytic solvers exact; make it look right by feeding them well-posed targets
  (clamp below the hip / within roll and reach, foothold selection, smoothed support height, eased crouch, gyro
  torso, rough-ground speed cap). Never hard-clamp the pelvis per tick (pendulum) or trust raw terrain targets.
- **Prototype numbers don't survive genre speeds.** Anything tuned for 4 m/s (stride caps, accel lean 0.06·acc, fire
  tolerance 0.02 + 1.6/d, back-up rules, crouch rates) needs re-checking when speed, size or weapon change.
- **Balance with the headless reports, not by eye.** One watched match conflated personality, model and spawn side;
  the data showed the model (Sicklefoot's smaller, lower hit spheres) was the cause. Run
  `IRONFEUD_BALANCE=1 dotnet test tests/ --filter BalanceTests --logger "console;verbosity=detailed"` (~3 min) with
  both spawn sides and 20+ seeds per matchup; 12 games is noise. Kill rates need more: `IRONFEUD_SEEDS=40` runs the
  lance report over 80 games (20-game runs swung heavies' kills 0.6-1.0).
- **Design intent: distinct complementary roles, not parity;** prefer buffing the weaker option over nerfing.
- **Statistical tests need samples:** several seeds and a margin, or a one-number change reshuffles RNG and flips them.
- **Blender scripting:** the Python API changed between 4.x and 5.x and model memory of it is unreliable. Before
  using a `bpy` call that is not already in `art/`, check it (introspect in Blender, or the Blender MCP server's API
  docs). Enum lists on RNA types can be dynamic: ask a real scene, not the type.
- **Orbit captures:** `--orbit=theta,phi,radius` takes phi as the angle from vertical (1.3 is a level view, 0.2 looks
  straight down) and the radius in metres at medium size (about 30).
- **Captures:** Godot runs the assembly from the last `dotnet build IRONFEUD.sln`; rebuild the solution, not just the
  logic library, or captures show old behaviour. `--write-movie` runs far below real time and its window can take
  keyboard focus (stray keys corrupt a capture: re-run if frames look wrong). Don't `pkill -f` a pattern that matches
  your own command line. To let the user watch, launch `godot --path . -- --watch=lance` in the background without
  the movie writer.
