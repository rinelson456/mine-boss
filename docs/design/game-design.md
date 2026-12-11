# Mine Boss — Game Design Document

Dec 11, 2026 · @Riley

## The game in one page

Mine Boss is a historical mining management sim in a miniature diorama style: you start in 1849 as one prospector with a pickaxe and grow, over 30–50 hours, into a mining company that has reshaped an entire valley by 1910.

- **Player fantasy:** "I designed this machine." You never swing the pick yourself. You read the ground, plan the work, route the water, hire the people and build the town, then watch your operation run.
- **Core feeling:** *the machine working.* The best moment in Mine Boss is watching a system you designed (a ditch feeding a sluice line, crews hauling, a stamp mill pounding) run smoothly and pour out gold. Every system exists to make building and tuning that machine satisfying.
- **Audience:** builders first, depth on demand. The surface reads at a glance like Cities: Skylines; overlays, ledgers and stats are there for players who want to optimise like Factorio players.
- **Structure:** an open sandbox guided by historical milestones, with difficulty settings that decide whether bankruptcy is a setback or the end.
- **Setting:** the American West, 1849–1910, strictly historical. Real tools arrive in their real years, real laws change the rules, and the fixed $20.67 gold price means your fortune depends on how well you work the ground, not on market luck.
- **What sets it apart:** competitors are either shallow first-person Wild West sims or modern heavy-machinery sims. Mine Boss is the only one where the mine is a system you design, across six decades of technology.

## Design pillars

Four pillars decide every feature: if a feature doesn't strengthen at least one of them, it is cut or postponed.

1. **Build the machine.** The player designs systems (water networks, haul routes, crews, plants) that run by themselves. Features earn their place by giving players something to design, connect or tune.
2. **The ground is the puzzle.** Gold sits where physics put it; terrain and water obey simple, consistent rules. Reading the land is a skill that pays.
3. **Readable at a glance, deep on demand.** Every system shows its state visually first (water flowing, piles growing, crews idle). Numbers live one click away for those who want them.
4. **History sets the stage.** Real tools, years, laws and prices shape what's possible. History adds texture and constraints, never trivia for its own sake.

**How to use the pillars**

- When two designs compete, pick the one that serves more pillars, and *build the machine* breaks ties.
- When a feature feels fun but fits no pillar, it goes on a "later, maybe" list instead of the build.
- When realism and readability conflict, readability wins on the surface and realism stays in the numbers underneath.

## Core loop

*Diagram (text description): two nested loops.*

- **Short loop (minutes):** read the ground → sample → plan the work (dig zones, ditches, crews) → crews dig, haul and wash → *the machine runs* → sell the gold → spend it on hires, equipment and building → back to reading the ground.
- **Long loop (hours):** run the machine to earn money and know-how → unlock new technology as its year arrives → new laws, deeper ground and new eras change the rules → redesign the machine.

In the short loop the player plans and the crews execute; *the machine runs* is the payoff every other step serves. The long loop changes the rules (new technology, laws and deeper ground) so the player has to rethink the machine rather than just add more of it.

## Goals, milestones and failure

Mine Boss is an open sandbox: there is no win screen, and the calendar keeps running past 1910 for players who want to keep building. Historical milestones give direction without forcing it.

**Milestones**

- A milestone is a goal with a historical flavour and a small reward: "First ounce", "Hire a partner", "Run water to your claim", "Reach 100 oz before the 1852 rush peaks", "Sink your first shaft", "Survive the 1884 debris ruling", "Power a mill with electricity".
- They are grouped by era and company stage, so they double as the tutorial and as the "what next?" answer when a player feels lost.
- Rewards are modest and never gate technology (strict history does that): a reputation boost, a better loan offer, a cheaper hire, a cosmetic item for the town.
- A **company record** tracks totals (gold produced, ground moved, people employed) and a timeline of the player's key moments, shown as a newspaper-style summary at any time and when the game reaches 1910.

**Failure and difficulty**

The player picks a difficulty when starting a game:

| Setting | Going broke | Disasters | Economy |
| --- | --- | --- | --- |
| Prospector (forgiving) | A setback: sell equipment or claims, keep playing; you can always pan your way back up | Rare, with warnings | Generous prices and wages |
| Boss (standard) | Creditors take assets; you restart from your last claim with your skills and record | Historical frequency | Historical values |
| Baron (hardcore) | Bankruptcy ends the game | Historical frequency, fewer warnings | Tighter margins |

