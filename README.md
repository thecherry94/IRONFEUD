# IRONFEUD

A single-player mech combat game in Godot 4 (.NET / C#): heavy machines whose weight comes from procedural motion,
AI pilots that use the same controls as the player, and a campaign in which every weight class keeps a job.
Long-term: a sandbox with a galaxy layer on top of the battles, in the manner of Mount & Blade.

```bash
dotnet build IRONFEUD.sln
godot --path . -- --watch=lance     # AI against AI
godot --path . -- --play=2v2        # pilot a mech
dotnet test tests/
```

- `docs/STATUS.md`: where the project stands and what is next.
- `docs/setup.md`: what a new machine needs.
- `docs/preferences.md`: design and working preferences, with their reasons.
- `CLAUDE.md`: rules, conventions, commands and how the work is organised.
- `docs/locomotion.md`, `docs/combat-ai.md`: how the two cores work.
