# BadVeggies World

An 8 km island for Godot 4.8 (.NET) where every plant is a BadVeggies export. It exists to prove the exports in a
real engine: they go through Godot's normal glTF importer, and nothing here uses the generator's code.

![Sunset between birches](../docs/images/world-sunset.jpg)

Open this folder in Godot 4.8 .NET and press play. The first start builds the island (about 10 seconds) and caches it in `.godot`.

| Key | Does |
|---|---|
| click, mouse, WASD, Shift, Space | look, walk, run, jump |
| E | open or close the door in front of you; talk to the blacksmith; lift a log or put it down; use the saw bench; take planks; open a chest you built |
| M | build furniture from planks: click puts it down, the wheel turns it, right click leaves it |
| X | take apart the piece of furniture you look at; on a boat, go ashore |
| 1 to 8, or the wheel | on foot: take what is in that slot of the hotbar: 1 axe, 2 pickaxe, 3 spade, 4 fishing rod. The same key, or Q, puts it away |
| click, or hold | swing what you hold. The axe chops trees, and once they lie there, chops them into logs; the pickaxe mines ore and the rock of caves |
| hold and let go, click | with the fishing rod: cast, strike when the float goes under, then hold to reel in |
| left, right, middle | with the spade: dig, heap up, level the ground to your feet |
| I or Tab | open or close your pack |
| right click, or hold | pick fruit, vegetables and grain |
| O, K, B, J | go to the next vein of ore, the next cave, the blacksmith, the saw bench |
| L | lantern; in a cave it lights by itself |
| F | fly or walk; Q and E go down and up, also under water; the wheel sets the speed |
| G | glide by itself |
| Ctrl and 1 to 9, 0 | viewpoints; 0 is the village |
| R | the reef, under water |
| [ ] and T | change the time of day, let it pass |
| C, H, F12 | clouds, help, screenshot |
| F5, F9 | save; start a new world (twice, to be sure) |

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

## Saving

The island remembers what you do to it. It saves every minute, when you leave, and with F5, and the next start goes on from there.

- **What is kept.** The ground you dug, rock and ore you mined, lumps that still lie about, trees with a notch in them, fallen ones, logs and stumps, picked fruit and crops, doors you left open, things you put down, furniture and what is in it, how good you are at woodworking, smithing and fishing, what you have caught, your spare tools and what lies in the forge, your coins and what the merchant has bought lately, your boats, the time of day, the factions with all their ships, what you carry, your tools and what the smith is making, where you stand, even on board of a ship under way. Animals and villagers begin their day anew.
- **How.** Only what differs from the first island goes into the file (`SaveGame.cs`), usually less than 100 KB. Each system has a `Store` and a `Restore`. What everybody shares is kept apart from what belongs to one player, because a server would need it that way.
- **Safety.** `Saves.cs` writes a new file and swaps it in only once it is complete; the one before stays as `island.save.bak` and steps in if the last one is damaged. Nothing is ever deleted: F9 puts the old world aside under its date. To get it back, name it `island.save` again.
- **Where.** In `saves` in Godot's user folder. An `override.cfg` beside `project.godot` can change that on one computer:

```
[badveggies]
save_folder="E:/somewhere"
```

Starting the game with any option after `--` neither reads nor writes your world. `-- --save <file>` uses a file of its own. To test it all, run
`-- --shots <folder> --save <file> --remember act`, then the same with `look`: the first changes something of everything and saves, the second reads it and lists every difference.

## The rocks