- Sandbox options (starting money, gold richness, disasters on or off) sit beside the presets for players who want to tune.
- Difficulty never changes the rules of terrain, water or gold. It changes money, warnings and the cost of mistakes, so skills learned on one setting carry to the others.

## Technology unlocks

Decided Dec 11, 2026: technology works like Factorio's tech tree. History decides *when* each item can be unlocked; the player decides *which* items to unlock, one at a time, and can't afford them all at once.

**How a technology node works**

- **One node per building or element:** the rocker, the long tom, square-set timbering and the stamp mill are each their own node. An era never hands out a bundle.
- **Three conditions to unlock a node:**
  1. **Its historical year has arrived** (strict history; nothing early).
  2. **Its prerequisites are unlocked** (a sluice needs the long tom; a steam hoist needs the horse whim and a boiler).
  3. **The player pays its cost** in know-how and money.
- **Unlocking is permanent** for that game. Building the item still costs money and needs its crew, water and ground, as the tech tree design describes.

**Know-how: the research currency**

- **Know-how is earned by running the machine.** Washing gravel earns placer know-how, moving water earns water know-how, drilling and hoisting earn hard-rock know-how, and so on. Like Factorio's science packs, progress comes from operating, not from waiting.
- **Branches have their own know-how,** so a player who specialises gets deeper faster, and a player who spreads out progresses more broadly.
- **Milestones and specialists add know-how too:** hiring a timberman or completing a milestone gives a one-time boost in its branch.
- **Money is the second cost,** standing in for buying patents, plans, tools and training.

**Branches**

| Branch | Examples | Earned by |
| --- | --- | --- |
| Placer | Rocker, long tom, sluice, riffles, ground sluicing, drift mining | Washing gravel |
| Water | Ditches, flumes, dams, pressure pipe, monitors, pumps, drainage adits | Moving water |
| Hard rock | Shafts, hoists, timbering, drills, explosives | Digging underground |
| Milling | Arrastra, stamp mill, amalgamation, cyanide | Processing ore |
| Power | Steam engines, compressed air, hydro plant, electric motors | Running powered machines |
| Company | Bunkhouses, company store, school, rail depot, assay office | Employing and housing workers |

**What this gives the player**

- **Real choices.** In 1853 you might push hydraulics and water, or invest in drift mining and milling. Both work, and they build different valleys.
- **Progress every session.** A session usually ends with at least one node unlocked, which fits the equal-length eras and the 2–3 hour session target.
- **Readable progress.** The tree screen shows every node: unlocked, affordable, waiting for its year, or waiting for prerequisites. Nodes whose year hasn't come show the year, so players can plan ahead.

This replaces the tech tree design doc's rule of "no abstract research tree with points to spend"; `tech-tree.md` now points here.

## The first 30 minutes

The opening has one job: get the player from "one man and a pan" to their first working machine, a ditch-fed rocker or long tom with a partner, so the core feeling arrives early.

1. **Arrive (0–2 min).** The camera drifts over the diorama valley in spring 1849 and settles on your prospector at the creek. A short note from the milestone panel: *Find gold worth staking.*
2. **Read the ground (2–6 min).** Hovering shows simple clues: gravel bars, creek bends, exposed bedrock. You place two or three test pits. Your prospector walks over and digs.
3. **Sample (6–10 min).** Each pit is panned. Results appear as coloured dots on the ground, faint for one sample and stronger as more agree. The heatmap overlay opens for the first time.
4. **Stake a claim (10–12 min).** You pick the best-looking patch and file a claim in town. The claim boundary appears, with the work requirement shown as a timer.
5. **Dig and pan (12–16 min).** You drag a dig zone to the pay streak. The prospector digs, carries, pans. The first dust lands in your pouch: *First ounce.*
6. **Sell and spend (16–19 min).** A trip to the assay office turns dust into dollars, at a painful discount. Your first placer know-how unlocks the rocker in the tech tree, and you buy one along with food.
7. **The first machine (19–25 min).** The rocker runs faster than panning but needs water carried to it. The game suggests a short ditch from the creek. You draw it; water flows in; the rocker speeds up. This is the first taste of the machine working.
8. **The first hire (25–30 min).** A man at the hiring hall offers to work for wages or a share. You hire him. Now two people run the rocker together while the prospector digs. You watch it work for the first time without touching anything.

