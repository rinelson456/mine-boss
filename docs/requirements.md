# Mine Boss — Software Requirements Outline

**Master copy (since 2026-12-10):** this file is the source of truth for the spec. The Word document it was converted from is no longer updated.

**Design documents:** [Game design document](design/game-design.md) is the top-level design reference (what the game is and why: pillars, core loop, tech tree unlocks, pacing, company town, fun gates). [Tech tree and gold market](design/tech-tree.md) covers eras, technologies, water rules and the gold price model (decided 2026-12-11).

Dec 3, 2026 · @Riley

## Overview

Mine Boss is a serious, historically grounded mining management sim: the player starts as a lone prospector in 1849 and grows into a mining company by around 1910. The player never controls an avatar directly. They designate work, design the mine and manage people, and the sims carry out the work.

**Design pillars**

-   **The ground is the puzzle:** gold sits where physics puts it, and reading terrain is the core skill.

-   **Water is the logistics game:** ditches, flumes and dams routed across terrain the player can reshape.

-   **Scale changes the job:** the player moves from directing one prospector to managing crews, foremen and claims.

-   **Labor gates technology:** each piece of equipment needs a crew to run it, so growth takes both money and people.

**Requirement tags**

-   **V1:** needed for the vertical slice (one creek valley, solo prospector through a small sluice crew).

-   **Later:** needed for the full game; the architecture must allow it, but it is not built for V1. Later items ship in the full game, which includes all four eras (placer, hydraulic, hard rock, industrial).

**Out of scope for V1:** multiplayer, underground and hard-rock mining, hydraulic mining, towns as a buildable system, combat, consoles. This is V1 only: hydraulic, hard-rock and underground mining ship in the full game.

**Out of scope for the full game:** chemical pollution from mercury and cyanide. Both are modelled only as costs and recovery upgrades; water quality covers sediment only (WAT-11).

## Architecture and technical foundations

The simulation runs as a deterministic, fixed-tick core that never depends on rendering. Content is defined in data files, so new eras, tools and maps are added without code changes.

