# Setting up a machine

Everything needed to continue is in the repository. What is not in git is listed here, with what works without it.

```bash
git clone git@github.com:thecherry94/IRONFEUD.git && cd IRONFEUD
git switch visual-redesign            # the working branch; docs/STATUS.md names the current one
dotnet build IRONFEUD.sln
dotnet test tests/
godot --path . --headless --import    # once after cloning, and after new assets: .godot/ is not in git
godot --path . -- --watch=lance
```

## What each kind of work needs

| Work | Needs |
|---|---|
| Logic, AI, balance, headless battles, docs | .NET SDK 10 **and** the .NET 8 runtime (the tests target `net8.0`) |
| Running the game, captures | Godot **4.7.2 .NET** as `godot` on the PATH, and a display; `tools/capture.sh` also needs ImageMagick 7 (`magick`, `montage`) |
| Rebuilding mech models | the official **Blender 5.2 LTS** from blender.org. Its default place is the one in `tools/blender.sh`; elsewhere set `IRONFEUD_BLENDER=/path/to/blender`. Distro builds are refused |
| Model review sheets, `art/roster.py` | ImageMagick 7, Python 3 |

The generated models, rig data and hit volumes are committed, so Blender is only needed to change a mech.
The scripts in `tools/` are bash and have only been used on Linux. Without a display (a cloud session) the first row
is fully available; anything Philipp has to look at needs a machine with one.

## What stays on the main desktop

Outside the repo on purpose, under `/mnt/HDD/hobbies/tools/`. On another machine say it is missing instead of
searching for it or rebuilding it unasked.

- **`ironfeud-refs/`: franchise reference images** (copyright: never in the repo). `sarna/` has the lead images
  (`img/`), game renders (`img3d/`), alternate art and some rear views (`img_all/`) and contact sheets by weight class
  (`sheets/`, `sheets3d/`); `minis/` has painted miniatures from 4-6 angles, the best source for rear, side and
  underside. The fetch scripts are beside them. Substitute: `docs/research/mech-genre/notes/mech_design_survey.md`.
- **`ironfeud-audio/`: local sound generation** (needs an NVIDIA GPU; made on 10 GB). `./tts "text" --voice bm_george
  --fx comms` is Kokoro-82M; `./sfx "prompt" --secs 1 --takes 4` is Stable Audio Open 1.0, gated on Hugging Face
  (accept the licence, `hf auth login`). Its README has the prompting guide. The game does not need it: sounds are
  synthesised in code until recordings exist in `assets/audio/<set>/`.

Git-ignored and therefore also local: `bookmarks.log` (a bookmark for another machine goes into the package file),
`art/out/` (review sheets, captures) and `.superpowers/` (old task logs).

## Switching devices

Unpushed work is invisible elsewhere. Before leaving a machine: update `docs/STATUS.md`, commit, and ask Claude to
push. On the next one: `git pull`, then start the session; `CLAUDE.md` sends Claude to the rest.
