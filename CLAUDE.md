# Mine Boss — project guide for Claude

Mine Boss is a serious, historically grounded mining management sim. The player starts as a lone
prospector in 1849 and grows into a mining company by about 1910. The player never controls an avatar: they
designate work, design the mine and manage people; sims carry out the work.

The top-level design reference is `docs/design/game-design.md` (what the game is and why: pillars, core loop, tech
tree unlocks, pacing, fun gates); `docs/design/tech-tree.md` covers technologies by era and the gold market.
The full spec is `docs/requirements.md`. Requirement IDs (ARC-02, WAT-03, ...) come from it. The task list lives in
the Mine Boss Project Tracker sheet. Reference requirement IDs in commit messages and PR descriptions.

## Current phase

Milestone 3: one sim, one job. Sim, job queue, pathfinding, dig and pan designations (SIM, JOB-01 to JOB-06,
PTH-01 to PTH-03). Exit: the prospector digs a designated pit and pans it.
Time uses two clocks (TIM-01): sims and jobs run on the steady work clock; the calendar only moves the date.
Done: milestone 1 (engine Godot 4 C#, ARC-01; 3D terrain view, UI-01) and milestone 2 (simulation core,
ARC-02 to ARC-07, DEV-01).
Spike code lives in `spikes/` and is throwaway. Do not build production systems in `spikes/`.

## Architecture rules (do not break these)

1. **Simulation is separate from rendering.** All game state lives in the sim library (`src/MineBoss.Sim/`, no Godot
   dependencies). The view layer (the Godot project in `game/`) only reads sim state. View code never writes to sim state.
2. **Fixed tick, deterministic.** The sim advances in fixed ticks. Same seed + same commands = same result.
   - Use the project's seeded RNG per system. Never use the engine's global random or system time in sim code.
   - No dependence on frame rate, dictionary iteration order or floating-point values that drift between runs.
3. **Player actions are commands.** Every player action (designate, build, hire, sell) is a command object queued
   into the sim. No UI code calls sim methods directly.
4. **Content is data.** Tools, machines, materials, jobs, prices, events and eras are defined in `data/`, not in
   code. Adding a new machine should need no code change.
5. **Saves are versioned.** Any change to saved state bumps the save version and adds a migration.

## Code conventions

- Sim code has no engine scene/node dependencies where avoidable, so it can run headless in tests.
- Small, focused files. One system per file (`TerrainSystem`, `WaterSystem`, `JobSystem`).
- Name things after the mining domain: pay streak, overburden, bedrock, sluice, claim, tailings.
- Comment *why*, not *what*.

## Testing

- Every sim system gets unit tests. Run them after every change, before saying a task is done.
- Determinism test: run N ticks twice from the same seed and commands; state hashes must match.
- Balance changes are checked with the headless sim run (BAL-02) once it exists.

## How to work with me (Riley)

- I work evenings and Saturdays, so keep each session's work small and finishable.
- Before a large change, give a short plan and wait for my go-ahead.
- If a requirement looks wrong or two requirements conflict, say so instead of quietly working around it.
- At the end of a task, tell me which tracker task(s) and requirement IDs it covers.

## Out of scope for V1

Multiplayer, underground/hard-rock mining, hydraulic mining, buildable towns, combat, consoles.
This is V1 only, not never: hydraulic, hard-rock and underground mining ship in the full game (all four eras;
see `docs/design/tech-tree.md`).
Keep the architecture open to them (especially commands, ARC-04), but do not build them.
