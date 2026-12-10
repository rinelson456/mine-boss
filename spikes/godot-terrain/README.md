# Godot terrain spike (milestone 1)

Throwaway spike for ARC-01: deformable layered terrain (TER-01) and basic water flow over it
(WAT-01) in Godot 4.7 with C#. Not production code; see `CLAUDE.md` for the rules this spike
still follows (sim separate from view, fixed tick, deterministic, commands).

## Running

- **Play:** open the project in Godot 4.7 .NET and press F5.
  - Left mouse digs; hold to keep digging.
  - Right-drag rotates the camera; middle-drag or WASD pans; the wheel zooms.
  - Space pauses or resumes the water; 1, 2 and 4 set its speed.
- **Determinism check** (prints PASS/FAIL, exit code 0/1):
  `Godot_v4.7.2-stable_mono_win64_console.exe --headless --path . --determinism-check`
- **Dig benchmark** (opens a window; don't touch it while it runs, about 15 s):
  `Godot_v4.7.2-stable_mono_win64_console.exe --path . --dig-benchmark`

Layout: `Sim/` has no Godot dependencies (terrain, water, commands, determinism check);
`View/` reads sim state and only affects it by queueing commands.

## Performance notes

### How it is measured

`--dig-benchmark` runs the real scene with vsync off (otherwise every frame reads ~16.7 ms
on a 60 Hz screen) and water at 4x, the worst case. It warms up for 3 s, records 3 s idle,
then holds the dig button for 8 s on a cell beside the creek on a chunk border, through the
same hover/pick/repeat path as the mouse. It prints per-phase time per frame, the breakdown of
the single worst frame, main-thread allocations, and garbage collections.

Target (ARC-09): no frame over 16 ms while holding dig.

Machine: AMD Ryzen 5 5600X, RTX 3060 Ti, 64 GB RAM, Windows 10, Debug build (what F5 runs),
1280x720. Results vary a little run to run; ranges below span 2-4 runs.

### Results: holding dig, water 4x

| Stage | Worst frame | p99 frame | Avg frame | GCs in 8 s | Frames > 16 ms |
|---|---|---|---|---|---|
| Baseline | 14.6-15.6 ms | 9.4-9.5 ms | 2.7 ms | 77 | 0 |
| Preallocated buffers only | 25.8-31.8 ms when a GC lands, else 14.6 ms | 9.4-9.6 ms | 2.8-2.9 ms | 0-1 (22-28 ms pause) | 0-2 |
| + Variants disposed (commit eb464e0) | 14.4-14.7 ms | 9.4 ms | 2.6-2.7 ms | 0 | 0 |
| + water ground cache (commit de0bb51) | 14.1 ms | 7.8-8.0 ms | 2.6-2.7 ms | 0-1 (~6.5 ms pause) | 0* |

\* One of three runs had a single 139 ms frame in which every timed phase was near zero and
no GC ran, so the stall was outside the game's code (OS, driver or another process). It did
not recur.

### Phase costs (holding dig, latest)

| Phase | Avg per frame | In the worst frame | Notes |
|---|---|---|---|
| Water sim | 0.11 ms | 4.4 ms (was 5.7) | Only on tick frames: 4 water steps at 4x |
| Water mesh | 1.7 ms | 1.7 ms | Every frame: moving chunks are rebuilt to interpolate between ticks |
| Terrain mesh | ≈0 | 0.9 ms (was 1.3) | Only on ticks that apply a dig |
| Terrain apply (the dig) | ≈0 | 0.4 ms | |
| Picking | 0.08 ms | 0.08 ms | Ray-march over the height grid; there is no physics collision |
| Untimed (engine, rendering) | | ~5-6 ms | |

### What we learned

- **Digging isn't what makes the worst frame.** The worst frame is a sim tick: the water
  sim, then rendering. A dig adds roughly 1.3 ms (apply plus terrain mesh) to it.
- **Godot C# mesh updates allocate behind your back.** Each C# array assigned into a
  `Godot.Collections.Array` creates a `Variant` with a finalizable disposer. A few dozen per
  frame looked harmless at about 3.6 KB/frame, but finalizable objects survive into older
  generations, so once buffers stopped churning the rare collection paused 22-28 ms. Fix:
  create the `Variant` explicitly and dispose it right after assigning (see `SetArray` in
  `TerrainChunk` and `WaterChunk`). Lesson for production code: check per-frame allocations
  *and* GC pause time; reducing allocations alone made the worst frame worse.
- **No collision exists to optimise.** Picking ray-marches the sim's height grid, so digs never
  rebuild collision shapes. Switching to `HeightMapShape3D` would only matter once physics
  needs the terrain.
- **Spreading rebuilds over frames was not done.** The target was met without it, and capping
  water chunks at two per frame would drop each chunk's animation to ~20 Hz and bring back the
  jitter the per-frame interpolation removed.
- **Felt lag while digging is input delay, not frame drops.** A dig applies on the next
  10 Hz tick (up to 100 ms later) and repeats every 250 ms while held. Left as is: workers will
  do the digging later (JOB-01), so instant player digging is a spike-only tool.
- **Next lever if needed:** the water sim tick at 4x (4.4 ms). Options: ARC-08's reduced or
  staggered water tick, or simulating only cells near water.