All rocks are [BadRocks](https://github.com/badsadcode/BadRocks) exports, and only files are used. `make-rocks.ps1` makes them from `rocks/rocks.batch.json`.

- **Loose rocks** follow the ground: granite around the inlet, with moss in the woods, sandstone in the dry west, red in the outback, limestone in the south, slate and granite on the mountains, rounded stones in rivers and on beaches. `Planting.cs` places them.
- **Landmarks** are a few hundred large ones that `Landmarks.cs` places at the start: arches, hoodoos and buttes in the desert, granite domes in the savanna, karst towers in the rainforest, stone circles and tors in the meadows, sea stacks off the coast. Trees, animals and boats keep clear of them.
- You can bump into every rock, and climb those that are not too steep. The body for that comes with the export.

`-- --shots <folder> --rocks walk` lists all landmarks and sends somebody at each of them from eight sides, to see whether a rock lets them in.

## The cave and the mine

![The mine's mouth in the evening, the way out, the lamps on the way up, and a room of the cave](../docs/images/world-caves.jpg)

Lipowo has a copper mine in the hillside 300 m to the north, and 600 m south of the village there is a limestone cave with dripstone, pools and bats. You walk in from
the meadow; nothing is loaded on the way. Both are [BadCaves](https://github.com/badsadcode/BadCaves) exports, and what stands in the mine comes from
[BadProps](https://github.com/badsadcode/BadProps), made to measure for each spot. `make-caves.ps1` makes everything from `caves/caves.batch.json`.

- **The mouth.** BadCaves gets a cut-out of our ground (`-- --caves cut:name,x,z,turn`) and fits a mouth into it. Patches of terrain with a mouth in them use `terrain_hole.gdshader`, which leaves out the hole; all others cost what they did.
- **Light.** Every corner knows how far it is from the open air, and that dims sun and sky (`cave.gdshader`). Your eyes get used to the dark, the lantern lights when it is needed, and the mine has lamps.
- **Speed.** Each part lists the parts that can be seen from it. Where nothing outside can be seen, nothing outside is drawn.
- **Mining.** With the pickaxe you can dig in any direction, up to 12 m from the passages. `Cavern.cs` swaps the part you hit for the same surface in blocks and makes the changed ones anew from the rock (`MinableRock.cs`, a copy from BadCaves). Ore, lamps, timber and dripstone come off when their rock is gone.
- **From above.** The ground can be dug 5 m deep and the passages lie deeper; at the mouth, where they don't, nobody can dig.

| Option | Does |
|---|---|
| `--caves survey` | lists hillsides that would suit a cave |
| `--caves list` | prints places inside for `--at` |
| `--caves walk` | walks through every passage and pushes at the walls |
| `--caves mine` | mines all ore, digs a tunnel and a pit, and walks again |
| `--shots <folder> --dig caves` | tries the pickaxe inside and the spade above, with pictures |

The roof never falls in, timber or not. You can walk through timber and rails. Mined rock stays mined, see [Saving](#saving).

## The water

![Lilies on a pond, the loch shore, a coral reef and a kelp forest](../docs/images/world-water.jpg)

![Rivers and lakes from the air, a mountain stream among redwoods, a lake with lilies and an evening on another](../docs/images/world-rivers.jpg)

**Rivers and lakes.** `Waterways.cs` lets rain run down the finished island. Hollows that collect enough of it become lakes and ponds,
and where enough water comes together a stream starts: 38 rivers, about 39 km. It then digs the beds, bends the rivers on gentle ground
and lets them end in a lake, a larger river or the sea. The village keeps its ground. The current carries ripples, foam and swimmers;
steep stretches turn white. From more than 400 m away rivers are painted on the ground, lakes are always drawn.

A river wells up in a small pool between mossy boulders, runs off as a brook a metre or two wide and grows over the next 260 m. After that its width
keeps changing: narrows and pools, broad stretches with gravel bars on flat ground, and a wide mouth. Each bank has its own bays, and bends are
deepest on the outside. The ground has a sample every 4 m, too coarse for a brook, so the shader draws its edge within a wider bed (`Waterways.Narrow`).

**Stones in the rivers.** `RiverStones.cs` places about 5,000 stones and boulders, more of them in rapids. Each knows its own outline at the waterline.
The shader gets the 32 nearest and works out the foam for every pixel (`river_rocks.gdshaderinc`): it hugs the stone, piles up in front and drifts away in torn threads behind.

`-- --rivers list` prints every river with its widths and places to look at with `--at`.

There are no waterfalls, digging does not change the water, and boats only sail on the sea.

| Where | Grows |
|---|---|
| Shores of rivers, lakes and the inlet | cattails, bulrush, yellow iris, arrowhead |
| Lakes, ponds and calm shallows | lilies, frogbit, duckweed; in the swamp also lotus and giant lilies |
| Beds of rivers and the inlet | crowfoot, pondweed, milfoil, tape grass, bent by the current |
| Southern and eastern coast | coral reefs, sponges, anemones, seagrass, sargassum |
| Northern and western coast | kelp forests, bladderwrack, red algae, sea lettuce, eelgrass |

Weeds shrink to fit the depth and are left out where they would stick out of the water. Submerged plants are drawn up to
80 m (kelp 120 m), since water hides anything beyond. You can dive, but only while flying; on foot you wade in and then swim at the surface.

![Waves breaking and running up a beach, and a longship with its bow wave and wake](../docs/images/world-surf.jpg)

**Surf.** On open beaches waves slow down, bend towards the shore, break in stretches and run up the sand. `Shore.cs` works out the distance to the waterline and how open each coast is, so the inlet and the swamp stay calm. `surf.gdshaderinc` draws the waves and `Swell.cs` repeats them, so boats and swimmers go up and down with them.

## The village

![The village green with the chapel, the tavern, a cottage and the smithy](../docs/images/world-village.jpg)

Twelve homes, a tavern, a smithy, a chapel, a windmill and fields, on the east shore of the inlet. It is a
[BadVillages](https://github.com/badsadcode/BadVillages) export, and as with the plants only files are used:

1. `village/land.r32` is the island's ground there: 61 x 61 heights, 4 m apart, around x 640, z 720.
2. BadVillages builds on it and hands the ground back in the same grid, with streets and plots graded in.
3. `Settlement.cs` puts those heights into the island before anything reads them, so terrain, plants and your feet agree.
4. A picture of roads and fields is laid over the grass, and a second map keeps the forest out.

The village's trees are swapped for BadVeggies ones and can be chopped like any other. Buildings and furniture stop you when you walk;
fences, carts and trees do not.

`make-village.ps1` rebuilds it from `village/village.village.json`; change that recipe for another village.
Recipes from older versions of BadVillages keep the village they had; `"styleFurniture": true` in this one asks for furniture that suits the style.
Its buildings share one texture and a normal map. The models carry no tangents, so `building.gdshader` works out the direction of the bumps itself.
If the island itself changes, `land.r32` has to be cut anew, and the game says so at the start.

## Inside the houses

![A cottage by day and by firelight, the chapel and the tavern at night](../docs/images/world-houses.jpg)

Every building but the windmill can be walked into: homes, barns, tavern, smithy and chapel, 37 rooms in all.

- **Models.** BadVillages exports a second model with rooms for each building (`_inside.glb`). It stands in for the closed one within 34 m, so houses further away cost what they did before.
- **Furniture.** BadVillages says what stands where, and [BadProps](https://github.com/badsadcode/BadProps) makes a piece for each place, in the colours of the village. `make-props.ps1` does that after `make-village.ps1`; barrels, carts, haystacks and the like in the yards come from there too. A place without a file in `props` keeps the piece that came with the house, such as the chests and cupboards painted with flowers.
- **Walls.** `Solids.cs` stops you at the real triangles, without the physics engine. Furniture counts as boxes. Knee-high steps are climbed.
- **Light.** The sky would light a closed room as if it had no roof. At the start, `Interior.cs` sends rays through each building and stores in a small 3D texture how much daylight comes in with the door shut and open, and how far the fires shine. It takes about two seconds. The amounts are raised a lot, since real rooms with such windows are nearly black. No lamps, no extra shadow maps.
- **Eyes.** The exposure rises when you step inside, so the view through the window gets brighter too.

From more than 34 m a house looks shut even if you left the door open. Trees and crops can be reached through walls. Stained glass glows, but throws no light into the room.

## The villagers

Twenty-one people live in the village. The smith hammers and works the bellows, the bard plays by the well and in the tavern, the
fisher stands on the shore, and in the evening they go home, eat and sleep. They open doors for themselves, walk around whatever is in
the way, and wave when you come close.

They come from AvatarLab, and again only files are used. `make-people.ps1` exports everybody named in `people/recipe/people.json`, in
three levels of detail; it needs Node.js and an AvatarLab checkout. Who does what, where and from which hour is a table in `Cast.cs`:

```csharp
new("miller", [
    (6, [D("@715,615,-115", "idle_armscrossed", 60), D("Cart.3", "idle_relaxed", 30)]),
    (18, [D("Tavern/TableSet_2#1", "sit_eat", 200)]),
    Sleep(21.5f, "HouseF.2/Bed_1")]),
```

A place is a piece of furniture in a house, a seat at it, a door, or a spot in the open; `Places.cs` explains how to write each.

The bellows in the smithy have no animation of their own: `Person.Grasp` says how high the smith's hands are, `Homes.Pump` passes it on, and the shader moves the
upper board and the leather with them. Another thing that moves with somebody's hands needs its clip in `Movements.Hands` and a rule like `Interior.Gives`.

## The living world

The island has four factions, and they get on with their lives whether anybody is watching or not. You can see their
ships; everything on land, and the news, is only text so far.

| | |
|---|---|
| The Lipowo Folk | Farmers and woodcutters. They want to be left alone and are not very good at it. |
| The Northmen | Two halls in the north and west, with longships. Traders until the jarls swear an oath, then raiders. |
| The Salt Guild | Make all the salt, count all the silver, and buy most of their bread. |
| The Vegetable Kingdom | Sir Leekalot's lot. At war with everybody. Those who lose a fight end up as soup. |

Everybody needs food, timber and salt, and nobody makes all three. So traders walk, drive ox carts and sail; settlements
grow, starve, send out settlers and fall; factions quarrel, go to war and buy peace with silver. Without salt, food rots.
If a faction is wiped out, survivors come back after a while. When the Vegetable Kingdom gets too big, rabbits find it.

It is a copy of the engine of [BadFactions](https://github.com/badsadcode/BadFactions), rebuilt for this game:

- `src/Factions` is the simulation, without any Godot. `Simulation.Step()` moves the world by five minutes and
  `WorldClock` feeds it real time: a day takes an hour. `Travel.Where` says where a group is on the island.
- `src/Voyages.cs` puts its ships on the water.
- `factions/pack.json` holds goods, ships, goals, luck and the tuning numbers; `Rules.cs` explains those.
- `factions/world.json` holds the places, the routes between them and the factions.
- `factions/routes.json` is made by the lab: real ways over the island, round mountains and lakes, and through deep water.

Reputation, friendships and jobs belong to a player by name, and every call that a player makes is checked, so that a
server can own the world later. There is no networking yet.

### Its ships

![Ships of the living world at sea, on board and at anchor](../docs/images/world-ships.jpg)

Press N to meet the next ship at sea. The ships that lie off Lipowo, Skarvik, Saltgate and Ravnsund are the ones those places own;
if one is missing, it is out trading, fishing, on patrol or raiding, and you can meet it on its route. Climb aboard and it takes you along.
Stand beside a ship to read whose it is and where it is bound. Sails show the colour of the faction. Without wind from the side or behind, square-rigged ships row.

- All speeds in `pack.json` are metres per second as you see them. `dayMinutes` turns them into distances per day: once round the island for a longship.
- Ships keep to starboard, go round boats in their way, and never leave their schedule for long. They stop for nothing.
- A ship that the sea takes sinks. One at a time, seldom, and usually where nobody looks.
- At most two ships near you have people on board. The oars still move by themselves.
- The sun does not follow the world's clock yet. The world begins on day 30 each time; nothing is saved.

`-- --world 5` starts another world. `-- --shots folder --voyages all` watches the ships for four days and takes pictures.

### Running it as text

`factions/lab` runs it all from the command line, from this folder:

```
dotnet run -c Release --project factions/lab -- news 4 200     what people hear in world 4 in 200 days
dotnet run -c Release --project factions/lab -- years 10 1     ten worlds for a year, in numbers
dotnet run -c Release --project factions/lab -- routes         find the ways again after changing world.json
dotnet run -c Release --project factions/lab -- check          what must hold after any change
```

## The animals

![Cows by the tavern, sheep at the windmill, elephants and giraffes in the savanna, an Asian elephant in the rainforest, zebras](../docs/images/world-animals.jpg)

About 31,000 animals of 118 kinds live here, most of them in the sea, each where it belongs: bison, boar, deer and wolves around the inlet, elk and bears
among the redwoods, elephants, giraffes and lions in the savanna, ibex in the mountains, crocodiles, ducks and gulls at the water.
The village keeps cows, sheep, horses, goats, pigs, hens, geese, two dogs and three cats.
They are [BadWildlife](https://github.com/badsadcode/BadWildlife) exports, and again only files are used.

They graze, wander, look around and keep to their herd. Come close and they stop chewing and stare; closer still and one bolts, and
the others follow. Standing still or walking gets you nearer than running. Elephants, lions and bears barely care. Birds
take off, circle and land again, ducks paddle, crocodiles head for the water, and the dogs come to say hello. Nobody attacks anybody.

- **Drawing.** A skeleton for every animal would be too expensive. `AnimalModel.cs` works out every movement once, as a texture of bone positions, and the shader bends the mesh with it. All animals of a kind and level are one draw. With 45 to 160 of them in view, the difference in GPU time was lost in the noise.
- **Behaviour.** `Animal.cs` has all of it, in about half a microsecond per animal and frame. `Footing.cs` knows trees, rocks, fences, walls and water, so they walk around things.
- **Who lives where** is in `Habitats.cs`. Herds exist within 460 m of you and are the same when you come back, but start again from where they first stood.

![A bullfrog drifting, a toad in the grass, a fruit bat out at dusk, bats asleep on branches, and a colony under the chapel's beams](../docs/images/world-frogs-bats.jpg)

Frogs sit by the water and drift in it with their legs out, toads and dart frogs keep to the undergrowth. Bats sleep by day, upside down,
in trees and under the beams of the chapel and some barns. They leave around sunset and come home one by one at dawn. Chop their tree and they move to another.
`Wind.cs` repeats the wind of the plant shader, so that a bat stays on its branch when it sways. They are as small as real ones, so look closely.

![An orca and a sailfish leaping, sea lions, koi, clownfish, salmon in the kelp, hammerheads, and two spiders on their threads](../docs/images/world-sea-spiders.jpg)

The sea is full too. Clownfish, angelfish and rays live on the coral side of the island, salmon, belugas and orcas on the kelp side, koi, pike and
catfish in the inlet, and piranhas in the one deep pond of the swamp. Sharks, dolphins and whales swim farther out. Dolphins and whales come up to breathe, and
whoever can leap does so now and then. Seals, sea lions, walruses and elephant seals lie on the northern and western beaches. Fly under water (F, then Q) to meet the rest.

- **Shoals.** `Swimming.cs` lets one point wander through water that is deep enough, and the fish keep a place around it. What the murk hides is not drawn, and most of it is not moved either.
- **Spiders.** Garden spiders and black widows hang on threads from branches, house spiders from the ceilings of the village. Come close and they climb up. Tarantulas, wolf and jumping spiders walk. All are life-size, so most are easy to miss.

Nobody hunts: sharks and tuna ignore each other. Leaping animals pass through each other, and seals don't fish.

Bats leave a barn straight through the roof. Birds and bats may fly through a treetop, a chopped tree still gets walked around until you have been away, and the tall savanna grass hides whatever is small.

To change an animal, edit its recipe in `animals/recipes` and run `make-animals.ps1`; it needs the BadWildlife repository next to this one.
`-- --shots folder --animals census` counts everybody and looks for animals stuck in trees or walls, `--animals wild` photographs every kind at home (`--hour 20` for the night shift), `--animals leaps` waits for those that come out of the water,
and `--animals none` leaves them out, to measure what they cost.

## The boats

![A sloop and a longship under sail, the bay below the village, on board a knarr, a rowboat in the shallows, and a fishing boat](../docs/images/world-boats.jpg)

Twenty boats of ten kinds lie around the island, six of them in the bay below the village. They come from [BadShipyard](https://github.com/badsadcode/BadShipyard);
`make-boats.ps1` makes them again from `boats/recipes/`. Swim or wade to one and press E to climb aboard, then E again at the helm.

| Key | At the helm |
|---|---|
| W S | More or less sail; in a boat without sails, row ahead or back |
| A D | Steer |
| Space | Row, on ships with both sails and oars |
| V | Look from outside |
| E | Let go. She sails on while you walk about |
| X | Go ashore |

- **Wind.** It always blows from the north-west, as the trees show. Nobody sails straight into it, and square sails want it from the side or behind. Sails trim themselves.
- **Swell.** `Swell.cs` and `swell.gdshaderinc` hold the same four waves, so boats ride the water you see. There are none in the shallows and hardly any in the inlet.
- **Bow wave and wake.** Water piles up at the bow, runs off as a V and stays white behind the stern, more so the faster you go (`wake.gdshaderinc`).
- **Made for play, not simulated.** Boats go about twice as fast as real ones, because the island is large. They stop at the shore and at each other, and cannot sink or capsize.
- **Splashes.** Whoever leaps throws up water where their body breaks the surface, on the way out and again on landing, and leaves rings. The nearest and biggest splashes come first; there are eight at a time.
- **Water stays out.** The sea is not drawn inside the four nearest hulls.
- **On board.** Low rails hold you unless you jump. The sloop has a cabin with a door, a hatch and a chest.

These boats have no crew; the ships of the living world do. There is no jetty and no saving where you left a boat. Animals swim straight through hulls.

`-- --shots folder --boats all` tries every boat on every course and walks about on deck, `--boats voyage` sails two of them from the village to the open sea.

## Crops and vines

![Potatoes, grain and corn, grapes beside the wheat, creeper on a barn and ivy on birches](../docs/images/world-fields.jpg)

| Where | Grows |
|---|---|
| Fields | wheat, rye, barley; corn, sunflowers, potatoes, cabbages, pumpkins, beets, carrots, peas, strawberries, raspberries, grapes and hops on posts |
| Kitchen gardens | a different vegetable in every row; sunflowers along some fences |
| Orchard and gardens | apple, plum, cherry and pear trees, all of them choppable |
| Walls | climbing roses on houses, creeper and ivy on barns, ivy behind the chapel |
| Woods around the inlet | raspberry, blackberry, elder, hawthorn, dog rose; ivy on trunks and on the ground |
| Redwoods | blueberry, blackberry, holly, ivy |
| Rainforest, swamp | lianas; Spanish moss |

BadVillages exports its fields only as part of the ground picture, so `Farm.cs` reads them back from it: opaque patches
are fields, the furrows give the direction of the rows and the colour of a strip decides what kind of crop it gets.
A new village therefore gets its crops by itself; only the orchard has a fixed place, in `Planting.cs`.
Ivy, lianas and moss vanish at the first blow against their tree.

## Picking

![An apple tree and a tomato plant being picked bare, and a swath cut into the wheat](../docs/images/world-picking.jpg)

Right click takes a handful from whatever you look at; hold it to go on. Fruit leaves the plant bare, vegetables come out whole,
sunflowers lose their heads and grain is cut to stubble a swath at a time. Holly is left alone, it is poisonous.
It all goes into your [pack](#the-pack).

A picked plant stays the instance it was. BadVeggies numbers the fruit in `TEXCOORD_2` (`--pickable yes`), one number per plant
says how much is gone, and the shader folds that fruit into a point. No second model, no extra draw call.
What flies into the pack is the plant's `_Fruit.glb`. From far away, where the plant is only a picture, fruit is painted over with leaf colour.

You still walk through crops, and there is no sound. What you picked stays picked, see [Saving](#saving).

## Chopping

![A sequoia falling, a felled willow, a redwood stump and a felled kapok](../docs/images/world-chopping.jpg)

Every tree can be felled; thick ones take more hits. It falls away from you, the crown slumps where it meets the ground,
and three more hits, fewer with a [better axe](#the-blacksmith), turn it into logs. The pieces come from the plant's `_Chopped.glb`, so stump, trunk and logs match.
Untouched trees cost nothing extra: they stay multimesh instances until the first hit.

Falling trees pass through their neighbours and through houses, there is no sound, and nothing grows back.

## Logs and planks

Look at a log and press E to lift it onto your shoulder, one at a time. You walk slower the bigger it is, can't run, and have no hands for anything else.
E puts it down again. The thickest logs, like the lowest ones of an old oak, are too much for one person (`MostCarried` in `Lumber.cs`).

The saw bench stands on the green, not far from the well (J takes you there). E lays the log on it, and holding the left button saws. The first cut only takes off bark,
and after that every cut gives a plank: 2 to 16 of them, by how thick the log is. They land on a stack behind the bench, one stack for each wood.
E takes as many as you can carry and still run, but at least one. You can stop in the middle of a cut and go on later, also after a restart.

`data/woods.json` says which trees give which wood, and the colours of the boards and their grain. There are ten woods. Palms, bamboo and cacti are in none of them and
can't be sawn. For another wood, add it there and add its plank to `data/items.json` with `"stacked": true`. 
The bench, the whipsaw, the planks and the sawdust come from [BadProps](https://github.com/badsadcode/BadProps); `make-props.ps1` exports them. Planks are raw wood there, one
model for all, and `raw_wood.gdshader` gives them their two colours. The bench and the whipsaw are `--look rustic`, old and worn, while planks are freshly sawn. The open side of a log has no texture: `timber.gdshader` works its grain out.

Sawing, planks and logs put down can be heard if `sounds/` holds `saw_stroke_01.ogg`, `plank_drop_01.ogg`, `log_thud_01.ogg` and so on, mono, as many of each as you
like. The ones made for this game aren't in the repository, because their licence forbids sharing them as files. Without them the game is just quieter.

## Furniture

M opens a window with everything that can be built from planks: stool, bench, table, chest, shelf, cupboard and bed, each in any wood you have planks of. After "Build"
the piece stands in front of you. Look where it should go, turn it with the wheel and click. It goes on level ground, on gentle slopes and on the floors of houses, and moves
nearer when something is in the way. The planks are gone only once it stands. X takes it apart again and gives all of them back.

E opens a chest. A click moves one thing between chest and pack, Shift and click all of its kind. A common one holds 150 kg, and no planks: they are longer than the chest.
A chest has to be empty before you can take it apart.

`data/furniture.json` says what there is, how many planks it takes and how much goes into it. For another piece, add it there and export its model in raw wood as
`props/fit_<id>.glb`, with `fit_<id>_stylized.glb` for bad work and `fit_<id>_neat.glb` for good work if you like, see the end of `make-props.ps1`; a part called `lid` opens with the chest. The pictures in the window are the models themselves.
All but the bed come in three looks: `--look stylized`, where boards sag and legs are bent, for crude and common work, `--look rustic`, straight but worn, for fine work, and neat ones above that.
`"look"` in `data/qualities.json` says so. Stylized and rustic models share textures of their own, `badprops_rustic_crafted_*.png`. The game sees from the model which ones it needs.

You bump into furniture, but villagers and animals walk through it. Nobody can sit or sleep on it, and nothing can be put on a table or a shelf.

### Woodworking

Sawing and building make you better at woodworking. The skill has 13 levels, and the build window shows the level and how far it is to the next. What you build is crude, common, fine,
excellent or a masterwork, and the window says which before any planks are gone. There is no luck in it: it depends on the level, on the piece (a chest is more work than a stool) and on the
wood (oak, beech, maple and fruitwood are harder than pine, acacia is the hardest). The tooltip of a piece says what counts and which level the next quality takes. Nothing is locked: a beginner
can build a bed, just not a good one. A better chest holds more, from 120 to 195 kg. Crude and common pieces are crooked, fine ones straight but worn, and
from excellent on there isn't even a crack. The bed looks the same in every quality. Each level also makes the saw a little faster.

Bigger and harder things teach more, and the same piece in the same wood teaches less every time, down to a quarter. What you took apart and only build again teaches nothing, so moving a chest is
free, but one stack of planks makes no master. Furniture from older saves is common.

`data/skills.json` says how much experience the levels take, `data/qualities.json` from which level work is how good and what that is worth. `"hard"` in `data/furniture.json` and `data/woods.json`
is how many levels more something takes. What each thing teaches is in `Skills.cs`.

## Digging and mining

![A copper vein as it lies, the same one dug free, a hole dug with the spade, and iron half mined](../docs/images/world-digging.jpg)

- **Limits.** The ground goes at most 5 m below or above where it was at the start. Under that is bedrock, and [caves](#the-cave-and-the-mine). Walls hold up to
  about 60 degrees; if you want it deeper, dig wider. The terrain is a height map, so nobody can dig sideways.
- **What stays.** The village, trees and landmark rocks keep the ground they stand on; fell a tree and its stump can be dug out. Grass and flowers
  go, bushes too. Ore keeps what it rests on until it is mined. Loose rocks and logs sink with the ground.
- **Water.** Rivers and lakes stay where they are: nobody digs in them, and beside them not below their level. Below sea level the sea fills every hole,
  also far inland. Water that runs along a dug channel would be a simulation of its own.
- **Ore.** `Lodes.cs` places about 70 veins from [BadRocks](https://github.com/badsadcode/BadRocks): copper, tin, iron, coal, salt, silver and gold, each
  where it suits the biome. A copper and a tin vein always lie near the village. Of most you see the top; some lie wholly under the ground, and only
  lumps on top give them away.
- **Mining.** With a worn pickaxe three blows break a chunk and its ore drops; walk over it to pick it up. Chunks that nothing holds up any more fall and break by themselves.
  An untouched vein is one instance; its chunks appear at the first blow.
- **How.** `Earthworks.cs` keeps only the changes, half a metre apart, in squares of 16 m that exist where somebody dug. The terrain gets finer patches there,
  and the shaders read the same changes from a texture. The land as it was stays available as `Island.Wild`, and decides what grows where.
  A stroke depends on nothing but its place and kind, so it could be sent to other players.

There is no sound. Salt, silver and gold are good for nothing yet but selling.

## The pack

I or Tab shows what you carry: ore, food and your three tools, with a picture, a weight and a few words about each. New things are
also told in the lower right corner as they come in. You can carry as much as you like, but with more than 60 kg you can't run.
"Drop" puts something on the ground in front of you. It stays there, also in a save, until you step away and walk over it again.

What can be carried is in `data/items.json`: a name, a weight, the tab it is under, a few words. To add something, add a line there, let
something give it (`pack.Add("apple", 3)`) and put a picture into `ui/items`. Never change an `id` once worlds were saved with it. The pictures are
taken from the game's own models:

    godot --path . -- --shots C:/some/folder --icons make

The frames, buttons and icons in `ui/` were made for this game; `ui/README.md` describes them. The fonts, Alegreya SC and Source Sans 3, are under
the SIL Open Font License, whose texts are beside them. `Items.cs` knows nothing of Godot: with more players, a server would keep one `Pack` for each.

## Selling

The merchant stands on the green from eight in the morning to six in the evening, except for a stroll now and then. Press E in front of them to see what
they would buy: planks, ore and food from your pack, and furniture. Nobody can carry a cupboard, so build it on the green, within 16 m of where the
merchant usually stands, and sell it there. A chest has to be empty. The coins are at the bottom of the pack; the blacksmith wants some of them.

A piece of furniture is worth more than its planks: 1.5 to 2 times as much, depending on how hard it is to make, times its quality, from 0.7 for crude to
3.5 for a masterwork. The merchant pays less for every further one of a kind, half after four pieces of furniture or 40 coins' worth of
anything else (three of a kind, if it is worth more than that), and forgets half of that in ten minutes of play. It makes no difference whether you sell one by one or all at once.

What things are worth is in the data: `worth` in `data/items.json` (coins for one; leave it out, and the merchant doesn't want it) and in
`data/qualities.json`. How prices fall and recover is in `Market.cs`, which knows nothing of Godot: there is one for the world, while the coins belong to
a player's `Pack`. `Trading.cs` is the window. The factions have an economy of their own, which knows nothing of this merchant yet.

## The blacksmith

You begin with a worn pickaxe, axe and spade. The smith in the village makes better ones, from six in the morning to six in the evening:
stand in front of the smith and press E, then click on one or press 1, 2 or 3. Ore and coins are paid at once. The smith goes to the anvil, and the tool is done when the hammer has
come down on it often enough, after half a minute or so. You can go away and will hear when it is ready; E in front of the smith gives it to you.

| | Ore for each tool | Coins | Swings take | Blows for a chunk of ore, or a trunk into logs | Blows to fell a tree | Earth per stroke |
|---|---|---|---|---|---|---|
| Worn | | | 100% | 3 | 3 to 14 | 100% |
| Bronze | 12 copper, 3 tin | 10 | 90% | 2 | 75% | 120% |
| Iron | 16 iron | 25 | 80% | 2 | 55% | 135% |
| Steel | 20 iron, 12 coal | 60 | 70% | 1 | 40% | 150% |

The smith offers the best you can pay for. If that is nothing, it is the best you have ore for, otherwise the next step up; nobody has to go through all of them. Copper and tin lie near the village,
iron in the Lipowo mine, and more of it with the coal further out.

`data/tools.json` holds the prices and what each metal is worth, `Gear.cs` what one player owns and what is being made; it knows nothing of Godot. `Smithy.cs` is the talk with the smith and the looks:
`tool.gdshader` recolours what is metal on the BadProps pickaxe, and shoes the blade of the wooden spade. The smith is the same person who works there all day.
An order only makes the anvil the preferred place, and the blows that count are the ones that throw sparks.

`-- --shots <folder> --dig all` digs, heaps up, levels and mines in several places and checks the limits. `-- --press N,O,Q` presses keys one after another.

## Smithing

You can make a pickaxe, axe or spade yourself in the village smithy, at any hour. It takes the ore that the smith would want, a plank for the handle, and a few coins for the use of the forge:
3 for bronze, 6 for iron, 12 for steel, much less than the smith asks for a finished tool.

1. Look into the fire and press E to choose a tool and a metal.
2. Hold the left button at the bellows until the metal glows. Coals alone don't get it hot enough.
3. E takes it out of the fire with the tongs, and E lays it on the anvil.
4. Hold the left button to hammer. It cools down, and cold metal doesn't give: back into the fire with it, and on you go.

Smithing is a skill like woodworking, with the same five qualities. Bronze is the easiest, iron counts as 2 levels harder and steel as 4, so a masterly steel axe takes level 13.
Every tool teaches something, half as much from the second one of a kind on. A better quality makes every swing quicker, fells trees in fewer blows and moves more earth, from
10% slower than common for crude to 20% quicker for a masterwork. How many blows ore takes depends on the metal alone. What the smith sells is always common.

A new tool goes to your hand if it is quicker than the one you use. All others are in the pack under Tools, where you can change to them, and the merchant buys them. Whatever the
smith's tools replace goes there too. There is one forge for everybody, and one piece in it at a time; if you leave with hot metal in the tongs, it goes back into the fire.

`Blank.cs` is the piece of metal: heat, blows, where it lies. It knows nothing of Godot. `Forge.cs` is the work and its looks, `hot_metal.gdshader` the glow, `Forging.cs` the window. How
hard a metal is, what it teaches, what the forge costs and what a tool of it is worth is in `data/tools.json`; `pace` in `data/qualities.json` is what quality does to a tool.
The hammer and the tongs are from BadProps. While you work, the smith goes to the anvil in the yard.

## Fishing

Take the rod, stand at any water, hold the left button and let go: the longer, the farther, up to 18 m. The float may dip once or twice while a fish only
tries the bait: you can see it come up and circle. Click when it goes under; too early or too late, and the fish is gone. Then hold the button to reel in while the fish rests, and let go
while it pulls, or the line snaps. Leave it slack for too long, and it shakes off the hook. The fish on the line is the one you get, at its real size;
the longer ones jump. It is yours once it is at the bank or alongside. It works from a boat, too, as long as you are not at the helm.

| Water | Fish |
|---|---|
| rivers | salmon, pike, catfish |
| lakes and ponds | goldfish, koi, pike, catfish |
| the inlet | goldfish, koi, salmon, pike, catfish |
| the swamp | piranhas |
| the warm sea, in the south and east | angelfish, pufferfish, moray eels; far out tuna, sailfish, swordfish |
| the cold sea, in the north and west | salmon; far out tuna, swordfish |

Catfish and eels want deep water and bite at night. Tuna needs 8 m of water, sailfish 12 and swordfish 20, so for these you need a boat. The merchant buys all of them,
whatever their length. The pack tells how many of a kind you caught, and how long the longest was.

Fishing is a skill. With practice fish bite sooner, there is more time to strike, they feel less strong, and the harder kinds bite more often. Swordfish, at level 10, are the hardest.

`data/fish.json` says where each fish lives, how deep, when, how often it bites, how long it gets and how hard it pulls. A new one also needs an animal in `animals/` that it looks
like, a line in `data/items.json` and a picture. `Angling.cs` is what happens under water; it knows nothing of Godot. `Quarry.cs` is the fish that you see on the line, `Fishing.cs` the rod, line and float. The rod is from BadProps.

## How it works

| File | Job |
|---|---|
| `Island.cs` | Heights from simulated uplift and river erosion, plus where forest grows. No Godot types. |
| `Waterways.cs`, `FreshWater.cs` | Where rivers and lakes are, their level and current, and the meshes of their surface. The first has no Godot types. |
| `Terrain.cs`, `terrain.gdshader` | Quadtree of patches sharing one grid; patches fold onto the next size, so no cracks or pops. |
| `Hands.cs`, `Hotbar.cs` | Which tool is in the hand, and the slots at the bottom of the screen. Four are still empty. |
| `Angling.cs`, `Fishing.cs`, `Quarry.cs`, `data/fish.json` | Which fish bite and how they fight; the rod, line and float; the fish on the hook. The first has no Godot types. |
| `Earthworks.cs`, `Digger.cs` | What was dug or heaped up; the spade and the pickaxe, and where they may be used. |
| `Blank.cs`, `Forge.cs`, `Forging.cs`, `hot_metal.gdshader` | Making tools by hand at the forge. |
| `Gear.cs`, `Smithy.cs`, `tool.gdshader`, `data/tools.json` | What the tools are made of, what that is worth and costs; the blacksmith. |
| `Market.cs`, `Trading.cs` | What the merchant pays, and the window to sell. |
| `Items.cs`, `data/items.json` | Everything that can be carried, and what one player carries. |
| `Furniture.cs`, `Designs.cs`, `Carpentry.cs`, `ChestWindow.cs`, `data/furniture.json` | What can be built from planks, putting it somewhere, and the windows to build and to fill a chest. |
| `Skills.cs`, `data/skills.json`, `data/qualities.json` | What a player has learned, and how good their work is. No Godot types. |
| `Sawmill.cs`, `Woods.cs`, `Woodwork.cs`, `raw_wood.gdshader`, `timber.gdshader`, `data/woods.json` | The saw bench, the kinds of wood, and what sawn wood looks like. |
| `Inventory.cs`, `Look.cs`, `ui/` | The window with the pack; frames, buttons, fonts and pictures for any window. |
| `Belongings.cs` | What somebody put down. |
| `Sounds.cs`, `sounds/` | Short sounds where they happen. |
| `Lodes.cs`, `Miner.cs` | Where ore lies; chunks, lumps and what falls down. |
| `Biomes.cs`, `Flora.cs` | Which part of the world each place borrows from, and what grows there. |
| `Planting.cs` | Where each single plant stands, computed from position alone. No tree is ever stored. |
| `Farm.cs` | Fields, gardens and creepers on walls, planted once at the start. |
| `WaterGarden.cs` | What grows in the water: which parts are fresh, warm or cold, and how deep each plant goes. |
| `PlantLibrary.cs` | Loads the `.glb` files. Switch distances come from each node's `maxDistance` property. |
| `PlantField.cs`, `plant.gdshaderinc` | Cells of multimeshes. The shader picks the level for every single plant and dithers the switch. Wind uses `TEXCOORD_1`. |
| `Settlement.cs`, `building.gdshader` | The village: where it stands, what it cleared, and one multimesh per model and level. |
| `Villagers.cs`, `Person.cs`, `Cast.cs`, `Places.cs`, `Paths.cs` | The people: who they are, what they do, where that is, and how they get there. |
| `PersonModel.cs`, `person.gdshader` | Their meshes and movements. All movements are in one texture and the shader bends the body; it also tells skin, cloth, leather, hair and metal apart. |
| `Trailer.cs` | Films the trailer shot by shot: `--fixed-fps 60 -- --shots folder --film all`. Needs ffmpeg. |
| `Sparks.cs` | What flies off the anvil when the hammer lands. |
| `Homes.cs`, `Interior.cs`, `Rays.cs` | Rooms: the near models, doors, and the light in them. |
| `Solids.cs`, `Explorer.cs` | Walking: floors, steps, walls, ceilings and jumping. |
| `Lumber.cs` | Aiming, hits, the fall, logs. The crown is not a soft body: `plant.gdshaderinc` bends it on a spring and presses it onto the height map. |
| `Harvest.cs`, `Picker.cs` | What each plant gives and what is left of it; aiming and grabbing. |
| `Spray.cs`, `drops.gdshader`, `splash.gdshaderinc` | Splashes, breath and the rings they leave on the water. |
| `Shafts.cs`, `shafts.gdshader` | Shafts of sunlight under water. The bright net on the sea floor is `caustics` in `common.gdshaderinc`. |
| `Atmosphere.cs`, `sky.gdshader`, `mist.gdshader` | Sun, scattering, volumetric clouds and their shadows, fog and exposure, all from the hour of the day. Under water the fog turns blue-green. |
| `water.gdshaderinc` | The sea (`water.gdshader`) and fresh water (`river.gdshader`). Refraction, reflection and foam, with `swell`, `surf` and `wake.gdshaderinc`; from below, a window onto the sky. |
| `Textures.cs` | Ground materials painted from noise at startup. |

Shadows cost the most, so trees cast them with LOD2 up close and with the 10-triangle billboard further out.

`make-plants.ps1` rebuilds `plants/` from `recipes/`. To measure and take pictures (user arguments go after `--`):

    godot --path . --resolution 1920x1080 -- --shots C:/some/folder
    godot --path . --resolution 1920x1080 -- --glide 40
    godot --path . --resolution 1920x1080 -- --shots C:/some/folder --chop oak_a,sequoia
    godot --path . --resolution 1920x1080 -- --shots C:/some/folder --pick apple_tree,wheat
    godot --path . --resolution 1920x1080 -- --shots C:/some/folder --houses all --hour 21

`--chop all` fells one tree of every kind, `--pick all` picks one of every crop bare.
`--houses all` tries every door, walks into every room and reports any that cannot be reached. `--at x,z,above,yaw,pitch,hour` without `--shots` starts the game at that spot.

## Importing BadVeggies plants into your own Godot project

- Set the scene importer's embedded image handling to "Embed as Uncompressed". The default unpacks every texture into its own file.
- Turn off "Generate LODs": the exports already are the levels.