-   **ARC-01 (V1):** Engine: Godot 4 (C\#), decided 2026-12-10 by the milestone 1 spike on deformable terrain and water. Unity was the alternative.

-   **ARC-02 (V1):** The simulation runs on a fixed tick (for example 10 ticks per game-second at 1x) and is fully separated from rendering. The view layer reads simulation state and never writes to it.

-   **ARC-03 (V1):** Simulation is deterministic: same seed plus same inputs gives the same result. Seeded random number generators per system, no floating-point drift in saved state.

-   **ARC-04 (V1):** Player actions enter the simulation as commands (designate, build, hire, sell). This keeps undo, replays, testing and future multiplayer possible.

-   **ARC-05 (V1):** Entity data uses a component or ECS-style model (position, inventory, job, skills) so sims, machines and structures share systems.

-   **ARC-06 (V1):** All content definitions (tools, machines, materials, jobs, eras, prices, events) live in versioned data files (JSON or Godot resources), loaded at startup.

-   **ARC-07 (V1):** Save and load the full simulation state, with a save-format version number and migration path.

-   **ARC-08 (V1):** Heavy systems (water, pathfinding) can run on a reduced or staggered tick so speed 3x stays smooth.

-   **ARC-09 (V1):** Performance target: 60 fps at 1x and 3x speed on a mid-range PC (GTX 1060 / RX 580 class) for a V1 map with 15 sims.

-   **ARC-10 (Later):** Performance target for the full game: 200+ sims and several active claims at 3x speed.

-   **ARC-11 (Later):** Mod loading from a user folder using the same data format as the base content.

## Core simulation

Terrain, geology and water are the three systems the rest of the game depends on; they must be built and tested first.

### Terrain and excavation

-   **TER-01 (V1):** Heightmap terrain with layered material columns per cell (topsoil, overburden, gravel, pay streak, bedrock), each with depth and properties.

-   **TER-02 (V1):** Excavation removes material layer by layer at a rate set by tool, worker skill and material hardness.

-   **TER-03 (V1):** Removed material becomes a tracked quantity (hauled, processed or dumped), never deleted.

-   **TER-04 (V1):** Spoil and tailings piles change the terrain where they are dumped, with a maximum slope (angle of repose).

-   **TER-05 (V1):** Terrain edits update pathfinding, water flow and rendering incrementally, only for the cells that changed.

-   **TER-06 (Later):** Slope stability: steep pit walls can slump or collapse.

-   **TER-07 (Later):** Underground voxel or chunked model for shafts, drifts and stopes.

### Geology and gold deposition

-   **GEO-01 (V1):** Each map generates a hidden gold distribution from seeded rules: concentrations on bedrock, inside stream bends, behind obstructions and in old (bench) channels.

-   **GEO-02 (V1):** Gold is stored per cell as grams per unit of material, by form (fine dust, flakes, nuggets), which affects recovery.

-   **GEO-03 (V1):** The true distribution is never shown; the player only sees results from samples and processing.

-   **GEO-04 (V1):** Visible surface clues (gravel bars, exposed bedrock, quartz float) correlate with hidden deposits.

-   **GEO-05 (Later):** Lode deposits (veins in quartz) with grade, width and dip for hard-rock mining.

-   **GEO-06 (Later):** Other minerals (silver, copper) for later maps.

### Water and hydrology

-   **WAT-01 (V1):** Simplified grid-based flow simulation: water follows terrain, pools in low areas and drains through channels.

-   **WAT-02 (V1):** Creeks have a seasonal flow rate (high in spring runoff, low in late summer).

-   **WAT-03 (V1):** Player-built ditches carry water along a set path with a flow capacity based on width and grade.

-   **WAT-04 (V1):** Equipment (rocker, sluice) needs a minimum water supply to operate, and output scales with supply.

-   **WAT-05 (V1):** Pits below the water table flood and must be drained or abandoned.

-   **WAT-06 (Later):** Flumes, dams, reservoirs and headgates.

-   **WAT-07 (Later):** Water rights: other claims upstream and downstream compete for flow.

-   **WAT-08 (Later):** Pumps for underground workings.

-   **WAT-09 (Later):** Head and pressure: water dropped from a higher point delivers pressure to monitors and turbines, computed from the height difference along a pipe or penstock. Monitor cutting rate and turbine power scale with head and flow.

-   **WAT-10 (V1):** Groundwater: a water table under the terrain. Workings dug below it take on seepage and flood unless pumped or drained (needed by WAT-05; underground workings use the same model later).

-   **WAT-11 (Later):** Sediment transport: water carries debris and tailings, deposits it where flow slows and raises creek beds over time (TER-04 extended to water). Water quality is clean or muddy, from sediment only; downstream claims and farms react to debris.

See the [tech tree design](design/tech-tree.md#how-technology-interacts-with-water) for what each technology draws, returns and adds.

### Time and seasons

-   **TIM-01 (V1):** Two clocks (decided 2026-12-11). The **work clock** drives sims, jobs, water and machines at the same steady, readable pace in every era. The **calendar** only moves the date (seasons, historical events, technology arrivals), at a speed set per era window: 1849–1853 placer, 1853–1860 hydraulic, 1860–1887 hard rock, 1887–1910 industrial, each sized to take about 11 hours of play at 1x. Sims never speed up because years pass faster. Wages, food and fuel are charged per work shift, not per calendar day, so a fast calendar can't bankrupt the player. Calendar paces are data. See [Pacing](design/game-design.md#pacing).

-   **TIM-02 (V1):** Speed controls: pause, 1x, 2x, 3x. Players can issue orders while paused.

-   **TIM-03 (V1):** Daylight: work happens in day shifts, with sims resting at night.

-   **TIM-04 (V1):** Winter reduces or stops placer work (frozen ground, no water flow).

-   **TIM-05 (Later):** Weather events: floods, drought, early snow.

## Agents and the work system

The player never moves a sim directly: they create work, and sims claim and complete it. The job system is the heart of the game's code and should scale from 1 sim to 200 without redesign.

### Sims

-   **SIM-01 (V1):** Each sim has a name, skills per job type (digging, panning, carpentry, hauling), stamina, and a current state (idle, travelling, working, resting).

-   **SIM-02 (V1):** Skills improve with use; skill affects work speed and gold recovery.

-   **SIM-03 (V1):** Needs: food and rest. Unmet needs reduce work speed, and hired sims eventually quit.

-   **SIM-04 (V1):** The player's own prospector is a sim with no wage who cannot quit.

-   **SIM-05 (V1):** Each sim carries a limited inventory (tool in hand, load being hauled).

-   **SIM-06 (Later):** Reliability traits: hard worker, drinker, thief, ambitious (asks for raises).

-   **SIM-07 (Later):** Injuries and sickness that take sims off work for a time.

### Work orders and designations

-   **JOB-01 (V1):** The player creates work by designating areas or placing orders: dig zone, test pit, ditch route, stockpile, build site, haul.

-   **JOB-02 (V1):** Each designation generates one or more jobs in a central job queue.

-   **JOB-03 (V1):** Jobs have a priority (1 to 5) that the player can set per designation.

-   **JOB-04 (V1):** Sims choose jobs by priority, then by skill match, then by distance.

-   **JOB-05 (V1):** A sim reserves a job and its materials or tools while working, so two sims never take the same task.

-   **JOB-06 (V1):** Jobs can be blocked (missing tool, no water, flooded) and show the reason to the player.

-   **JOB-07 (V1):** Per-sim work assignments: the player can allow or forbid job types for each sim.

-   **JOB-08 (Later):** Crews: a group of sims assigned to one machine or area as a unit.

-   **JOB-09 (Later):** Foremen who run a crew and an area automatically under player-set policies (shift length, priorities, safety).

### Pathfinding and movement

-   **PTH-01 (V1):** Grid or navmesh pathfinding over terrain that changes, with slope limits and water blocking movement.

-   **PTH-02 (V1):** Paths rebuild only for the region a terrain edit touched.

-   **PTH-03 (V1):** Travel to town takes real game time, so supply runs have a cost.

-   **PTH-04 (Later):** Roads, trails and wagons that speed up hauling.

-   **PTH-05 (Later):** Hierarchical pathfinding for large maps and 200+ sims.

## Mining and processing

Every piece of equipment is defined by its throughput, water need, crew size and recovery rate, so moving from pan to sluice is a real tradeoff and not just a bigger number.

### Prospecting and sampling

-   **PRO-01 (V1):** Test pit job: digs to a chosen depth and records the material layers found.

-   **PRO-02 (V1):** Pan sample job: pans a set amount of material and reports the gold recovered (grams and form).

-   **PRO-03 (V1):** Sample results are saved to a map layer the player can view (see the overlays in Player interface).

-   **PRO-04 (V1):** Sample results include realistic noise; one sample can mislead, several give confidence.

-   **PRO-05 (Later):** Assay of rock samples for lode prospects; churn or drill sampling.

### Equipment and recovery

-   **EQP-01 (V1):** Each tool and machine is defined in data: material throughput per hour, minimum crew, optimal crew, water need, recovery rate by gold form, build cost, upkeep.

-   **EQP-02 (V1):** V1 equipment: pick, shovel, pan, rocker, sluice box. Long tom optional if time allows.

-   **EQP-03 (V1):** Recovery is below 100%. Fine gold escapes at higher throughput, and the lost gold stays in the tailings.

-   **EQP-04 (V1):** Machines run only when they have their minimum crew, water and feed material; output scales between minimum and optimal crew.

-   **EQP-05 (V1):** Clean-up: a job that collects concentrate from the sluice, which is then panned down to gold.

-   **EQP-06 (V1):** Tools wear and need repair or replacement.

-   **EQP-07 (Later):** Hydraulic monitors, stamp mills, arrastras, amalgamation, cyanide process, steam shovels, hoists, pumps.

-   **EQP-08 (Later):** Re-processing old tailings with better technology.

### Construction and blueprints

-   **CON-01 (V1):** The player places blueprints for structures (rocker stand, sluice, ditch, tent, cabin, stockpile).

-   **CON-02 (V1):** A blueprint shows its cost, required materials and labor estimate before it is confirmed.

-   **CON-03 (V1):** Construction jobs need materials delivered to the site (lumber, nails, canvas).

-   **CON-04 (V1):** Ditch routes are drawn as a path; the tool shows grade along the route and warns where water will not flow.

-   **CON-05 (V1):** Structures can be cancelled, deconstructed or moved, with partial material refund.

-   **CON-06 (Later):** Flumes on trestles, dams, headframes, mills, rail spurs.

## Economy and operations

Money and labor are the two constraints on growth: every hire, tool and claim must be paid for out of gold the ground actually produced.

### Money and market

-   **ECO-01 (V1):** A single currency (dollars) plus a gold inventory measured in troy ounces.

-   **ECO-02 (V1):** Gold sells at the fixed official price of $20.67 per troy ounce (historical, 1837–1933) times fineness times (1 − local discount). The official price never changes and there is no free-market mode. The local discount is data-driven and depends on fineness handling, the buyer, distance to the nearest assayer or mint, and coin shortages. V1 buyer: the assay office in town.

-   **ECO-03 (V1):** Camp store sells food, tools, lumber and supplies at inflated camp prices that move with demand.

-   **ECO-04 (V1):** Running costs (wages, food, fuel, upkeep) are charged automatically per work shift (TIM-01) and shown in a ledger.

-   **ECO-05 (V1):** Ledger screen: income and expenses by category and by day, week and season.

-   **ECO-06 (V1):** Running out of money stops wages; unpaid workers quit. What going broke means is set by a difficulty preset chosen at the start: **Prospector** (forgiving: a setback; sell equipment or claims and keep playing; rare disasters with warnings; generous prices and wages), **Boss** (standard: creditors take assets and you restart from your last claim with your skills and record; historical disaster frequency and values) or **Baron** (hardcore: bankruptcy ends the game; historical disasters with fewer warnings; tighter margins). Difficulty never changes the rules of terrain, water or gold. Presets are data.

-   **ECO-07 (Later):** Loans, investors and shares in your company.

-   **ECO-08 (Later):** Dynamic local discount over time: large in 1849, shrinking as the district matures (buyers, assay offices, banks, coin), jumping during coin shortages and panics. Buyer choice: camp trader (instant, worst rate), assay office (fair, takes a fee) or shipping to San Francisco (best rate, weeks, risk of loss); later, bars instead of dust. Greenback era (1862–1879): Eastern supply prices float against gold. Gold's official price stays fixed; other commodity prices (silver, copper) change over time and events for later maps.

-   **ECO-09 (Later):** Owning supply lines: your own store, freight, sawmill.

### Labor market and hiring

-   **LAB-01 (V1):** The camp has a pool of available workers that grows and shrinks over time and by season.

-   **LAB-02 (V1):** Each candidate shows skills, asking wage and a short description before hire.

-   **LAB-03 (V1):** Two pay types: a wage per work shift (TIM-01), or a share of gold recovered (percentage).

-   **LAB-04 (V1):** Workers can be fired; workers quit if unpaid, unfed or badly overworked.

-   **LAB-05 (V1):** Housing: tents or cabins limit how many workers can live at the claim.

-   **LAB-06 (Later):** Specialists (blacksmith, carpenter, timberman, mill hand) with skills only they have.

-   **LAB-07 (Later):** Labor events: a new strike nearby pulls workers away; wage demands rise in booms.

### Company town

The late-game layer that turns the company into a place (see [The company town](design/game-design.md#the-company-town)). Kept light: no traffic simulation, zoning or individual citizens' lives. Builds on LAB-05 housing.

-   **TWN-01 (Later):** Town stages: camp (tents and a cook fire; assay office, store and hiring hall stay off-map menus) → company camp (bunkhouses, cookhouse, company store, blacksmith) → company town (family houses, school, church, doctor, rail depot, power house).

-   **TWN-02 (Later):** Housing and services decide who will work for you: skilled hands want cabins and a doctor, families want a school; specialists (LAB-06) only come where their services exist.

-   **TWN-03 (Later):** The company store returns part of wages paid, with worker morale as the trade-off.

-   **TWN-04 (Later):** The town is part of the machine: travel time between housing and work costs work time every shift, roads link them, and supplies arrive by wagon or rail.

### Claims and claim law

-   **CLM-01 (V1):** The map is divided into claim plots; the player files a claim on a plot to work it.

-   **CLM-02 (V1):** Claim rules come from the map's mining district data: claim size, filing fee, work requirement.

-   **CLM-03 (V1):** A claim left unworked beyond the district's limit can be jumped (taken by an NPC).

-   **CLM-04 (V1):** Additional claims can be filed or bought from NPC owners.

-   **CLM-05 (Later):** NPC miners working neighbouring claims and competing for water and ground.

-   **CLM-06 (Later):** Legal and regulation events (for example the 1884 ban on hydraulic mining debris).

### Events

-   **EVT-01 (V1):** Event system driven by data: trigger conditions, choices and effects.

-   **EVT-02 (V1):** V1 events: spring flood, worker injury, price change at the store, a rich strike rumoured elsewhere.

-   **EVT-03 (Later):** Historical events by era and district.

## Player interface

Because the player acts only through planning tools, the interface must make the hidden state (gold, water, jobs) readable at a glance.

### Camera and view

-   **UI-01 (V1):** 3D camera looking down at an angle over the terrain: pan, rotate, zoom (Cities: Skylines style). View: 3D terrain, decided 2026-12-10; depth-based strata shading shows layers in pit walls.

-   **UI-02 (V1):** Click any sim, structure or terrain cell to open an info panel.

-   **UI-03 (Later):** Cut-away 3D for underground workings: the terrain is cut away so shafts, drifts and stopes are seen in the same 3D view. No separate cross-section view (decided 2026-12-11).

### Designation and build tools

-   **UI-04 (V1):** Tools to drag out areas (dig zone, stockpile), place points (test pit, sample) and draw paths (ditch).

-   **UI-05 (V1):** Dig zones take a target depth or a stop condition ("to bedrock").

-   **UI-06 (V1):** A blueprint preview shows cost, labor estimate and validity (red/green) before confirming.

-   **UI-07 (V1):** Undo for designations not yet started.

### Overlays

-   **UI-08 (V1):** Sample results heatmap: shows only tested locations, faded by confidence.

-   **UI-09 (V1):** Water overlay: flow direction, flow rate and depth.

-   **UI-10 (V1):** Terrain overlay: slope and elevation contours.

-   **UI-11 (V1):** Claim boundaries and ownership.

-   **UI-12 (V1):** Job overlay: designations, their priority and blocked jobs.

### Panels and feedback

-   **UI-13 (V1):** Crew panel: list of sims with skills, current job, needs, wage; set job permissions per sim.

-   **UI-14 (V1):** Ledger panel (ECO-05) and gold inventory.

-   **UI-15 (V1):** Hiring panel listing candidates (LAB-02).

-   **UI-16 (V1):** Notifications for important events: blocked jobs, a sim quitting, a flood, a claim at risk.

-   **UI-17 (V1):** Time controls visible at all times (TIM-02), with keyboard shortcuts.

-   **UI-18 (V1):** Tooltips on every number explaining where it comes from.

-   **UI-21 (V1):** Tech tree screen (PRG-01, PRG-03): every node with its state (unlocked, affordable, waiting for its year, or waiting for prerequisites), its year, prerequisites and cost, and know-how per branch. Nodes whose year hasn't come show the year, so players can plan ahead.

### Onboarding

-   **UI-19 (V1):** Guided first 20 to 30 minutes: find a spot, sample, stake a claim, dig, pan, sell, buy a rocker, hire your first worker.

-   **UI-20 (Later):** An in-game handbook covering historical methods and terms.

## Progression and content

Technology is unlocked through a tech tree: history decides when each node can be unlocked, and the player decides which to unlock and when, paying know-how earned by running the operation plus money. Unlocked items still need money, crew and the right ground to build and run. Eras and maps are data, so the base game (1849 to about 1910, all four eras) can be extended later. Design: [Technology unlocks](design/game-design.md#technology-unlocks) and [tech tree and gold market](design/tech-tree.md).

-   **PRG-01 (V1):** Tech tree (decided 2026-12-11): one node per building or element (rocker, long tom, square-set timbering, stamp mill...); an era never unlocks a bundle. A node can be unlocked when (1) its historical year has arrived (strict history, no early unlocks; restrictions such as the 1884 debris ruling apply from their date), (2) its prerequisites are unlocked (a sluice needs the long tom), and (3) the player pays its cost in know-how and money. Unlocking is permanent for that game; building the item still costs money and needs its crew, water and ground. Nodes, years, prerequisites and costs are data. V1 content: the Placer and Water nodes the slice uses.

-   **PRG-02 (V1):** Milestones: goals with a historical flavour and a small reward, about 4–6 per era, grouped by era and company stage so they double as the tutorial. Rewards are modest (reputation, a better loan offer, a cheaper hire, a cosmetic town item, or a one-time know-how boost in their branch) and never gate technology. A **company record** tracks totals (gold produced, ground moved, people employed) and a timeline of key moments, shown as a newspaper-style summary at any time and when the game reaches 1910.

-   **PRG-03 (V1):** Know-how, the tech tree currency, is earned per branch by operating related machines: Placer (washing gravel), Water (moving water), Hard rock (digging underground), Milling (processing ore), Power (running powered machines), Company (employing and housing workers). Hiring a specialist or completing a milestone gives a one-time boost in its branch. V1 earns Placer and Water know-how; the other branches arrive with their eras (Later).

-   **PRG-04 (Later):** Company stages: lone prospector → partnership → outfit → company, each unlocking management features (foremen, multiple sites, payroll).

-   **MAP-01 (V1):** One handcrafted V1 map: a California creek valley, roughly 1 km square (to be tuned), with procedural gold seeded on top of authored geology.

-   **MAP-02 (V1):** Map definition in data: heightmap, material layers, creek sources, district rules, starting money and season.

-   **MAP-03 (Later):** Map selection screen with several districts (Mother Lode, Comstock, Black Hills, Idaho), each with its own geology and rules.

-   **MAP-04 (Later):** Sandbox options beside the difficulty presets (ECO-06): starting money, gold richness, disasters on or off.

-   **BAL-01 (V1):** All tuning values (rates, prices, wages, recovery) live in data files and can be reloaded without restarting the game.

-   **BAL-02 (V1):** A headless simulation run (no rendering) to test economy balance over hundreds of in-game days.

-   **BAL-03 (V1):** Historical reference values (wages, gold price, equipment output) recorded with sources alongside the tuning data.

## Platform, tooling and non-functional

V1 targets Windows on Steam, with the tooling needed to tune a simulation-heavy game quickly.

### Platform

-   **PLT-01 (V1):** Windows 10/11, 64-bit, distributed through Steam.

-   **PLT-02 (V1):** Steamworks: achievements, cloud saves, a demo build for Next Fest.

-   **PLT-03 (Later):** Steam Deck verified; Linux build.

-   **PLT-04 (Later):** Steam Workshop for mods (ARC-11).

### Settings and accessibility

-   **SET-01 (V1):** Graphics settings (resolution, quality presets, frame limit), audio volumes, UI scale.

-   **SET-02 (V1):** Rebindable keys.

-   **SET-03 (V1):** Colour-blind-safe overlays (UI-08 to UI-12 must not depend on red/green alone).

-   **SET-04 (V1):** Autosave on a set interval, with a configurable number of slots.

### Developer tooling

-   **DEV-01 (V1):** Debug overlay: show true gold distribution, job queue, sim states, water values per cell.

-   **DEV-02 (V1):** Developer console: spawn money, sims, items; jump time; trigger events.

-   **DEV-03 (V1):** Unit tests for the core simulation (deposition, recovery maths, job assignment, economy).

-   **DEV-04 (V1):** Deterministic replay of saved command logs to reproduce bugs.

-   **DEV-05 (V1):** Build pipeline producing a Steam-ready build from one command.

-   **DEV-06 (V1):** Version control with large-file support for assets (Git LFS).

### Quality and feedback

-   **QA-01 (V1):** Crash reporting with log and save attached (opt-in).

-   **QA-02 (V1):** Opt-in, anonymous playtest telemetry: session length, milestone times, where players quit.

-   **QA-03 (V1):** In-game feedback button for playtests.

## Vertical slice milestones and open decisions

Build in this order: each milestone ends with something playable that tests one risk, and the simulation systems come before content.

1.  **Tech spike:** engine choice (ARC-01), deformable heightmap with layered materials, basic water flow over it. Exit: dig a trench and watch water follow it.

2.  **Simulation core:** fixed tick, commands, save/load, debug overlay (ARC-02 to ARC-07, DEV-01). Exit: save, reload, and get identical results.

3.  **One sim, one job:** sim, job queue, pathfinding, dig and pan designations (SIM, JOB-01 to JOB-06, PTH-01 to PTH-03). Exit: the prospector digs a designated pit and pans it.

4.  **Hidden gold:** deposition, sampling, sample overlay (GEO-01 to GEO-04, PRO-01 to PRO-04, UI-08). Exit: playtesters can find better ground by sampling.

5.  **Economy loop:** assay office, camp store, ledger, needs (ECO-01 to ECO-06). Exit: dig, sell, buy food and tools for several in-game weeks without the debug console.

6.  **Equipment and water:** rocker, sluice, ditches, crew minimums (EQP-01 to EQP-06, WAT-03, WAT-04, WAT-05, WAT-10, CON-01 to CON-04). Exit: a ditch-fed sluice clearly beats panning.

7.  **Hiring and claims:** labor pool, wages vs shares, housing, claim filing and work requirement (LAB-01 to LAB-05, CLM-01 to CLM-04). Exit: grow from 1 to 5 sims over a season.

8.  **Slice polish:** onboarding, seasons, events, settings, playtest telemetry, Steam demo build. Exit: a 60-minute demo that strangers finish.

**Fun gates** (from the [game design document](design/game-design.md#scope-risks-and-the-fun-gates)): playable checkpoints where the game must prove a feeling before more is built on top of it.

-   **Gate 1, reading the ground (after milestone 4):** is choosing where to dig, and seeing it pay off, satisfying? If not, rework clues, sampling and gold placement before building the economy.

-   **Gate 2, the first machine (after milestone 6):** does a ditch-fed sluice with a crew feel like *the machine working*? If not, rework water, equipment feedback and readability before hiring and claims. This gate matters most.

-   **Gate 3, the vertical slice (after milestone 8):** do strangers finish a 60-minute demo and want more? If not, fix the weakest loop before starting the hydraulic era.

-   **Gate 4, the second era (after hydraulic mining):** does scaling up feel new, not just bigger numbers? If not, rethink era progression before hard rock.

**Open decisions**

-   [x] Engine: Godot 4 (C\#), decided 2026-12-10 by the milestone 1 spike (ARC-01).

-   [x] View: 3D terrain, decided 2026-12-10; depth-based strata shading shows layers in pit walls (UI-01).

-   [ ] Water model fidelity: per-cell flow simulation, or channel graph for ditches plus simplified pooling.

-   [ ] Map scale and grid resolution for V1.

-   [x] Time scale: two clocks, with calendar speed set per era window so each era takes about 11 hours at 1x, decided 2026-12-11 (TIM-01). Still to tune in milestone 3: real minutes per work shift.

-   [ ] Final title and art direction.

-   [ ] Multiplayer: confirm it stays out, or keep the command architecture ready for it (ARC-04).