At 30 minutes the player has a claim, a ditch, a rocker, a partner and a clear next goal (a long tom needs a crew of three).

## Pacing

A full game runs 30–50 hours, and strict history means each era's technology arrives in its real year. Those two decisions pull against each other, and the calendar has to be designed around it.

*Diagram (text description): calendar year plotted against hours of play in a standard game.* The line runs from 1849 at 0 hours to 1853 at about 11 hours, 1860 at about 22 hours, 1887 at about 33 hours and 1910 at about 45 hours. It is nearly flat through the placer years (the calendar crawls) and steepest through hard rock (the calendar races), so each era takes about the same play time.

**The problem**

- **The early game needs years; history gives months.** The placer stage (solo prospector to a sluice crew) needs about 11 hours of play to feel earned, but hydraulic mining arrives in 1853, only 4 years after the start.
- **The middle needs hours; history gives decades.** From 1860 to 1887 almost nothing new arrives for hard rock, so 27 calendar years must pass in about 11 hours.
- **The current time scale doesn't fit.** TIM-01's "one day is about 2 minutes at 1x" makes a year roughly 12 hours of play, and the full run more than 700 hours.

**Decision (Dec 11, 2026): equal-length eras**

Each era takes about the same play time, roughly 11 hours in a standard game, and the calendar runs at a different speed in each era to make that happen. Technology still arrives in its real year.

- **Calendar speed is set per era window:** 1849–1853 placer, 1853–1860 hydraulic, 1860–1887 hard rock, 1887–1910 industrial. The placer years crawl; the long hard-rock decades move quickly.
- **Two clocks.** The *work clock* drives sims, digging, water and machines at a steady, readable pace in every era. The *calendar* only moves the date: seasons, historical events and technology arrivals. Sims never speed up just because years pass faster.
- **Costs follow the work clock.** Wages, food and fuel are charged per work shift, not per calendar day, so a fast calendar doesn't bankrupt the player.
- **Every session makes progress.** A 2–3 hour session should unlock at least one new technology or company stage. Where history bunches technology together (placer tools all exist by 1850), money, crew and ground gate the progress instead; where history spreads it out (hard rock), the faster calendar brings the next arrival sooner.
- **Milestones are spaced to match:** about 4–6 per era, so a session usually ends with one completed.

This replaces TIM-01's "one day is about 2 minutes" and must be settled in the requirements before milestone 3, because sims, seasons and the economy all count time.

**Target shape for a standard game**

| Era window | Hours (approx.) | Calendar pace | Company stage | Key moment |
| --- | --- | --- | --- | --- |
| Placer, 1849–1853 | 0–11 | About 4 months per hour | Prospector to outfit | First ditch-fed sluice crew |
| Hydraulic, 1853–1860 | 11–22 | About 8 months per hour | Outfit to company | First monitor cutting a bank |
| Hard rock, 1860–1887 | 22–33 | About 2.5 years per hour | Company, company camp | First shaft and stamp mill; the 1884 ruling |
| Industrial, 1887–1910 | 33–45+ | About 2 years per hour | Company town | Electric power; dredges and cyanide |

## The company town

The town is the late-game layer that turns a mining company into a place: once your crews outgrow tents, you build where they live, eat and spend, and a well-run town keeps workers productive and loyal.

**How it grows**

- **Camp (early):** tents beside the claims. Nothing to build but tents and a cook fire. The real town is an off-map menu: assay office, store, hiring hall.
- **Company camp (mid):** bunkhouses, a cookhouse, a company store and a blacksmith. Workers living close travel less and work longer.
- **Company town (late):** family houses, a school, a church, a doctor, a rail depot and a power house. Specialists and families only come where these exist.

**What it does in play**

- **Housing and services decide who will work for you.** Skilled hands want cabins and a doctor; families want a school. No services, no specialists.
- **The company store earns money back.** Wages paid out can return through the store, a classic company-town lever, with morale as the trade-off.
- **It's part of the machine.** Housing sits near work, roads link them, and supplies flow in by wagon or rail. Placing the town badly costs walking time every day.
- **Kept light.** No traffic simulation, no zoning, no individual citizens' lives. The town supports the mine; it doesn't replace it as the game's focus.

