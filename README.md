# BadVeggies

Game-ready plants that don't eat your frame budget. Trees, bushes, crops, vegetables, fruit, vines, flowers and water plants from one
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

`--chopped yes`, or "Stump and logs" in the app, adds `<name>_Chopped.glb` for anything with a trunk: nodes `Stump`,
`Top` and `Log1` onwards, in one file with one material. Stump and top are LOD0 cut in two and closed with fresh wood, so
swapping them in is invisible. The logs are the whole trunk without branches, each lying along its own Y axis.
Node `extras` say where the cut is (`cutX`, `cutHeight`, `cutZ`, `radius`) and how big a log is (`length`, `radius`).
How it falls is up to your game; `demo/src/Lumber.cs` is one way.

![A sequoia falling, a felled willow, a redwood stump and a felled kapok](docs/images/world-chopping.jpg)

## Picking fruit

`--pickable yes`, or "Pickable fruit" in the app, numbers the fruit of every level in `TEXCOORD_2.x`: 0 is the plant, fruit
runs from the lowest at just above 0 to the highest at 1. A shader that collapses every vertex with a number up to `picked` empties
the plant from the bottom, in one draw call. It costs 4 bytes per vertex. `<name>_Fruit.glb` is one fruit by itself, for a hand or a basket.
"Fruit" is anything you harvest, ears and roots included. Billboards aren't marked, and Voxel plants can't be.
`demo/shaders/plant.gdshaderinc` shows how to use it.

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
| Vines | English Ivy, Ivy Pillar, Ground Ivy, Hanging Ivy, Virginia Creeper, Climbing Rose, Bougainvillea, Wisteria, Hops, Passion Vine, Jungle Liana, Spanish Moss |
| Fields | Wheat, Barley, Rye, Oats, Rice, Corn, Sunflower, Rapeseed, Potato, Sugar Beet, Cotton, Soybean |
| Vegetables | Carrot, Beetroot, Radish, Onion, Leek, Cabbage, Red Cabbage, Lettuce, Cauliflower, Broccoli, Tomato, Pepper, Chili, Eggplant, Cucumber, Peas, Pumpkin, Zucchini |
| Fruit | Apple, Pear, Plum, Cherry, Peach, Orange, Lemon and Olive Tree, Grapevine, Pineapple, Watermelon, Melon |
| Berries | Strawberry, Raspberry, Blackberry, Blueberry, Red Currant, Black Currant, Gooseberry, Elderberry, Sea Buckthorn, Hawthorn, Dog Rose, Holly |
| Ponds and lakes | Water Lily, Pink Water Lily, Giant Water Lily, Lotus, Frogbit, Duckweed, Water Hyacinth, Cattail, Yellow Iris, Bulrush, Arrowhead |
| Rivers | Water Crowfoot, River Pondweed, Milfoil, Tape Grass, Water Moss, Watercress |
| Ocean | Giant Kelp, Bull Kelp, Seagrass, Eelgrass, Sea Lettuce, Bladderwrack, Sargassum, Red Algae, Sea Anemone, Staghorn, Fire, Pillar, Brain and Table Coral, Sea Fan, Tube Sponge, Barrel Sponge |
| Dead wood | Dead Oak, Dead Pine, Dried Tree, Snag, Stump, Fallen Trunk, Log, Birch Log, Dead Palm, Dry Bush |
| Alien trees | Lantern Cap, Corkscrew Tree, Bladder Tree, Strider Tree, Terrace Tree, Veil Willow, Shard Spire, Parasol Tree, Reservoir Tree, Cinder Spruce, Braidwood |
| Alien plants | Maw Pitcher, Starmoss, Grasping Bush, Shardback, Spore Puffer, Curlgrass, Watching Stalks, Lure Blossom, Moonbell, Cortex Mound, Razor Rosette, Lolling Tongue, Wire Fern, Clutch Pods, Vent Pipes, Ember Grass, Lamp Reed, Pin Carpet |
| Alien vines and water | Snare Vine, Veil Vine, Choker Vine, Ghost Lily, Abyss Fan, Tide Lantern, Siren Anemone |

Every one is a preset for the same growth system: open it, move any slider, and it is a new species.

### Fruit

![Crops, vegetables, fruit and berries](docs/images/crops.png)

