<p align="center">
    <img src="https://github.com/KeirLoire/FruitFlyPawn/blob/master/About/Preview.png?raw=true" alt="FruitFlyPawn Preview"/><br>
    <b style="font-size:25px">FruitFlyPawn</b><br>
    <a href="https://store.steampowered.com/app/294100/RimWorld/"><img src="https://img.shields.io/badge/rimworld-1.7.5028-b5651d?label=RimWorld&style=flat&logo=rimworld" alt="RimWorld logo"/></a>
    <a href="https://dotnet.microsoft.com/en-us/download/dotnet/10.0"><img src="https://img.shields.io/badge/dotnet-10.0-512bd4?label=.NET%20&style=flat&logo=dotnet" alt=".NET logo"/></a>
    <a href="https://github.com/KeirLoire/FruitFlyPawn/commits/master"><img src="https://github.com/keirLoire/FruitFlyPawn/actions/workflows/ci.yml/badge.svg" alt="GitHub CI/CD"/></a>
</p>

## About

A wild humanoid pawn uses a spiking neural network to decide when to move, forage, flee, groom, or sleep.

**Fruit fly pawns don't take player orders, even after recruitment.** You can't draft them or assign jobs by right-clicking. Their brain still chooses what to do. If you want to keep your fruit fly pawn, protect it. It sometimes forgets to escape.

Spawn `FruitFly_ConnectomeKind` with **Development mode → Debug actions → Spawn pawn**. Select the pawn and check **Neural state** for its current action and network.

## Choose a network

**Synthetic** works out of the box with Harmony. Each pawn gets a deterministic 668-neuron network. No dataset, Python installation, or network access is required.