The company town is the largest scope addition from these interviews. It belongs after the core mining loops are proven, so it is planned for the middle-to-late development phase.

## Look, sound and interface

The miniature diorama style makes the valley look like a hand-built model railroad: charming, readable from above, and achievable for a solo developer because simple models look intentional at this scale.

**Look**

- **Tilt-shift camera:** depth-of-field blur at the top and bottom of the view sells the toy scale; strength scales with zoom.
- **Simple, chunky shapes** with soft lighting and warm late-afternoon colour. Detail goes where the player looks: the terrain layers, water and machines.
- **Terrain is the hero.** Strata in every pit wall, water with gentle movement, tailings piles that visibly grow. The landscape records the player's history.
- **People are tiny figures** with clear silhouettes and simple animations, readable in groups, not individually detailed.
- **Cut-away 3D for underground:** shafts and levels show as a sliced section of the diorama, as if the model had been cut open.

**Sound**

- Ambient creek and wind at the start; the soundscape grows with the operation: shovels, rockers, the rush of a sluice, stamps pounding in the distance.
- Sound doubles as feedback: a stalled machine goes quiet, so a healthy mine sounds busy.
- Music: sparse period instruments (fiddle, guitar, harmonica), calm during planning, building in energy as the operation grows.

**Interface**

- Period-flavoured but clean: ledger paper, stamped labels and brass details, never at the cost of legibility.
- Everything important is visible on the map first (water, idle crews, blocked jobs); panels add numbers on demand.
- Overlays for gold samples, water, terrain, claims and jobs, one key away.

## Scope, risks and the fun gates

The full game is large (four eras, underground, a company town, 30–50 hours), so progress is protected by fun gates: playable checkpoints where the game must prove a feeling before more is built on top of it.

**Fun gates**

| Gate | When | Question it must answer | If it fails |
| --- | --- | --- | --- |
| 1. Reading the ground | After milestone 4 (hidden gold) | Is choosing where to dig, and seeing it pay off, satisfying? | Rework clues, sampling and gold placement before building the economy |
| 2. The first machine | After milestone 6 (equipment and water) | Does a ditch-fed sluice with a crew feel like *the machine working*? | Rework water, equipment feedback and readability before hiring and claims |
| 3. The vertical slice | After milestone 8 | Do strangers finish a 60-minute demo and want more? | Fix the weakest loop before starting the hydraulic era |
| 4. The second era | After hydraulic mining | Does scaling up feel new, not just bigger numbers? | Rethink era progression before hard rock |

Gate 2 matters most: it tests the core feeling directly.

**Main risks**

- **Scope.** Four eras plus underground plus a company town is a lot for one developer. Mitigation: data-driven content, fun gates, and building eras in order so each can ship as an update if needed.
- **Readability of water.** Water is the heart of the machine, and players must see why a sluice is starved. Mitigation: flow visuals and the water overlay are V1 features, not polish.
- **Pacing over 30–50 hours.** Long sandboxes can sag in the middle. Mitigation: era transitions, milestones and historical events spaced through the timeline, tested at gate 4.
- **Diorama art at scale.** A dense late-game operation could get visually noisy. Mitigation: early art tests with many machines and figures on screen.

**Out of scope**

- Multiplayer.
- Combat, bandits and violence.
- Mercury and cyanide pollution.
- A free-market gold price.
- A full city-builder: the town supports the mine and stays light.

## Related documents

This document says what the game is and why; the others say how.

- **Requirements:** `docs/requirements.md` in the [mine-boss repo](https://github.com/rinelson456/mine-boss), the master list of what to build, with V1 and Later tags.
- **Tech tree and gold market:** `docs/design/tech-tree.md`, every technology by era, how it interacts with water, and the gold price model.
- **Project tracker:** [Mine Boss Project Tracker](https://claude.ai/artifact/Nr3h4wUG1yiRXXN6CF4Vxp), tasks by milestone and their status.
- **Project guide for Claude:** `CLAUDE.md`, the architecture rules every coding session follows.

**Master copy (since 2026-12-11):** this file, `docs/design/game-design.md`, is the top-level design reference. The exported document it came from is no longer updated.