Ears, berries, apples and turnips are one system (`Fruit.cs`): a shape, a place to grow (crown, stem, tip, ground or root)
and a colour. They are closed solids without a texture, so they cost triangles but hardly any overdraw. In every style but
Realistic, fruit in crowns is drawn 1.6 times its real size, or it would be lost among large leaves.

### Vines

![Vines](docs/images/vines.png)

Vines hold on to something your game provides. Origins are made for that:

| Climbs on | Where to put it |
|---|---|
| Wall | the wall's face is at z = 0 and the plant is in front of it, on +Z |
| Pillar | around the Y axis; "Pillar radius" is the trunk's |
| Ground | creeps outwards from the origin |
| Hangs down | strands start at the plant's height and end near y = 0 |

The surface is flat or round: vines don't follow bumps or corners. The first three end in a very light LOD3 instead of
a billboard, whose crossed pictures would stick out of the wall. Only hanging vines sway.

### Water plants

![Water plants](docs/images/water.png)

| Plant | Where to put it |
|---|---|
| Lilies, lotus, frogbit, duckweed | the origin is the water's surface; stalks don't reach down to the bottom |
| Everything else | the origin is the bottom, or the bank |

"Current" bends weeds and grasses towards +X: turn the plant to match your river. The shape is baked in; the sway on top
comes from the same vertex data as wind. Corals and sponges have none, so they stand still. Duckweed is a six-triangle
sheet in the styles with leaf textures. Low plants on the water get a light LOD3 instead of a billboard.

### Alien plants, and glow

![An alien grove at night, rendered in Godot](docs/images/alien-night.jpg)

Any plant can glow: set the strength under "Glow" and choose what lights up (tips, the inside of caps and pitchers, spots,
fruit, flowers, veins). "Night" above the 3D view shows it. Mushroom caps and pitchers are one shape in `Cup.cs`, drawn by every style.
"Corkscrew" winds a trunk, "Curled tips" rolls up stems and blades, and "Crystal" and "Eye" are fruit shapes: all of them work on any plant that stands by itself.

![All 36 alien plants by day and by night](docs/images/alien-all.png)

![Ten of them in all six styles](docs/images/alien.png)

## Styles

![Oak, pine, bush and grass in all six styles](docs/images/styles.png)

| Style | Built from |
|---|---|
| Stylized | leaf cards with soft normals around dark solid cores |
| Low-poly | faceted solids |
| Voxel | merged blocks; the budget decides the block size |
| Realistic | twigs with real leaf shapes, bark with relief, normal maps; budgets are 2.5 times higher |
| Retro | crossed cards with 64x32 unfiltered textures |
| Toon | smooth solids with an ink outline built as geometry, so no shader is needed (trees and bushes) |

## Where things are

| To do this | Look at |
|---|---|
| Add a slider | a row in `PlantParameters.All`; the UI, randomizer and locks pick it up |
| Switch conifers between branches and layers | `ConiferForm` in the recipe, "Conifer shape" in the app |
| Add a species | a preset in a region in `Species.cs`, `Species.World.cs`, `Species.Crops.cs`, `Species.Water.cs` or `Species.Alien.cs`; no code |
| Add an art style | `PlantStyle` and a row in `StyleTraits`; voxels have their own `Voxelizer` |
| Change export | `GlbWriter`, `PlantExporter` |
| Change the 3D view | `BadVeggies.Rendering` (GL calls, shared with the benchmark), `PlantViewport` (camera, input) |

`BadVeggies.Core` has no dependencies. The CLI's `sheet` command renders every species, style and level to one PNG;
`--species "Oak,English Ivy"`, `--style realistic` and `--size 400` narrow it down; `--night yes` and `--levels all` show glow and every level.

## Exported files

`<name>_LOD0.glb`, `_LOD1`, `_LOD2`, `_Billboard`, a thumbnail and `<name>.veggie.json` (the recipe).
Each level's suggested switch distance is the custom property `maxDistance` (metres) on its node.
Realistic plants carry a 1024x512 texture and normal map on LOD0, which makes that file up to about 2 MB, and half-size textures without a normal map after that.
Plants that glow have an emissive texture on the same coordinates, still in one material. Strengths above 1 use the optional
`KHR_materials_emissive_strength`; for a halo around them, switch on bloom in your engine.
Units are metres, +Y up, origin at the base. Vertex colour is `COLOR_0` (linear).
Wind weights are in `TEXCOORD_1`: x = bend (0 at the ground, 1 at the top), y = leaf flutter.
