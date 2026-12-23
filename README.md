# BadVeggies

Game-ready plants that don't eat your frame budget. Trees, bushes, grass, ferns and flowers from one
seeded generator, in different art styles, exported as plain glTF (`.glb`).

![The BadVeggies editor with a stylized oak](docs/images/app.png)

    dotnet run --project src/BadVeggies.App -c Release
    dotnet run --project src/BadVeggies.Cli -- export --species oak --style lowpoly --budget 1200 --variants 5 --out oaks
    dotnet test

## The idea

**The triangle budget is an input.** The plant is meshed to fit it, never built big and decimated.

1. `Skeleton` grows stems and foliage clumps from the recipe. It knows nothing about budgets or styles,
   so every level of detail and every style shares one silhouette.
2. `Mesher` finds the smallest geometric error the budget can afford and builds only that. Hidden wood and
   buried faces are skipped. If leaves don't fit, it uses fewer, larger ones.
3. `Plant` repeats step 2 with smaller budgets for the lower levels and bakes a billboard for the last.

Every level is one mesh, one material and one draw call. Cutout leaves are only used where they earn it:
everything low-poly, voxel and toon is fully opaque with no texture, and so are stylized grass, ferns and flowers.

## Chopping trees down

`--chopped yes`, or "With stump and logs" in the app, adds `<name>_Chopped.glb` for anything with a trunk: nodes `Stump`,
`Top` and `Log1` onwards, in one file with one material. Stump and top are LOD0 cut in two and closed with fresh wood, so
swapping them in is invisible. The logs are the whole trunk without branches, each lying along its own Y axis.
Node `extras` say where the cut is (`cutX`, `cutHeight`, `cutZ`, `radius`) and how big a log is (`length`, `radius`).
How it falls is up to your game; `demo/src/Lumber.cs` is one way.

![A sequoia falling, a felled willow, a redwood stump and a felled kapok](docs/images/world-chopping.jpg)

## Overdraw

Leaf cards are what makes plants slow, so: textures fill their cards, cards that no viewing direction can
reach are dropped, cards are single-sided, and triangles are ordered solid cores first, then outermost leaves,
then wood, so the depth test rejects what is hidden. `TreesAndBushesStayCheapToShade` guards the result.
The app shows the depth-tested figure and the worst case; the heatmap shows the worst case.

## Distant trees

Too few triangles for leaf cards used to mean bare cones and balloons, and a visible pop. Now the leaf cards are painted
into a texture of their own: each conifer tier is a cone wrapped in one (`LeafTexture.Skirt`), each round clump is up to
five big cards showing a whole tuft (`LeafTexture.Tuft`). Tufts cost more overdraw than balloons did.
`LodPop` measures how visible a switch is at its real size on screen; tests hold the trees and bushes to it.

Billboards are two crossed pictures plus one lying flat at the plant's widest height, which shows the sunlit top from
high cameras and is edge-on from the side: 10 triangles. Each picture is matched to the brightness of the level it replaces.

## Benchmark

![A forest of stylized pines drawn by the benchmark](docs/images/forest.jpg)

    dotnet run --project src/BadVeggies.Bench -c Release -- snapshot before
    (change the generator)
    dotnet run --project src/BadVeggies.Bench -c Release -- compare before

Draws a forest at 1080p off screen and times it with GPU timer queries, over the canopy and among the plants.
Don't compare numbers from two separate runs: clocks and heat move them more than most changes do. `compare`
draws old and new back to back in every round and says "faster" or "SLOWER" only if the 99% range is beyond 2%.
A snapshot compared with itself must say "same" everywhere; check that first if a result looks odd.
`--only`, `--rounds`, `--plants` and `--shots` narrow, sharpen, scale and picture it.

## In a game engine

![An island forest in Godot, every plant a BadVeggies export](docs/images/world-valley.jpg)

[`demo/`](demo/README.md) is a Godot 4.8 island, 8 km across, planted entirely with exported `.glb` files:
redwoods, cherry blossom, mangrove swamp, rainforest, savanna, outback, desert, and Poland in the middle.

![Six of the island's biomes](docs/images/world-biomes.jpg)

## Plants

![Plants from around the world](docs/images/world-plants.jpg)

| Region | Plants |
|---|---|
| Classics | Oak, Pine, Birch, Bush, Grass, Fern, Daisy |
| Poland | Scots Pine, Norway Spruce, Weeping Willow, Pollard Willow, Silver Birch, Linden, Beech, Lombardy Poplar, Rowan, Heather, Poppy |
| North America | Giant Sequoia, Coast Redwood, Douglas Fir, Sugar Maple, Quaking Aspen, Joshua Tree, Saguaro |
| South America | Kapok, Jacaranda, Monkey Puzzle, Banana Plant, Queen Palm |
| Africa | Baobab, Umbrella Acacia, Dragon Tree, Date Palm, Aloe, Savanna Grass |
| Asia | Cherry Blossom, Japanese Maple, Bamboo, Banyan, Ginkgo, Japanese Cedar |
| Australia | River Red Gum, Snow Gum, Bottle Tree, Golden Wattle, Grass Tree, Tree Fern |
| Swamps and coasts | Bald Cypress, Red Mangrove, Coconut Palm, Pandanus, Papyrus, Reeds |
| Dead wood | Dead Oak, Dead Pine, Dried Tree, Snag, Stump, Fallen Trunk, Log, Birch Log, Dead Palm, Dry Bush |

Every one is a preset for the same growth system: open it, move any slider, and it is a new species.

## Styles

![Oak, pine, bush and grass in all five styles](docs/images/styles.png)

| Style | Built from |
|---|---|
| Stylized | leaf cards with soft normals around dark solid cores |
| Low-poly | faceted solids |
| Voxel | merged blocks; the budget decides the block size |
| Retro | crossed cards with 64x32 unfiltered textures |
| Toon | smooth solids with an ink outline built as geometry, so no shader is needed (trees and bushes) |

## Where things are

| To do this | Look at |
|---|---|
| Add a slider | a row in `PlantParameters.All`; the UI, randomizer and locks pick it up |
| Switch conifers between branches and layers | `ConiferForm` in the recipe, "Conifer shape" in the app |
| Add a species | a preset in a region in `Species.cs` or `Species.World.cs`; no code |
| Add an art style | `PlantStyle` and a row in `StyleTraits`; voxels have their own `Voxelizer` |
| Change export | `GlbWriter`, `PlantExporter` |
| Change the 3D view | `BadVeggies.Rendering` (GL calls, shared with the benchmark), `PlantViewport` (camera, input) |

`BadVeggies.Core` has no dependencies. The CLI's `sheet` command renders every species, style and level to one PNG.

## Exported files

`<name>_LOD0.glb`, `_LOD1`, `_LOD2`, `_Billboard`, a thumbnail and `<name>.veggie.json` (the recipe).
Each level's suggested switch distance is the custom property `maxDistance` (metres) on its node.
Units are metres, +Y up, origin at the base. Vertex colour is `COLOR_0` (linear).
Wind weights are in `TEXCOORD_1`: x = bend (0 at the ground, 1 at the top), y = leaf flutter.
