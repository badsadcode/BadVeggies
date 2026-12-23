# BadVeggies World

An 8 km island for Godot 4.8 (.NET) where every plant is a BadVeggies export. It exists to prove the exports in a
real engine: they go through Godot's normal glTF importer, and nothing here uses the generator's code.

![Sunset between birches](../docs/images/world-sunset.jpg)

Open this folder in Godot 4.8 .NET and press play. The first start builds the island (about 5 seconds) and caches it in `.godot`.

| Key | Does |
|---|---|
| click, mouse, WASD, Shift, Space | look, walk, run, jump |
| F | fly or walk; Q and E go down and up, the wheel sets the speed |
| G | glide by itself |
| 1 to 7 | viewpoints |
| [ ] and T | change the time of day, let it pass |
| C, H, F12 | clouds, help, screenshot |

## How it works

| File | Job |
|---|---|
| `Island.cs` | Heights from simulated uplift and river erosion, plus where forest grows. No Godot types. |
| `Terrain.cs`, `terrain.gdshader` | Quadtree of patches sharing one grid; patches fold onto the next size, so no cracks or pops. |
| `Planting.cs` | What grows where, computed from position alone. No tree is ever stored. |
| `PlantLibrary.cs` | Loads the `.glb` files. Switch distances come from each node's `maxDistance` property. |
| `PlantField.cs`, `plant.gdshaderinc` | Cells of multimeshes. The shader picks the level for every single plant and dithers the switch. Wind uses `TEXCOORD_1`. |
| `Atmosphere.cs`, `sky.gdshader`, `mist.gdshader` | Sun, scattering, volumetric clouds and their shadows, fog and exposure, all from the hour of the day. |
| `Textures.cs` | Ground materials painted from noise at startup. |

Shadows cost the most, so trees cast them with LOD2 up close and with the 10-triangle billboard further out.

`make-plants.ps1` rebuilds `plants/` from `recipes/`. To measure and take pictures (user arguments go after `--`):

    godot --path . --resolution 1920x1080 -- --shots C:/some/folder
    godot --path . --resolution 1920x1080 -- --glide 40

## Importing BadVeggies plants into your own Godot project

- Set the scene importer's embedded image handling to "Embed as Uncompressed". The default unpacks every texture into its own file.
- Turn off "Generate LODs": the exports already are the levels.
