# BadVeggies World

An 8 km island for Godot 4.8 (.NET) where every plant is a BadVeggies export. It exists to prove the exports in a
real engine: they go through Godot's normal glTF importer, and nothing here uses the generator's code.

![Sunset between birches](../docs/images/world-sunset.jpg)

Open this folder in Godot 4.8 .NET and press play. The first start builds the island (about 10 seconds) and caches it in `.godot`.

| Key | Does |
|---|---|
| click, mouse, WASD, Shift, Space | look, walk, run, jump |
| click, or hold | chop the tree in front of you; once it lies there, chop it into logs |
| F | fly or walk; Q and E go down and up, the wheel sets the speed |
| G | glide by itself |
| 1 to 9 | viewpoints |
| [ ] and T | change the time of day, let it pass |
| C, H, F12 | clouds, help, screenshot |

## Biomes

![Redwoods, cherry blossom, swamp, rainforest, savanna and outback](../docs/images/world-biomes.jpg)

| Where | Grows |
|---|---|
| Around the inlet | Poland: oak, birch, linden, beech, Scots pine, rowan, willows, heather |
| North-west | redwoods, sequoias, Douglas fir, maple, aspen |
| North-east | cherry blossom, Japanese maple, bamboo, ginkgo, Japanese cedar |
| Eastern lagoon | mangroves, bald cypress, reeds, papyrus |
| East | outback: red gums, bottle trees, wattle, grass trees; snow gums higher up |
| South coast | rainforest: kapok, banyan, palms, jacaranda, bananas, tree ferns |
| South-west | savanna: baobabs, acacias, dragon trees, date palms |
| Far west | desert: saguaros, Joshua trees |

Mountain forests, dead trees and fallen logs are in all of them. To plant something else, add its recipe, run
`make-plants.ps1` and name it in `Flora.cs`. A recipe's `Name` has to match its file name.

## Chopping

![A sequoia falling, a felled willow, a redwood stump and a felled kapok](../docs/images/world-chopping.jpg)

Every tree can be felled; thick ones take more hits. It falls away from you, the crown slumps where it meets the ground,
and three more hits turn it into logs. The pieces come from the plant's `_Chopped.glb`, so stump, trunk and logs match.
Untouched trees cost nothing extra: they stay multimesh instances until the first hit.

Falling trees pass through their neighbours, there is no sound, and everything has grown back at the next start.

## How it works

| File | Job |
|---|---|
| `Island.cs` | Heights from simulated uplift and river erosion, plus where forest grows. No Godot types. |
| `Terrain.cs`, `terrain.gdshader` | Quadtree of patches sharing one grid; patches fold onto the next size, so no cracks or pops. |
| `Biomes.cs`, `Flora.cs` | Which part of the world each place borrows from, and what grows there. |
| `Planting.cs` | Where each single plant stands, computed from position alone. No tree is ever stored. |
| `PlantLibrary.cs` | Loads the `.glb` files. Switch distances come from each node's `maxDistance` property. |
| `PlantField.cs`, `plant.gdshaderinc` | Cells of multimeshes. The shader picks the level for every single plant and dithers the switch. Wind uses `TEXCOORD_1`. |
| `Lumber.cs` | Aiming, hits, the fall, logs. The crown is not a soft body: `plant.gdshaderinc` bends it on a spring and presses it onto the height map. |
| `Atmosphere.cs`, `sky.gdshader`, `mist.gdshader` | Sun, scattering, volumetric clouds and their shadows, fog and exposure, all from the hour of the day. |
| `Textures.cs` | Ground materials painted from noise at startup. |

Shadows cost the most, so trees cast them with LOD2 up close and with the 10-triangle billboard further out.

`make-plants.ps1` rebuilds `plants/` from `recipes/`. To measure and take pictures (user arguments go after `--`):

    godot --path . --resolution 1920x1080 -- --shots C:/some/folder
    godot --path . --resolution 1920x1080 -- --glide 40
    godot --path . --resolution 1920x1080 -- --shots C:/some/folder --chop oak_a,sequoia

`--chop all` fells one tree of every kind. `--at x,z,above,yaw,pitch,hour` without `--shots` starts the game at that spot.

## Importing BadVeggies plants into your own Godot project

- Set the scene importer's embedded image handling to "Embed as Uncompressed". The default unpacks every texture into its own file.
- Turn off "Generate LODs": the exports already are the levels.
