# Retrospective, 2026-12-12: after the roster blockouts

Written when Philipp stopped the session: "I think we kinda went in circles and maybe a little bit the wrong path
after the visual redesign." This is the record of what worked, what did not, and what to change. It is input for the
discussion about direction, not a plan.

## What happened

The session began as the visual redesign (one modelled chassis, then the roster re-planned as a set of seven
blockouts). From "fix the balance first" it turned into balance tuning, then into AI behaviour for lights, then target
selection for all classes, then handling and loadout changes for assaults, then per-class diagnostics and firing
positions. Each step followed from the one before; nobody decided to leave the redesign. The models are still
blockouts, and no class AI is finished.

## What worked

- **Measuring before changing.** Every real fix came from a number or a trace, not from an idea:
  lights below half speed 49 % of a fight; 70 % of target changes caused by one think without line of sight; the lance's
  focus call changing 11 times a minute; a light running in head-on after losing sight of its target.
- **Second-by-second traces of one unit.** They found the causes the averages hid (the light stopping to cool in
  front of an assault; the head-on run; target flip-flopping). Three traces were worth more than several aggregate runs.
- **A/B duels instead of symmetric reports.** A lance with the change against a lance without it is the only setup
  that says whether a behaviour helps. The symmetric lance report cannot.
- **The parallel harness** (`BalanceDiag.Ab`): 320 battles in under three minutes, a no-change control that comes out
  exactly even. It should have existed before the first AI change.
- **Changes with large, clear effects:**
  - the lights' plan as a whole (survival 53 % vs 28 %, kills 0.68 vs 0.28 against the old light, 40 games);
  - no timer reversals and holding the throttle through turns (reversals 19 -> 12.5 a minute, damage 114 -> 132);
  - primary target plus opportunity guns (target changes 13 -> 6-8 a minute at level results);
  - per-class armour factors and the small-weapon buff (kills per class evened out).
- **Pipeline work from earlier in the session** held up: hit volumes generated from the models, dressing by rule,
  `tools/refit.sh` as one rebuild command, the roster silhouette check.
- **Philipp's observations were right every time** and pointed at real causes: lights slowing down from direction
  changes, erratic target switching, lights running straight in. Watching a match found problems faster than my reports.

## What did not work

- **Deciding on samples that were too small.** At 80 battles the noise is about ±9 wins. I called results like
  35-43 "lost" and 45-34 "won" and built on them. Several verdicts in `docs/combat-ai.md` from this session are
  therefore weaker than they read: the hard target lock, guns held on an unseen target, the single parts of the
  light's plan, round-first, the leg-rear goal, the medium's duck. The 320-battle re-check of five of them was cut
  off unfinished.
- **Guessing at causes.** Refuted or without measurable effect: ignoring a nearby light, striking from closer, the
  leg-rear goal, the hard lock, the medium's duck, firing positions by reachable ground and sight lines. Six ideas, each
  built, run and removed or left in on thin evidence. Most were plausible; none came from a trace.
- **Optimising a number that was not the goal.** I chased the share of rear damage for lights through three
  experiments before Philipp said the distraction is the value. Later I treated "target in sight" as a problem to
  fix when it is largely structural (both sides use cover; all classes sit at 40-50 %).
- **No definition of done.** "A really smart AI for each weight class" had no agreed description of what each class
  should visibly do, so there was nothing to stop at. The light's plan is the only one written down, and I wrote it
  while implementing it.
- **Win rate in a symmetric 4 v 4 is a poor judge of what the game needs.** It rewards whatever kills fastest. The
  design pillars ask for readable, fallible, varied pilots and for every weight class to have a job. Several
  behaviours that looked right (staying on a target, ducking, holding a line) were judged by whether the lance won.
- **Tuning on provisional ground.** Balance and AI were tuned on blockout models with provisional hit volumes and
  loadouts that are not final (two chassis have none of their own), on two small symmetric maps, with no missions.
  The roster will be reworked several times; hit volumes and weapon placement move with it, and so do these numbers.
- **Scope drift without a checkpoint.** I never stopped to ask whether AI work was the right thing to be doing after
  the redesign. A long autonomous run made that worse: many background simulations, long status messages, little
  that could be looked at.
- **Reporting.** Too many interim numbers, too few things to watch. A verdict from Philipp needs a match that shows
  the behaviour, which I offered once.

## Where to improve

1. **Decide the direction before the next change.** Open question for the discussion: go back to the visual redesign
   (detailing chassis one at a time, as planned), or deliberately do gameplay first, and if so on what footing.
2. **Describe each class before coding it.** A short spec per weight class: what it does in a fight, what a player
   should see it do, what it must never do, and which two or three numbers show it. Agreed first, then built.
3. **Judge AI by the right measure.** Role measures per class (for a light: speed kept, attention drawn off the lance,
   survival; for an assault: damage on what it faces, how long it holds) plus Philipp watching a match. Win rate only
   as a check that nothing got worse.
4. **Fixed evidence rules.** No keep-or-drop decision under 320 battles; always run the no-change control; state the
   noise with every result; one trace before any behaviour change.
5. **Stop after two refuted ideas on the same problem** and bring it to Philipp instead of trying a third.
6. **Do not tune what is about to move.** Balance numbers wait until models, hit volumes and loadouts of the chassis
   involved are settled; AI work that depends on maps and missions waits for at least one mission type.
7. **Smaller steps with something to look at.** One behaviour, one short capture or live match, one verdict.
8. **Finish the cut-off re-check** (focus, light plan, round first, leg rear, loiter at 320 battles) before building
   on any of them, and correct `docs/combat-ai.md` where a verdict does not hold.

## State at the stop

- Branch `visual-redesign`; everything is committed and pushed with this note.
- In the code and believed solid: target focus (margin, lance call, opportunity guns), the lights' plan, no timer
  reversals, per-class armour, small-weapon buff, slower heavies and assaults with the assault's second gun.
- In the code on thin evidence: round-first, the leg-rear goal, loiter as a single part.
- Removed: hard target lock, guns on unseen targets, medium duck, sight-line firing positions, two light ideas.
- Not started: class AI for mediums, heavies and assaults; pilot skill levels; the value of a light's distraction at
  lance level; any model detailing beyond blockouts.