**MaleCNS v1.0** uses the connections between traced bodies in the [Male CNS Connectome Project](https://male-cns.janelia.org/). Download these three original Feather files from [Janelia](https://male-cns.janelia.org/download/) and place them beside `FruitFlyPawn.dll` in the mod's `1.7/Assemblies/` folder. For a Steam Workshop installation, use `Steam/steamapps/workshop/content/294100/3803782931/1.7/Assemblies/`. Keep their filenames unchanged.

- [`body-annotations-male-cns-v1.0-minconf-0.5.feather`](https://storage.googleapis.com/flyem-male-cns/v1.0/connectome-data/flat-connectome/body-annotations-male-cns-v1.0-minconf-0.5.feather)
- [`body-neurotransmitters-male-cns-v1.0.feather`](https://storage.googleapis.com/flyem-male-cns/v1.0/connectome-data/flat-connectome/body-neurotransmitters-male-cns-v1.0.feather)
- [`connectome-weights-male-cns-v1.0-minconf-0.5.feather`](https://storage.googleapis.com/flyem-male-cns/v1.0/connectome-data/flat-connectome/connectome-weights-male-cns-v1.0-minconf-0.5.feather)

Restart RimWorld. The pawn's inspection panel should show **MaleCNS v1.0**. To switch back to synthetic mode, move all three Feather files out of that folder and restart. An incomplete or damaged set triggers a warning in the log and the synthetic fallback. The mod checks the files against the v1.0 SHA-256 checksums even when a cache exists.

The three downloads total about 1.11 GB. The first load builds a shared graph and saves a disposable `FruitFlyPawn-MaleCNS-v1.0.csr` file in the system temporary directory. Expect roughly 200 MiB of shared graph memory, additional memory during import and separate simulation state for each pawn. Large numbers of these pawns can slow the game.

## What drives the pawn

![Hunger, fatigue, pain and environmental cues feed the fruit fly brain. The pawn can move, forage, flee, attack, groom, sleep or seek light and a more comfortable temperature. If you want to keep your fruit fly pawn, protect it. It sometimes forgets to escape. Recruits can also respond to place and hygiene needs.](https://github.com/KeirLoire/FruitFlyPawn/blob/master/Docs/FruitFlyPawn.png)

In both networks, `Flee` competes with every other action. Every 10 ticks, the pawn chooses the eligible action with the highest average spike rate above 0.3. RimWorld breaks exact ties at random. If nothing wins, the pawn continues its current job or waits in place. Grooming and walking each need a winning signal.

The first walk follows the direction the pawn is facing. Left and right signals steer it, and moving forward keeps the last heading. If the destination is blocked, the pawn tries a shorter move in the same direction.

Hunger sends its own signal even when there is no food nearby. It also strengthens the scent of food. To eat, the pawn needs room for nutrition, a reachable food source and a winning `Forage` action. Low Rest makes the pawn less sensitive to movement. Grooming is a short pause while awake.

FruitFlyPawn has no Recreation need. RimWorld keeps the Mood tracker for humanlike thoughts, ideology and colony history. The neural network ignores Mood, and low Mood cannot trigger a mental break in either wild or recruited fruit fly pawns. Traits and events can still cause mental states independently. A low need bar alone never orders a voluntary job, so the pawn can neglect a need.

Ongoing pain stimulates the pain channel and heightens sensitivity to danger. A fresh injury briefly adds a danger signal. A winning escape can interrupt the current job in the same decision cycle, even if it wins only once. Some injuries produce no escape response. A visible threat can stimulate escape even when the pawn cannot reach it. Only a reachable target lets `Attack` compete.

### Light and vision

The pawn reads the light on its tile, including daylight, roofs and lamps. Movement and visible threats register more strongly in good light. If the pawn and the subject are both in complete darkness, their visual signal drops to 25% of its daylight strength. Walls block these visual signals. Darkness leaves pain and the alarm from a fresh injury unchanged.

For phototaxis, the pawn looks for a visible spot within five cells that is at least 10 percentage points brighter. It favors the brightest spot and breaks ties by distance. The pawn walks toward it only if `SeekLight` wins in **Neural state** and the destination is still brighter and reachable when the job starts. Uniform light gives the pawn no direction to follow.

### Temperature and light

The pawn uses its own RimWorld comfort range, including clothing. Above that range, heat stimulates `SeekCooler`. Below it, cold stimulates `SeekWarmer`. Light and temperature feed the network independently. If `SeekLight` wins, the pawn can follow a lamp even when that spot is hotter or colder than the pawn would prefer.

For thermotaxis, the pawn looks up to 12 cells away for the nearest reachable comfortable spot. If none is available, it favors the spot that brings it closest to comfort without crossing into the opposite extreme. The pawn checks the destination again before moving.

Outside the safe range, an available route to relief also stimulates the escape circuit. The strongest alarm from temperature, a nearby threat, fire or a fresh injury determines the escape direction. If the network selects thermal movement or a thermal `Flee`, the pawn can interrupt its job and sprint to that spot. Without a better spot, temperature alone cannot trigger a blind sprint.

### Sleep

As Rest falls, darkness makes the pawn more likely to choose `Sleep`. A tired pawn can still sleep in daylight. Both wild pawns and recruits need a winning sleep signal to start voluntary sleep. The timetable neither triggers nor blocks that decision. RimWorld still checks whether the pawn can fall asleep, including recent disturbances.

RimWorld finds a bed or a spot on the ground and handles recovery and waking. A lamp switching on does not automatically wake the pawn. RimWorld can still make an exhausted pawn collapse.

### After recruitment

If you try to give a recruit an order, RimWorld displays “Fruit fly pawns don't take orders.” Other selected colonists can still follow the order. Events and other mods can start jobs directly outside the player order system.

Recruits can choose a place to spend time when they have one of these needs. The pawn checks nearby spots within 12 cells and reserves the destination if the action wins. It stays for up to 600 ticks while RimWorld updates the need from the actual surroundings.

| Neural action | What the pawn looks for |
| --- | --- |
| `SeekComfort` | An available seat that can improve Comfort |
| `SeekBeauty` | A spot where the surrounding beauty can raise the bar |
| `SeekIndoors` | A roofed spot in an enclosed room |
| `SeekOutdoors` | Open sky |

The pawn can stay where it is if the current spot already helps. Only the active indoor or outdoor preference sends a signal.

If you use **Dubs Bad Hygiene** or **Dubs Bad Hygiene Lite**, the pawn also senses Bladder and Thirst when Dubs enables them for that pawn. Each signal rises continuously as the bar falls from full to empty. `Drink` or `UseToilet` can win even above the usual Dubs threshold.

Only the winning action can request the corresponding job. Dubs checks whether the pawn can perform it and finds the water source or toilet. The pawn can miss a need even when the bar is empty, so dehydration and accidents are possible. Either need can be disabled in Dubs.

### MaleCNS mapping

The loader selects the 165,122 bodies whose annotation status is `Traced`. It keeps all 25,563,197 directed connections between them, including single-synapse connections. Their original `weight` values total 124,025,046 synapses. It skips connections to untraced segments. The source files stay unchanged.

These counts describe anatomy. The simulation estimates electrical effects. Each spike delivers its connection counts on the next simulation step. The model treats GABA, histamine and glutamate predictions as inhibitory and other or unknown transmitters as excitatory. It scales each target's input by `70 / max(100, total incoming synapses)`. This gain and the game actions are modeling choices.

| RimWorld stimulus | Stimulated cells |
| --- | --- |
| Nearby threat, close fire, recent injury or thermal alarm | LC4 and LPLC2 |
| Nearby motion | T4a–d and T5a–d |
| Light at the pawn's position | R1-R6 |
| Contrast with a brighter spot | LC10a |
| Fatigue adjusted for ambient light | ExR1 and TuBu06 |
| Food scent | ORN_DM1, ORN_DM2 and ORN_VA2 |
| Hunger | ISN |
| Fire | ORN_DA2 and ORN_DL5 |
| Heat above the comfort range | TRN_VP2 |
| Cold below the comfort range | TRN_VP3a and TRN_VP3b |
| Discomfort in either direction | Remaining thermosensory cells |
| Weather | Wind/gravity and grooming subclasses |
| Pain and recent injury | Tactile mechanosensory class |
| Thirst | HRN_VP4 |
| Bladder pressure | Abdominal mechanosensory proprioceptive cells |

The decoder reads DNp01 for escape, DNp20 for forward movement, left and right DNpe017 for turns, DM1_lPN, DM2_lPN and VA2_adPN for foraging, aIPg1 and aIPg2 for attack, and DNg07 for grooming.

Phototaxis uses activity in AOTU014. Thermotaxis uses VP2_l2PN for seeking cooler spots and VP3+_l2PN for seeking warmer ones. The sleep decision uses ER5. The optional Dubs actions use VP4_vPN for drinking and IN09A032 for toilet use. These are gameplay proxies. This experiment does not reproduce a living fly's behavior.

The following assignments adapt connected neuron groups to RimWorld needs. Their names describe what the pawn does in the game. They make no claim that flies seek chairs, artwork or buildings.

| Need | Stimulated cells | Readout |
| --- | --- | --- |
| Comfort | SNpp39 | IN14A086 |
| Beauty | LC9 | PVLP004 |
| Indoors | LC15 | PVLP121 |
| Outdoors | LC10d | AOTU007 |

The dataset describes wiring. Researchers have linked specific cells to [defensive responses](https://pubmed.ncbi.nlm.nih.gov/30209268/), [reward learning](https://pubmed.ncbi.nlm.nih.gov/22810589/) and [hunger and thirst](https://pmc.ncbi.nlm.nih.gov/articles/PMC10513480/). The game supplies the input levels. The model does not infer a general emotional state or simulate learning from social rejection.

## Credits and building

[MaleCNS v1.0](https://male-cns.janelia.org/release/) is a collaboration between FlyEM at HHMI Janelia, the University of Cambridge, the MRC Laboratory of Molecular Biology and Google Research. The [dataset](https://male-cns.janelia.org/download/) is available under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The optional files and generated cache are excluded from the release.

Build `1.7/Source/FruitFlyPawn.sln` with the .NET 10 SDK. Keep the three Apache Arrow DLLs and their license with the mod DLL. RimWorld 1.7 supplies the compression libraries.

`1.7/Source/lib/BadHygiene.dll` is a build reference only. Leave it out of the release. At runtime, Dubs Bad Hygiene supplies its own DLL when enabled.
