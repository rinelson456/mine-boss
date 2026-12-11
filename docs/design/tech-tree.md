# Mine Boss — Tech Tree and Gold Market Design

Dec 11, 2026 · @Riley

## How progression works

Technology is unlocked by history and earned by the operation. How unlocking works (one tech tree node per building or element, gated by its historical year, its prerequisites, and a cost in know-how and money) is defined in the [Technology unlocks](game-design.md#technology-unlocks) section of the game design document, which replaces this document's earlier "no abstract research tree" rule. The gates below still decide whether an unlocked item can actually be built and run.

**Five rules for every technology**

1. **Historical gate:** each item has an availability year. Nothing appears before it existed in the West. Items can also be restricted (hydraulic mining after 1884: debris must be impounded).
2. **Ground gate:** an item only makes sense on the right ground. A sluice needs gravel and water; a stamp mill needs a lode; a dredge needs deep, wet gravel.
3. **Labor gate:** each item has a minimum and an optimal crew, and some need specialists (timberman, engineer, millwright). No crew, no output.
4. **Money gate:** build cost plus daily upkeep (fuel, parts, wages). Running costs matter more than purchase price.
5. **Water rule:** every item declares the water it needs, the water it removes and the debris or tailings it adds. This is what ties the whole tree to the water system.

**Three ways the mine scales**

- **More throughput:** pan → rocker → sluice → hydraulic monitor → dredge. Each step moves far more material per worker, but loses more fine gold.
- **Deeper access:** open cut → shaft with windlass → horse whim → steam hoist → electric hoist. Each step reaches gold the last could not.
- **Better recovery:** panning → riffles → mercury amalgamation → stamp milling → cyanide. Each step earns more from the same ore, including old tailings.

**Automation** is the late-game version of all three: power (steam, then compressed air, then electricity) replaces muscle, so one crew runs far more machinery. Players still manage people, just fewer per ton.

**How items are placed:** every technology is a buildable structure with a footprint, inputs (feed material, water, power, crew) and outputs (concentrate, tailings, waste water). Machines connect through the same networks the player already uses: ditches and flumes for water, haul routes for material, and later steam or electric lines for power.

## Tech tree at a glance

| Way the mine scales | Placer (1849 onward) | Hydraulic (1853–1884) | Hard rock (1850s–1890s) | Industrial (1887–1910) |
| --- | --- | --- | --- | --- |
| **Move ground** | Pick, shovel, pan → rocker → long tom → sluice; ground sluicing | Hose and nozzle (1853) → monitor (1860s) | Hand drilling and black powder → compressed-air rock drill (1866) → dynamite (1867) | Bucket-line dredge (1898); steam shovel and rail haulage; aerial tramway |
| **Go deeper** | Open cut; drift mine along bedrock | Bedrock tunnel under the pit | Shaft with windlass → horse whim → steam pony hoist → headframe and cage; levels and drifts; post-and-cap, square-set (1860) and waste fill | Electric hoists |
| **Recover gold** | Pan → riffles → mercury in riffles | Long sluice through the bedrock tunnel | Arrastra → stamp mill → amalgamation plates and pans; assay office on site | Cyanide process (1887; U.S. plant 1891); reworking old tailings |
| **Water and power** | Creek edge → first ditches feeding long toms and sluices | Reservoir and dam, main ditch and flume, pressure pipe (penstock); debris dam (1884) | Bailing and hand pumps → Cornish pump → drainage adit (Sutro Tunnel, 1869–1879); steam burning wood or coal | Hydroelectric plant and AC power line (1891); electric motors |
| **Gates** | Gravel and water; crew of 1–6; little money | High water (head) and big capital; debris restricted after 1884 | A lode; specialists (timberman, hoist engineer, powder man, millwright, assayer); timber and fuel supply | Power network; large capital (about $50,000 per dredge); skilled operators |

Read across a row to see one way the mine scales through history; read down a column to see what a single era adds. The eras overlap in time: a player can run sluices, a hydraulic pit and a shaft at once if the ground supports them.

## Placer era (1849 onward)

The placer era is the solo-to-crew stage: every step up moves more gravel but needs more water and more hands, so ditches and hiring arrive together. Values marked *est.* are starting game values to tune, not historical figures.

| Technology | Crew | Throughput | Water need | Role in the game |
| --- | --- | --- | --- | --- |
| Pick, shovel, pan | 1 | About 50 pans in a 12-hour day ([Sierra College](https://ejournals.sierracollege.edu/jsnhb/v2n1/miningtechniques.html)) | A bucket or creek edge | Start of game; also the sampling tool all game long |
| Rocker (cradle) | 1, best with 2 | *est.* 1–3 yd³/day | Low; works where flow is too weak for sluices ([Mindat](https://www.mindat.org/article.php/491/Gold+Rockers)) | First upgrade; the first hire doubles its output |
| Long tom | 3–4 (two shovelling, one forking out stones, one clearing tailings) | 3–6 yd³/day ([911 Metallurgist](https://www.911metallurgist.com/blog/long-tom-sluice/)) | Steady running water; the first ditches were likely dug to feed long toms ([Sierra College](https://ejournals.sierracollege.edu/jsnhb/v2n1/miningtechniques.html)) | Forces the first ditch and the first real crew |
| Sluice (string of boxes) | 3–6 shovellers | *est.* 10–30 yd³/day per string | 3,600–8,300 gallons per yd³ of gravel ([911 Metallurgist](https://www.911metallurgist.com/?p=2503355)) | Core of the mid-placer game; output limited by ditch capacity |
| Ground sluicing | 2–4 | *est.* High, but uncontrolled | Large; water is run straight over the ground | Cheap way to strip overburden; floods neighbours and loses fine gold |
| Mercury in riffles | – | – | – | Upgrade to any sluice: catches finer gold; mercury is bought and lost over time |
| Drift mine (tunnel along bedrock) | 3–6 plus a timberman | *est.* 5–15 yd³/day | Needs drainage, not supply | Reaches buried ancient channels; becomes the main placer method after 1884 |

**How the placer tools differ in play**

- **The pan never goes away.** It stays the sampling tool for test pits all game.
- **Recovery falls as throughput rises.** A pan keeps nearly everything; a fast sluice loses fine gold to tailings, which a later technology can rework.
- **Water is the bottleneck, not tools.** A sluice with a weak ditch runs at a fraction of its capacity, so improving the ditch is often a better buy than another sluice.

## Hydraulic era (1853–1884)

Hydraulic mining is the game's first taste of industrial scale: one nozzle moves more ground in a day than a crew of sluicers moves in months, but it depends on high water and buries everything downstream.

**History in brief**

- **1853:** Edward Matteson first used a pressurised water jet near Nevada City, at first through canvas hose, replaced with crinoline hose by the 1860s ([Wikipedia](https://en.wikipedia.org/wiki/Hydraulic_mining)).
- **Scale:** water was carried long distances to holding ponds several hundred feet above the workings ([Wikipedia](https://en.wikipedia.org/wiki/Hydraulic_mining)). A monitor with an 8-inch nozzle could direct 16,000 gallons a minute and tear away 4,000 cubic yards of earth a day ([Smithsonian](https://www.smithsonianmag.com/history/turning-water-to-gold-170493109/?page=1)).
- **January 7, 1884:** in Woodruff v. North Bloomfield, Judge Lorenzo Sawyer ruled that hydraulic mining was not illegal, but a company could no longer dump its debris in the river and had to impound it ([Smithsonian](https://www.smithsonianmag.com/history/turning-water-to-gold-170493109/?page=1)). It is considered California's first major environmental law ([Wikipedia](https://en.wikipedia.org/wiki/Woodruff_v._North_Bloomfield_Gravel_Mining_Company)).

**Technologies**

| Technology | Available | Crew | What it does |
| --- | --- | --- | --- |
| Reservoir and dam | 1853 | Build crew | Stores water high above the workings; capacity sets how long monitors can run |
| Main ditch and flume | 1853 | Build crew; a ditch tender | Brings water from far upstream; flumes cross gullies on trestles; can be damaged by snow and floods |
| Pressure pipe (penstock) | 1853 | Build crew | Carries water down to the monitor; pressure comes from the height drop (head) |
| Hose and nozzle | 1853 | 2 | Early, low-pressure version |
| Monitor (iron nozzle on a swivel) | 1860s | 1–2 pipers | Cuts banks at full pressure; output scales with head and flow |
| Bedrock tunnel and long sluice | 1860s | 3–5 | Carries washed gravel through sluices out of the pit; recovery happens here |
| Debris dam (impoundment) | 1884 | Build crew | Holds tailings so hydraulicking can continue legally after the ban |

**How it plays**

- **Head is everything.** The higher the reservoir above the monitor, the more it cuts. Players will build ditches far up the valley to gain height, which is the water network at its most ambitious.
- **Debris is the price.** Every cubic yard washed out goes downstream: it raises the creek bed, buries neighbours' claims and angers farmers. A rising **complaint meter** foreshadows the ban.
- **The 1884 event:** on January 7, 1884 of game time, dumping debris in the river becomes illegal. Monitors keep working only where a debris dam holds the tailings, and fines or forced shutdowns apply otherwise. That is the push toward drift mining and hard rock.

## Hard-rock and underground era (1850s–1890s)

Hard rock turns the mine vertical: gold sits in quartz veins below the surface, and the game becomes a fight to go deeper, hold the ground up, keep the water out and crush the ore. Each of those four problems has its own technology ladder.

**Going deeper (shafts and hoisting)**

| Technology | Available | What it does |
| --- | --- | --- |
| Shaft with windlass | 1850s | Hand-cranked bucket; practical to about 100–150 feet ([California Mining Bureau, 1890](https://scvhistory.com/scvhistory/files/calmining1890/files/basic-html/page931.html)) |
| Horse whim | 1850s | A horse turns a drum; deeper and faster than a windlass; needs feed and a horse handler |
| Steam "pony" hoist | 1860s | Small portable steam hoist of 5–20 horsepower for the next depths ([California Mining Bureau, 1890](https://scvhistory.com/scvhistory/files/calmining1890/files/basic-html/page931.html)); burns wood or coal |
| Headframe and cage | 1860s | Carries crews and ore cars; required for deep levels |
| Levels and drifts | 1850s | Horizontal tunnels off the shaft, typically every 100 feet, reaching the vein |

**Holding the ground up (timbering)**

| Technology | Available | What it does |
| --- | --- | --- |
| Post-and-cap timbering | 1850s | Simple frames for narrow veins; fails in wide ore bodies |
| Square-set timbering | 1860 | Invented by Philipp Deidesheimer at the Comstock's Ophir mine: interlocking timber frames that extend in every direction to fill large openings ([Nevada Bureau of Mines](https://nbmg.unr.edu/ScienceEducation/ScienceOfTheComstock/Physics-Timbering.html)) |
| Waste fill | 1850s | Backfilling stopes with waste rock where timber is scarce ([California Mining Bureau, 1890](https://scvhistory.com/scvhistory/files/calmining1890/files/basic-html/page931.html)) |

Timber is a real supply chain: the Comstock used 600 million board feet of lumber and 2 million cords of firewood over 20 years ([HistoryNet](https://www.historynet.com/square-set-timbering-v-flume-kept-comstock-lode-running-strong/)). In the game, lumber and fuel become hauled resources, and a timber flume or sawmill becomes a late-game investment.

**Breaking rock (drilling and blasting)**

| Technology | Available | What it does |
| --- | --- | --- |
| Hand drilling and black powder | 1850s | Single- and double-jacking holes by hand; slow and labour-heavy |
| Dynamite | 1867 | Stronger, safer charge; faster advance per shift |
| Compressed-air rock drill | 1866 (Burleigh drill, Hoosac Tunnel) | In most mines of Michigan's Copper Country by the early 1880s, when high explosives also replaced black powder ([Mining Gazette](https://www.mininggazette.com/news/life/2023/10/the-evolution-of-technology-redefined-mining-methods/)); needs a compressor and air lines |

**Keeping water out (drainage)**

| Technology | Available | What it does |
| --- | --- | --- |
| Bailing and hand pumps | 1850s | Fine for shallow workings |
| Cornish pump | 1860s | Steam-driven pump rods down the shaft; heavy fuel use |
| Drainage tunnel (adit) | 1869–1879 (Sutro Tunnel) | A tunnel driven in from a lower valley drains the mine by gravity; the Sutro Tunnel ran 3.88 miles to the Comstock and released water in 1879 ([Wikipedia](https://en.wikipedia.org/wiki/Sutro_Tunnel)) |

**Crushing and recovering gold (milling)**

| Technology | Available | What it does |
| --- | --- | --- |
| Arrastra | 1850s | Mule-dragged stones grind ore in a circle; cheap, slow |
| Stamp mill (water or steam) | 1850s; steam stamps by 1867 ([Mining Gazette](https://www.mininggazette.com/news/life/2023/10/the-evolution-of-technology-redefined-mining-methods/)) | Iron stamps crush ore to sand; capacity scales by battery of five stamps |
| Amalgamation plates and pans | 1850s–1860s | Mercury catches gold from the crushed ore; mercury is lost over time |
| Assay office on site | 1860s | Lets you grade ore before milling, so low-grade rock goes to the dump |

**How it plays**

- **Depth is the scaling axis.** Each hoist upgrade unlocks the next band of depth, and deeper veins are richer but wetter and harder.
- **Water becomes the enemy.** Underground, the water system runs in reverse: groundwater seeps into workings below the water table and must be pumped or drained. A drainage adit is the hard-rock version of the placer ditch.
- **Specialists appear:** timberman, hoist engineer, powder man, millwright, assayer. They are the first workers with skills nobody else has (LAB-06).

## Industrial and automation era (1887–1910)

The endgame is about power and chemistry: electricity replaces hauled fuel, cyanide pulls gold from ore and tailings that earlier methods wasted, and dredges and shovels mine whole valley floors with small crews.

| Technology | Available | What it does | Source |
| --- | --- | --- | --- |
| Cyanide process | Patented 1887; first U.S. commercial plant by 1891 (Mercur, Utah) | Dissolves gold from finely crushed ore; up to 96% recovery; makes low-grade ore and old tailings worth processing | [Wikipedia](https://en.wikipedia.org/wiki/Gold_cyanidation) |
| Hydroelectric plant and AC power line | 1891 | A 100 hp AC generator at Ames powered the Gold King mill 2.6 miles away; the mine had been spending $2,500 a month hauling wood for its steam engines | [IEEE Pikes Peak](https://site.ieee.org/pikespeak/files/2020/07/Ames-Power-Station-black.pdf) |
| Electric motors (hoists, pumps, stamps, drills via compressors) | 1890s | Replace steam engines wherever power lines reach; no fuel hauling | Game design |
| Bucket-line dredge | 1898 in California (Oroville) | Floating plant that digs, washes and stacks gravel; 35 dredges worked Oroville by 1908 | [Museum of California](https://explore.museumca.org/goldrush/dist-oroville.html) |
| — dredge economics | c. 1901 | About $50,000 per dredge, 100 hp electric | [California State Library](https://calisphere.org/item/c0b650364a29924efd85a11b66f36e5b) |
| Steam shovel and rail haulage | Late 1890s–1900s | Open-cut mining of large low-grade bodies; turns the claim into a pit | To verify |
| Aerial tramway | 1880s–1890s | Cable buckets carry ore from high mines to the mill over rough terrain | To verify |

**What "automation" means in Mine Boss**

- **Power networks:** steam plants burn hauled fuel; electric lines carry power from a hydro plant placed on falling water. Machines on the network need operators, not shovellers.
- **Continuous plants:** a dredge or a cyanide plant runs every shift as long as it is fed, powered and staffed. The player's job shifts to keeping supply chains and maintenance running.
- **Tailings become ore:** cyanide and dredges reprocess what earlier eras wasted, so a player's own old dumps and the creek bed become a late-game resource (EQP-08).
- **Fewer people per ton, more skill per person:** electricians, engineers and chemists cost more but run far more machinery.

## How technology interacts with water

Every machine is a node on the water network: it draws water, returns dirty water, or fights water, and the player's water engineering decides how much of the tree actually runs.

| Technology | Draws water | Returns or adds | Effect on the map |
| --- | --- | --- | --- |
| Pan, rocker | Small, from the creek edge | Muddy water to the creek | Negligible |
| Long tom, sluice | Steady flow from a ditch | Water plus tailings at the outlet | Tailings piles grow; creek below runs muddy and shallower |
| Ground sluicing | Large, uncontrolled | Floods the work area | Strips overburden fast; can wash into neighbours' claims |
| Hydraulic monitor | Very large, at pressure from a high reservoir | Huge debris load downstream | Raises the creek bed, buries claims downstream, triggers complaints and the 1884 ban |
| Debris dam | – | Holds tailings | Lets hydraulicking continue legally; fills up and needs raising |
| Shaft and drifts below the water table | – | Groundwater seeps in | Workings flood unless pumped or drained |
| Cornish pump, electric pump | Power | Pumped water to the surface | Keeps deep levels dry; stops if fuel or power runs out |
| Drainage adit | – | Drains by gravity to a lower valley | Permanent fix; expensive tunnel project |
| Stamp mill | Steady flow | Slimes and tailings | Needs a mill race or tank; tailings pond required later |
| Hydro plant | Falling water (head) | Returns clean water downstream | Converts a ditch and drop into electric power |
| Dredge | Floats on its own pond | Moves the pond as it digs | Turns the valley floor into stacked gravel ridges |
| Cyanide plant | Moderate | Slimes to a tailings pond | Requires a tailings pond; pollution is not modelled |

**Water rules the simulation needs to add**

- **Head (pressure):** water dropped from a higher point delivers pressure to monitors and turbines. Computed from the height difference along a pipe.
- **Water quality:** clean or muddy, from sediment only. Downstream claims and farms care about debris; chemical pollution from mercury and cyanide is out of scope.
- **Sediment load:** water carrying debris deposits it where flow slows, raising creek beds over time (TER-04 extended to water).
- **Groundwater:** a water table under the terrain that floods workings dug below it.
- **Water rights:** who diverted first gets priority, a real feature of Western mining law (WAT-07).

The current pipe model already handles flow over terrain. Head, groundwater and sediment are the three additions with the biggest gameplay payoff, roughly in that order.

## Gold market

The official price of gold barely moved in this era, so a historically honest market is driven by what a miner could actually get for raw dust, and by what everything else cost. That is still a rich, dynamic system.

**What the research shows**

- **The official price was fixed.** From 1837 the U.S. price was $20.67 an ounce, holding until 1933; paper dollars could be traded for gold at that price except during the Civil War years ([MeltValue](https://meltvalue.com/history-of-the-gold-standard)).
- **Raw dust sold well below it.** At a public meeting in San Francisco on September 9, 1848, dust was valued at $16 an ounce, while good unrefined California gold sold for $18 or more in the East ([PCGS, Garrett Collection](https://www.pcgs.com/books/garret/Chapter11)). Before 1849 the going rate in San Francisco was $14, and less in the mines; assay offices and competing banks later raised clean dust to $17 ([California Inter Pocula](https://en.wikisource.org/wiki/Page:California_Inter_Pocula.djvu/352)).
- **Coin shortages made it worse.** With coins nearly impossible to get, dust worth $16 in San Francisco was sometimes auctioned for $6 to $8 an ounce ([PCGS](https://www.pcgs.com/books/garret/Chapter11)).
- **The Civil War broke the dollar, not gold.** From 1862 to 1879 paper greenbacks floated against gold. In July 1864 it took $285 in greenbacks to buy $100 in gold ([Benzinga](https://benzinga.com/z/21787603)). Convertibility returned on January 1, 1879 ([Bank of Canada](https://www.bankofcanada.ca/wp-content/uploads/2010/07/1854-1914.pdf)). The West Coast kept quoting prices in gold through this period ([University of Münster](https://epflicht.ulb.uni-muenster.de/download/pdf/465457)).

**The game model**

What the player receives per ounce:

```
price = 20.67 × fineness × (1 − local discount)
```

- **Official price:** $20.67, fixed by history. It never needs a random walk.
- **Fineness:** placer gold is not pure. Each map's gold has a purity, and better processing (retorting, assaying) gets closer to full value.
- **Local discount:** the real dynamic lever. It starts large in 1849 and shrinks as the district matures: more buyers, assay offices, banks and coin. It jumps during coin shortages and panics, and depends on distance to the nearest assayer or mint.
- **Who you sell to:** a camp trader (instant, worst rate), the assay office (fair, takes a fee), or shipping to San Francisco (best rate, takes weeks and risks loss). Later, an on-site assay office and refining let the company sell bars instead of dust.

**What moves the player's real fortune**

- **Camp prices:** food, tools, lumber and mercury cost wildly more in a new camp and fall as freight improves. Booms push them up; busts and new strikes elsewhere move them and the labour pool together.
- **Wages:** labour is scarce in a rush and cheaper as camps mature, tied to the labour market (LAB-07).
- **The greenback years (1862–1879):** supplies shipped from the East priced in paper can get cheaper in gold terms when the premium is high. A small but authentic lever for players who time big equipment purchases.
- **Silver and other metals (later maps):** silver prices did fluctuate and fell later in the century, which matters for the Comstock map. To research before that map is built.

**Historical events to schedule**

| Year | Event | Effect in game |
| --- | --- | --- |
| 1848–49 | Dust valued at $16 or less; coin shortage | Large local discount at game start |
| 1850s | Assay offices and banks compete | Discount shrinks as the district grows |
| 1862–1879 | Greenback era | Eastern supply prices float against gold |
| 1884 | Sawyer decision | Hydraulic debris banned (see Hydraulic era) |
| 1887–1891 | Cyanide process arrives | Low-grade ore and old tailings gain value |
| 1891 | First industrial AC power | Electric equipment becomes available |

## Open questions and next steps

**Decisions for you**

- [x] **Gold price feel:** decided Dec 11, 2026. Keep the fixed historical price of $20.67; the local discount is the dynamic part. No free-market mode.
- [x] **Strict or soft history:** decided Dec 11, 2026. Strict history: every item appears in its real year, never earlier.
- [x] **Underground view:** decided Dec 11, 2026. Cut-away 3D, no separate cross-section view.
- [x] **Scope of the base game:** decided Dec 11, 2026. All four eras ship in the base game.
- [x] **Mercury and cyanide:** decided Dec 11, 2026. Pollution is out of scope; both are only costs and recovery upgrades.

**Facts still to verify before they go into data files**

- Throughput for rockers and full sluice strings (marked *est.*).
- Dates and specs for steam shovels and aerial tramways in Western gold mining.
- When Cornish pumps came into use in the West, and the date dynamite reached Western mines.
- Silver price history after 1873, for the Comstock map.
- Historical wages and camp prices by year, for the economy data (BAL-03).

**Next steps**

1. Settle the decisions above.
2. Have Claude Code add this design to the repo as `docs/design/tech-tree.md`, and add requirements for head, groundwater and sediment to WAT, and for the market model to ECO.
3. Turn each technology into a data entry (`data/equipment.json`) once milestone 6 (equipment and water) begins.

## Sources

- [Mining techniques of the Gold Rush — Journal of Sierra Nevada History & Biography](https://ejournals.sierracollege.edu/jsnhb/v2n1/miningtechniques.html)
- [Gold rockers — Mindat](https://www.mindat.org/article.php/491/Gold+Rockers)
- [Long tom sluice — 911 Metallurgist](https://www.911metallurgist.com/blog/long-tom-sluice/)
- [Sluice water requirements — 911 Metallurgist](https://www.911metallurgist.com/?p=2503355)
- [Hydraulic mining — Wikipedia](https://en.wikipedia.org/wiki/Hydraulic_mining)
- [Turning Water to Gold — Smithsonian Magazine](https://www.smithsonianmag.com/history/turning-water-to-gold-170493109/?page=1)
- [Woodruff v. North Bloomfield — Wikipedia](https://en.wikipedia.org/wiki/Woodruff_v._North_Bloomfield_Gravel_Mining_Company)
- [Timbering — Nevada Bureau of Mines and Geology](https://nbmg.unr.edu/ScienceEducation/ScienceOfTheComstock/Physics-Timbering.html)
- [California State Mining Bureau report, 1890, p. 931](https://scvhistory.com/scvhistory/files/calmining1890/files/basic-html/page931.html)
- [Comstock lumber and fuel — HistoryNet](https://www.historynet.com/square-set-timbering-v-flume-kept-comstock-lode-running-strong/)
- [The evolution of technology redefined mining methods — Mining Gazette](https://www.mininggazette.com/news/life/2023/10/the-evolution-of-technology-redefined-mining-methods/)
- [Sutro Tunnel — Wikipedia](https://en.wikipedia.org/wiki/Sutro_Tunnel)
- [Gold cyanidation — Wikipedia](https://en.wikipedia.org/wiki/Gold_cyanidation)
- [Ames Power Station — IEEE Pikes Peak Section](https://site.ieee.org/pikespeak/files/2020/07/Ames-Power-Station-black.pdf)
- [Oroville district — Oakland Museum of California](https://explore.museumca.org/goldrush/dist-oroville.html)
- [Indiana dredge, Oroville, 1901 — California State Library](https://calisphere.org/item/c0b650364a29924efd85a11b66f36e5b)
- [History of the gold standard — MeltValue](https://meltvalue.com/history-of-the-gold-standard)
- [Gold coinage of California — PCGS, Garrett Collection](https://www.pcgs.com/books/garret/Chapter11)
- [California Inter Pocula, gold-dust trade](https://en.wikisource.org/wiki/Page:California_Inter_Pocula.djvu/352)
- [Greenbacks, July 1864 — Benzinga](https://benzinga.com/z/21787603)
- [The Canadian dollar, 1854–1914 — Bank of Canada](https://www.bankofcanada.ca/wp-content/uploads/2010/07/1854-1914.pdf)
- [Restoration of the gold standard after the Civil War — University of Münster](https://epflicht.ulb.uni-muenster.de/download/pdf/465457)
