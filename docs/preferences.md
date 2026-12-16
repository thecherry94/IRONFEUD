# Preferences and decisions

What Philipp has told Claude about how he wants this game and this work to go, with the reason where there is one.
This file replaces Claude Code's per-machine memory, so every device and cloud session starts from the same knowledge.
The rules for keeping it are in `CLAUDE.md`, "Knowledge lives in the repo". The repository is public: write
neutrally, nothing private.

`CLAUDE.md` holds the rules, `docs/STATUS.md` the current state, `docs/design/` agreed designs. Only what fits none of
them belongs here.

## Working together

- **Inside an agreed package, just proceed.** Pick sensible defaults, say which, keep going; no "shall I do X next?".
  Stop for what `CLAUDE.md` lists under "Stop and ask". (2026-10-30, bounded to packages 2026-12-13 after the balance
  and AI work went in circles.)
- **Commits:** at sensible milestones without asking; not one per tiny change, not one huge one at the end. Push only
  when asked.
- **He judges by watching the game run in real time.** When he wants to look, start the mode in the background without
  the movie writer and name the useful keys (Tab, F4, O slow motion, P pause). Movie captures are for Claude's checks.
- **Blunt feedback means a real, measurable problem.** Measure it; don't argue. Explanations backed by numbers work.
- **Name gaps plainly.** After research or a phase, list every core system of the genre that is missing or simplified,
  and what it costs, before proposing content. (2026-11-02: side torsos were missing; the research had noted it, but it
  was filed as a later refactor instead of being said. The bar is the heart and soul of the genre with his own spin.)
- **Research thoroughly before building a system,** from more than one source. If a page refuses a direct fetch, open it
  in a browser (Claude in Chrome, where available), and tell research subagents to do the same.
- He welcomes AI ideas and brainstorming together.

## Game feel and balance

- **Speeds follow the genre:** lights 100-150 km/h, mediums 60-100, heavies 50-70, assaults 30-50. Early builds at
  15-32 km/h were far too slow for him.
- **Roles, not parity:** lights skirmish and evade (the faster, the harder to hit), mediums reposition and carry one
  hard hitter, heavies carry more big guns, assaults can one-shot a light if a shot fully lands.
- **Lights scout, flank from behind and annoy.** Little damage, but steady poking at the back eventually breaks it. They
  must not brake hard to change direction in the middle of a flank. Judge them by time at speed, share of damage into
  rear armour and survival, not by kills. (2026-12-12)
- **No endgame drift to all-assault lances.** Never propose progression where bigger is strictly better.
- **Buff the weaker option** rather than nerf the stronger.
- **Difficulty:** losing to the AI felt challenging but fair (2026-11-01). Don't weaken the AI unprompted; difficulty
  belongs to pilot skill and the damage factor (`docs/packages/02-pilot-skill.md`).
- **Aim:** unstabilised gun wobble was punishing; weapons are gyro-stabilised.
- **AI order:** a really smart AI for each weight class first, one class at a time and measured; specialists (for lights:
  scout, flanker, support) later as a layer on top. (2026-12-12; frozen until a package says otherwise.)
- **Animation:** the middle between real IK and shortcuts: exact solvers, cheated inputs.

## Sound

- Lasers: burning lasers, pulse lasers, later beam lasers, with a deep, satisfying sound rather than a "pew".
- Claude cannot hear audio: make several takes, let him pick by ear, commit only processed picks to `assets/audio/`.
- Generated footsteps were rejected (they sounded like drums). The plan: a synthesised low hit plus texture layers.
- The first voice tried for the cockpit (Kokoro `af_heart`) sounded like an office announcement to him.

## Mech design

The roster rules and the freedoms he granted are in `art/chassis/ROSTER.md`. Beyond them:

- **The motion is what he likes; the box look was a placeholder.** Models are rigid parts on the procedural rig: no
  skinning, no canned animation.
- **The bar:** a fan of the genre should be impressed. Two-legged designs only for now.
- **No one-word gimmick themes** (yoke, castle, beetle: rejected 2026-11-02). Start from proportions, mass
  distribution, dark legs under a light chest, big / medium / small shapes, weapons built into the body and a strong
  face. Judge the silhouette at 64 px first and detail last. Heavies must not look like mediums on stilts.
- **Every chassis gets its own components.** Legs, feet, joints and arms reused at another scale were noticed at once.
- **Vary weapon placement deliberately:** arm, over the shoulder, side torso high or low, chin, back. When a system
  constraint narrows the designs (the five fixed hardpoints did), say so.
- **Design the underside and the torso-to-hip transition.** A rounded hull on a flat plate was rejected.
- **Variants, then his pick, works as a process,** but a grey blockout pick is no guarantee: show it in the engine, in
  the line-up beside the others, before detailing it. Look at reference sheets while designing, not only at notes.
- **Current shapes are provisional** and will be reworked several times (2026-12-12). Keep rework cheap: generate hit
  volumes, plates and detail from the model, and don't sink hand work into a design he has not called final.
- **Closeness to existing designs:** he wants it as close as is allowed. The original-IP rule in `CLAUDE.md` still
  stands: use archetypes and their typical features freely, never rebuild one specific mech.
- **Kept for a future chassis:** `art/chassis/harrow_b.py` (sloped prow on reverse-knee legs) is a design he liked. Do
  not delete it.
- **Favourites:** on 2026-12-11 he named none ("as many designs as possible"). On 2026-12-13 he was asked again, for
  the blockouts he finds better but still "meh"; that question is open in `docs/STATUS.md`. Remind him at the end of a
  package or when models come up, until he has answered.
