using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using BadVeggies.Core;
using Xunit;
using static Helpers;

public class PlantTests
{
    /// <summary>The other tests only see the preset's own form.</summary>
    [Fact]
    public void LayeredPinesStayInBudgetAndSurviveSaving()
    {
        var pine = Recipe("Pine", PlantStyle.Stylized);
        pine.ConiferForm = ConiferForm.Layers;
        Assert.Equal(ConiferForm.Layers, PlantRecipe.FromJson(pine.ToJson()).ConiferForm);
        Assert.True(Mesh(pine, 1500).TriangleCount < Mesh(Recipe("Pine", PlantStyle.Stylized), 1500).TriangleCount);
        foreach (int budget in new[] { 12, 50, 100, 300, 1000, 5000 })
            for (ulong seed = 0; seed < 20; seed++)
            {
                var mesh = Mesh(PlantParameters.Mutate(pine, 1, seed), budget);
                Assert.InRange(mesh.TriangleCount, 1, budget);
                AssertSane(mesh);
            }
    }

    [Fact]
    public void CrownFacesPointOutwards()
    {
        // Single-sided meshes: a flipped triangle would be a hole in the plant.
        var r = Recipe("Oak", PlantStyle.Stylized);
        var mesh = Mesh(r, 2500);
        int flipped = 0;
        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            Vertex a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b.Position - a.Position, c.Position - a.Position), a.Normal + b.Normal + c.Normal) < 0) flipped++;
        }
        Assert.InRange(flipped, 0, mesh.TriangleCount / 20);
    }

    /// <summary>Caps and pitchers are wound on a lathe. Inside out, they were black in the toon style and too dark in the others.</summary>
    [Theory]
    [InlineData("Lantern Cap")]
    [InlineData("Maw Pitcher")]
    public void CupFacesPointOutwards(string species)
    {
        foreach (var style in new[] { PlantStyle.Stylized, PlantStyle.Realistic })
            foreach (int budget in new[] { 300, 800, 3000 })
            {
                var r = Recipe(species, style);
                (r.LeafCount, r.StrandCount, r.ToothCount) = (0, 0, 0); // flat, so they have no outside
                var mesh = Mesh(r, budget);
                int flipped = 0;
                for (int i = 0; i < mesh.Indices.Length; i += 3)
                {
                    Vertex a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
                    if (Vector3.Dot(Vector3.Cross(b.Position - a.Position, c.Position - a.Position), a.Normal + b.Normal + c.Normal) < 0) flipped++;
                }
                Assert.InRange(flipped, 0, mesh.TriangleCount / 10); // lids are flat too
            }
    }

    [Fact]
    public void CrystalsPointAwayFromTheirBody()
    {
        var r = Recipe("Shardback", PlantStyle.Stylized);
        r.StemCount = 1;
        var mesh = Mesh(r, 2000);
        var center = Skeleton.Grow(r).Clumps[0].Center;
        int crystals = 0;
        foreach (var one in mesh.Vertices.Where(v => v.Fruit > 0).GroupBy(v => v.Fruit))
        {
            // The foot is inside the body, the point well outside of it.
            var distances = one.Select(v => Vector3.Distance(v.Position, center)).ToList();
            Assert.InRange(distances.Min(), 0, r.ClumpSize * 1.1f);
            Assert.True(distances.Max() > distances.Min() + r.FruitSize * 2);
            crystals++;
        }
        Assert.True(crystals > 10);
    }

    /// <summary>The ball glows, the pupil doesn't, and it looks away from the stalk.</summary>
    [Fact]
    public void EyesHaveADarkPupilAtTheFarEnd()
    {
        var eye = Mesher.BuildFruit(Recipe("Watching Stalks", PlantStyle.Stylized))!;
        float Light(Vertex v) => v.Uv.Y;
        var far = eye.Vertices.MinBy(v => v.Position.Y); // whole fruit hang by their stalk
        Assert.Equal(eye.Vertices.Min(Light), Light(far));
        Assert.True(far.Color.Length() < eye.Vertices.Max(v => v.Color.Length()) * 0.1f);
        Assert.True(eye.Vertices.Max(Light) > Light(far) + 0.1f);
    }

    /// <summary>Flowers and floating leaves have their own light: with only that one on, something has to be lit.</summary>
    [Theory]
    [InlineData("Moonbell", true)]
    [InlineData("Lure Blossom", true)]
    [InlineData("Ghost Lily", true)]
    [InlineData("Ghost Lily", false)]
    public void FlowersAndPadsGlow(string species, bool flowers)
    {
        foreach (var style in new[] { PlantStyle.Stylized, PlantStyle.LowPoly, PlantStyle.Voxel, PlantStyle.Toon, PlantStyle.Realistic })
        {
            var r = Recipe(species, style);
            if (flowers) r.GlowTips = 0; else r.GlowFlowers = 0;
            var mesh = Plant.Generate(r).Lods[0].Mesh;
            var map = mesh.GlowMap!;
            Assert.Contains(mesh.Vertices, v => map.Pixels[((int)(Math.Clamp(v.Uv.Y, 0, 0.999f) * map.Height) * map.Width + (int)(Math.Clamp(v.Uv.X, 0, 0.999f) * map.Width)) * 4 + 1] > 60);
        }
    }

    [Fact]
    public void OnlyPlantsThatGlowCarryAGlowMap()
    {
        foreach (var style in Enum.GetValues<PlantStyle>())
        {
            Assert.Null(Mesh(Recipe("Oak", style), 1000).GlowMap);
            var aliens = Species.Regions.Where(g => g.Region.StartsWith("Alien")).SelectMany(g => g.Plants).ToList();
            Assert.True(aliens.Count >= 36);
            foreach (string species in aliens.Select(a => a.Species))
            {
                var r = Recipe(species, style);
                Assert.All(Plant.Generate(r).Lods, l => Assert.Contains(l.Mesh.GlowMap!.Pixels.Where((_, i) => i % 4 != 3), c => c > 60)); // any channel: amber has little green
                r.Glow = 0;
                Assert.All(Plant.Generate(r).Lods, l => Assert.Null(l.Mesh.GlowMap));
            }
        }
    }

    [Fact]
    public void VoxelFacesAreAxisAlignedAndPointOutwards()
    {
        var mesh = Mesh(Recipe("Oak", PlantStyle.Voxel), 2500);
        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            Vertex a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
            var face = Vector3.Normalize(Vector3.Cross(b.Position - a.Position, c.Position - a.Position));
            Assert.True(Vector3.Dot(face, a.Normal) > 0.999f);
            Assert.Equal(1, MathF.Abs(a.Normal.X) + MathF.Abs(a.Normal.Y) + MathF.Abs(a.Normal.Z));
        }
    }

    [Fact]
    public void ToonOutlineIsHalfTheMeshAndFacesInwards()
    {
        var mesh = Mesh(Recipe("Oak", PlantStyle.Toon), 2500);
        int half = mesh.Indices.Length / 2;
        Assert.False(mesh.DoubleSided); // double-sided would show the shell instead of the plant
        int inward = 0;
        for (int i = half; i < mesh.Indices.Length; i += 3)
        {
            Vertex a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b.Position - a.Position, c.Position - a.Position), a.Normal + b.Normal + c.Normal) < 0) inward++;
        }
        Assert.InRange(inward, half / 3 * 95 / 100, half / 3);
    }

    /// <summary>Overdraw is the reason plants are slow. These limits keep it from creeping back.</summary>
    [Theory]
    [InlineData(PlantStyle.Stylized, 2.8f)]
    [InlineData(PlantStyle.Realistic, 3.2f)]
    [InlineData(PlantStyle.Retro, 3f)]
    [InlineData(PlantStyle.LowPoly, 1.7f)]
    [InlineData(PlantStyle.Toon, 1.7f)]
    [InlineData(PlantStyle.Voxel, 1.7f)]
    public void TreesAndBushesStayCheapToShade(PlantStyle style, float limit)
    {
        foreach (var species in new[] { "Oak", "Pine", "Birch", "Bush" })
        {
            var recipe = Recipe(species, style);
            for (ulong seed = 1; seed <= 4; seed++)
            {
                recipe.Seed = seed;
                float overdraw = Rasterizer.MeasureOverdraw(Mesh(recipe, recipe.TriangleBudget)).Tested;
                Assert.True(overdraw < limit, $"{species} seed {seed}: {overdraw:0.00}x");
            }
        }
    }

    [Theory]
    [InlineData("Log")]
    [InlineData("Birch Log")]
    [InlineData("Fallen Trunk")]
    public void LogsLieOnTheGroundAndShowBothCuts(string species)
    {
        var recipe = Recipe(species, PlantStyle.Stylized);
        for (ulong seed = 1; seed <= 6; seed++)
        {
            recipe.Seed = seed;
            var mesh = Mesh(recipe, recipe.TriangleBudget);
            Assert.All(Plant.Generate(recipe).Lods, l => Assert.All(l.Mesh.Vertices, v => Assert.Equal(Vector2.Zero, v.Wind)));
            var (min, max) = mesh.Bounds();
            Assert.True(min.Y > -recipe.StemRadius && min.Y < recipe.StemRadius * 0.2f, $"seed {seed} starts at {min.Y}");
            Assert.True(max.X - min.X > (max.Z - min.Z) * 1.2f && max.X * min.X < 0, $"seed {seed} spans {min} to {max}");
            // Closed: every edge of the trunk is shared, so looking along it from either side hits a face.
            Assert.Contains(mesh.Vertices, v => v.Normal.X > 0.8f && v.Position.X > max.X * 0.6f);
            Assert.Contains(mesh.Vertices, v => v.Normal.X < -0.8f && v.Position.X < min.X * 0.6f);
        }
    }

    [Fact]
    public void SpeciesNamesAreUniqueAndEasyToFind()
    {
        Assert.Equal(Species.All.Count, Species.All.Select(s => s.Species.Replace(" ", "").ToLowerInvariant()).Distinct().Count());
        Assert.Equal("Scots Pine", Species.Get("scotspine").Species);
        Assert.All(Species.All, s => Assert.Equal(s.Species, s.Name));
    }

    /// <summary>Distant pines once lost all needles at the first switch, keeping 14% of the detail.</summary>
    [Theory]
    [InlineData(PlantStyle.Stylized, ConiferForm.Branches)]
    [InlineData(PlantStyle.Stylized, ConiferForm.Layers)]
    [InlineData(PlantStyle.Retro, ConiferForm.Layers)]
    [InlineData(PlantStyle.Realistic, ConiferForm.Branches)]
    [InlineData(PlantStyle.Realistic, ConiferForm.Layers)]
    public void PinesKeepTheirNeedlesWhenTheLevelSwitches(PlantStyle style, ConiferForm form)
    {
        var recipe = Recipe("Pine", style);
        recipe.ConiferForm = form;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            recipe.Seed = seed;
            var lods = Plant.Generate(recipe).Lods;
            float size = Plant.Extent(lods[0].Mesh);
            for (int i = 1; i < lods.Count; i++)
            {
                var pop = LodPop.Measure(lods[i - 1].Mesh, lods[i].Mesh, lods[i - 1].MaxDistance / size);
                Assert.True(pop.Detail > 0.55f && pop.Tone < 0.04f && pop.Outline < 0.32f, $"seed {seed} to {lods[i].Label}: {pop}");
            }
        }
    }

    /// <summary>Pines once spent a third of their triangles and looked like stacked plates up close.</summary>
    [Fact]
    public void NearPinesSpendTheirBudgetOnBranches()
    {
        var recipe = Recipe("Pine", PlantStyle.Stylized);
        for (ulong seed = 1; seed <= 4; seed++)
        {
            recipe.Seed = seed;
            int triangles = Mesh(recipe, recipe.TriangleBudget).TriangleCount;
            Assert.True(triangles > recipe.TriangleBudget * 0.75f, $"seed {seed}: {triangles} of {recipe.TriangleBudget}");
        }
    }

    /// <summary>Distant round crowns once turned into smooth balloons, and lost whole clumps on the way.</summary>
    [Theory]
    [InlineData("Oak", PlantStyle.Stylized)]
    [InlineData("Birch", PlantStyle.Stylized)]
    [InlineData("Bush", PlantStyle.Stylized)]
    [InlineData("Oak", PlantStyle.Realistic)]
    [InlineData("Birch", PlantStyle.Realistic)]
    [InlineData("Bush", PlantStyle.Realistic)]
    [InlineData("Apple Tree", PlantStyle.Realistic)]
    public void RoundCrownsKeepTheirLeavesWhenTheLevelSwitches(string species, PlantStyle style)
    {
        var recipe = Recipe(species, style);
        for (ulong seed = 1; seed <= 4; seed++)
        {
            recipe.Seed = seed;
            var lods = Plant.Generate(recipe).Lods;
            float size = Plant.Extent(lods[0].Mesh);
            for (int i = 1; i < lods.Count && !lods[i].Billboard; i++)
            {
                var pop = LodPop.Measure(lods[i - 1].Mesh, lods[i].Mesh, lods[i - 1].MaxDistance / size);
                Assert.True(pop.Detail is > 0.65f and < 1.5f && pop.Tone < 0.05f && pop.Outline < 0.32f, $"seed {seed} to {lods[i].Label}: {pop}");
            }
        }
    }

    /// <summary>In a game a vine is put against a real wall or trunk, so nothing may vanish inside it or hover far away.</summary>
    [Fact]
    public void VinesStayOnTheSurfaceTheyHoldOnTo()
    {
        var vines = Species.All.Where(r => r.Vine is not (VineForm.None or VineForm.Water)).ToList();
        Assert.NotEmpty(vines);
        foreach (var preset in vines)
            foreach (var style in Enum.GetValues<PlantStyle>().Where(s => s != PlantStyle.Voxel)) // cubes are as thick as they are
                foreach (var lod in Plant.Generate(preset.Clone().Restyle(style)).Lods.Where(l => !l.Billboard))
                    foreach (var v in lod.Mesh.Vertices)
                    {
                        var p = v.Position;
                        float away = preset.Vine switch
                        {
                            VineForm.Wall => p.Z,
                            VineForm.Pole => new Vector2(p.X, p.Z).Length() - preset.VineRadius,
                            VineForm.Ground => p.Y,
                            _ => 0,
                        };
                        float leaf = preset.LeafSize + preset.FruitSize;
                        Assert.True(away > -0.5f * leaf && away < 1.5f * leaf, $"{preset.Name} {style} {lod.Label}: {away} from the surface");
                        if (preset.Vine != VineForm.Hanging) Assert.Equal(0, v.Wind.X);
                    }
    }

    [Fact]
    public void HangingVinesSwingAtTheBottomOnly()
    {
        var recipe = Recipe("Hanging Ivy", PlantStyle.Stylized);
        var mesh = Mesh(recipe, recipe.TriangleBudget);
        Assert.True(mesh.Vertices.Where(v => v.Position.Y > recipe.Height * 0.95f).All(v => v.Wind.X < 0.02f));
        Assert.True(mesh.Vertices.MinBy(v => v.Position.Y).Wind.X > 0.8f);
    }

    /// <summary>The origin is the water's surface, so a lily fits any depth. Nothing may hang below or drift in the wind.</summary>
    [Fact]
    public void FloatingLeavesLieOnTheWater()
    {
        foreach (var preset in Species.All.Where(r => r.Foliage == FoliageKind.Pads))
            foreach (var style in Enum.GetValues<PlantStyle>())
            {
                var recipe = preset.Clone().Restyle(style);
                foreach (var lod in Plant.Generate(recipe).Lods)
                {
                    float block = style == PlantStyle.Voxel ? recipe.BaseSpread * 0.5f : 0;
                    Assert.True(lod.Mesh.Vertices.Min(v => v.Position.Y) > -0.03f * recipe.BaseSpread - block - 0.01f, $"{preset.Name} {style} {lod.Label} hangs below the water");
                    if (style != PlantStyle.Voxel) Assert.All(lod.Mesh.Vertices.Where(v => v.Position.Y < 0.02f * recipe.Height), v => Assert.True(v.Wind.X < 0.05f));
                }
            }
    }

    /// <summary>Lily leaves have to be lit from above, not from below.</summary>
    [Fact]
    public void FloatingLeavesFaceTheSky()
    {
        var recipe = Recipe("Frogbit", PlantStyle.Stylized);
        recipe.FlowerSize = 0;
        recipe.StemCount = 1;
        var mesh = Mesh(recipe, recipe.TriangleBudget);
        int up = 0, down = 0;
        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            Vector3 a = mesh.Vertices[mesh.Indices[i]].Position, b = mesh.Vertices[mesh.Indices[i + 1]].Position, c = mesh.Vertices[mesh.Indices[i + 2]].Position;
            var n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            if (n.Y > 0.9f) up++; else if (n.Y < -0.9f) down++;
        }
        Assert.True(up > 50 && down == 0, $"{up} up, {down} down");
    }

    [Theory]
    [InlineData("Giant Kelp")]
    [InlineData("Water Crowfoot")]
    public void WaterWeedsHoldOnAtTheBottomAndFollowTheCurrent(string species)
    {
        var recipe = Recipe(species, PlantStyle.Stylized);
        var mesh = Mesh(recipe, recipe.TriangleBudget);
        Assert.All(mesh.Vertices, v => Assert.True(v.Position.Y > -recipe.LeafSize));
        Assert.All(mesh.Vertices.Where(v => v.Position.Y < 0.02f * recipe.Height), v => Assert.True(v.Wind.X < 0.05f));
        Assert.True(mesh.Vertices.MaxBy(v => v.Position.Y).Wind.X > 0.9f);
        float Drift(float current)
        {
            var r = recipe.Clone();
            r.Current = current;
            return Mesh(r, r.TriangleBudget).Vertices.Average(v => v.Position.X);
        }
        Assert.True(Drift(0.8f) > Drift(0) + 0.2f * recipe.Height);
    }

    [Fact]
    public void CoralsStandStill()
    {
        var corals = Species.All.Where(r => r.Stiff > 0).ToList();
        Assert.True(corals.Count >= 8);
        foreach (var preset in corals)
            foreach (var style in Enum.GetValues<PlantStyle>())
                foreach (var lod in Plant.Generate(preset.Clone().Restyle(style)).Lods)
                    Assert.All(lod.Mesh.Vertices, v => Assert.Equal(Vector2.Zero, v.Wind));
    }

    [Fact]
    public void ChangingTheStyleThereAndBackChangesNothing()
    {
        foreach (var preset in Species.All)
        {
            var back = preset.Clone().Restyle(PlantStyle.Realistic).Restyle(PlantStyle.Stylized);
            Assert.Equal(preset.TriangleBudget, back.TriangleBudget);
            Assert.Equal(preset.FruitSize, back.FruitSize, 5);
        }
    }

    /// <summary>Ears of wheat must stand on a stem, also when most stems have been thinned out.</summary>
    [Theory]
    [InlineData("Wheat")]
    [InlineData("Rice")]
    [InlineData("Cattail")]
    public void NoEarFloatsWithoutItsStem(string species)
    {
        var recipe = Recipe(species, PlantStyle.Stylized);
        var skeleton = Skeleton.Grow(recipe);
        foreach (int budget in new[] { 60, 150, 700 })
        {
            var full = Mesher.Build(recipe, skeleton, budget);
            var fruit = full.Vertices.Where(v => v.Fruit > 0).ToList();
            var tips = full.Vertices.Where(v => v.Fruit == 0 && v.Wind.X > 0.3f).ToList(); // upper ends of blades and stalks
            Assert.NotEmpty(fruit);
            Assert.All(fruit, f => Assert.Contains(tips, w => Vector3.Distance(f.Position, w.Position) < recipe.FruitSize * recipe.FruitLength * 2.2f));
            // Up close the stalk still has some width where it meets the ear, and the wind moves both alike.
            if (budget == 700)
                Assert.All(fruit.GroupBy(f => f.Fruit), ear => Assert.True(tips.Count(w => w.Wind.Y == 0.1f && ear.Min(f => Vector3.Distance(f.Position, w.Position)) < recipe.FruitSize) >= 2));
        }
    }

    [Fact]
    public void LocksSurviveMutation()
    {
        var source = Species.Get("Oak");
        var child = PlantParameters.Mutate(source, 1, 5, new HashSet<string> { "height", "seed" });
        Assert.Equal(source.Height, child.Height);
        Assert.Equal(source.Seed, child.Seed);
        Assert.NotEqual(source.BranchAngle, child.BranchAngle);
    }
}

/// <summary>What must hold for every species. One class per style, because only classes run in parallel.</summary>
public abstract class EverySpecies(PlantStyle style)
{
    public static TheoryData<string> Everyone() => new(Species.All.Select(s => s.Species));

    /// <summary>Looser than the limits for the classics: feathery and weeping crowns need more layers.</summary>
    [Theory, MemberData(nameof(Everyone))]
    public void StaysCheapToShade(string species)
    {
        var recipe = Recipe(species, style);
        float overdraw = Rasterizer.MeasureOverdraw(Mesh(recipe, recipe.TriangleBudget)).Tested;
        Assert.True(overdraw < style switch { PlantStyle.Stylized or PlantStyle.Realistic => 3.6f, PlantStyle.Retro => 5.6f, _ => 2 }, $"{overdraw:0.00}x");
    }

    [Theory, MemberData(nameof(Everyone))]
    public void NeverExceedsBudget(string species)
    {
        foreach (int budget in new[] { 12, 20, 50, 100, 300, 1000, 5000, 50000 })
        {
            var mesh = Mesh(Recipe(species, style), budget);
            Assert.InRange(mesh.TriangleCount, 1, budget);
            AssertSane(mesh);
        }
    }

    [Theory, MemberData(nameof(Everyone))]
    public void RandomRecipesStayInBudgetAndValid(string species)
    {
        for (ulong seed = 0; seed < 40; seed++)
        {
            var r = PlantParameters.Mutate(Recipe(species, style), 1, seed);
            var mesh = Mesh(r, 400);
            Assert.InRange(mesh.TriangleCount, 1, 400);
            AssertSane(mesh);
        }
    }

    /// <summary>Every slider at either end, one at a time: what a curious user does in the first minute.</summary>
    [Theory, MemberData(nameof(Everyone))]
    public void ExtremeSlidersDoNotBreakIt(string species)
    {
        foreach (var p in PlantParameters.All)
            foreach (float value in new[] { p.Min, p.Max })
            {
                var r = Recipe(species, style);
                p.SetClamped(r, value);
                var mesh = Mesh(r, 600);
                Assert.True(mesh.TriangleCount is > 0 and <= 600, $"{p.Key}={value}: {mesh.TriangleCount}");
                AssertSane(mesh);
            }
    }

    /// <summary>Apples were once buried inside solid crowns.</summary>
    [Theory, MemberData(nameof(Everyone))]
    public void TheHarvestCanBeSeen(string species)
    {
        var recipe = Recipe(species, style);
        if (!PlantParameters.HasFruit(recipe)) return;
        recipe.FruitColor = recipe.FruitTipColor = "#0000FF"; // the same shape in a colour no plant has
        recipe.GlowFruit = 0;
        int seen = 0;
        for (int view = 0; view < 4; view++)
        {
            byte[] pixels = Rasterizer.Thumbnail(Mesh(recipe, recipe.TriangleBudget), 256, view * MathF.Tau / 4, 0.3f).Pixels;
            for (int o = 0; o < pixels.Length; o += 4) if (pixels[o + 2] > pixels[o] + 40 && pixels[o + 2] > pixels[o + 1] + 40) seen++;
        }
        Assert.True(seen > 40, $"{seen} pixels in four pictures");
    }

    [Theory, MemberData(nameof(Everyone))]
    public void SameRecipeSameBytes(string species)
    {
        var a = Plant.Generate(Recipe(species, style));
        var b = Plant.Generate(PlantRecipe.FromJson(Recipe(species, style).ToJson()));
        Assert.Equal(a.Lods.Select(l => GlbWriter.Encode(l.Mesh, "x")), b.Lods.Select(l => GlbWriter.Encode(l.Mesh, "x")));
    }

    [Theory, MemberData(nameof(Everyone))]
    public void EveryLodIsCheaperAndKeepsItsSize(string species)
    {
        var lods = Plant.Generate(Recipe(species, style)).Lods;
        for (int i = 1; i < lods.Count; i++) Assert.True(lods[i].Mesh.TriangleCount < lods[i - 1].Mesh.TriangleCount);
        float full = Size(lods[0].Mesh);
        foreach (var lod in lods) Assert.InRange(Size(lod.Mesh) / full, 0.7f, 1.3f);
        static float Size(PlantMesh m) { var (min, max) = m.Bounds(); return Vector3.Distance(min, max); }
    }

    /// <summary>One fixed tint once left some billboards 64% brighter than the plant they replaced, others 28% darker.</summary>
    [Theory, MemberData(nameof(Everyone))]
    public void BillboardsAreAsBrightAsWhatTheyReplace(string species)
    {
        var lods = Plant.Generate(Recipe(species, style)).Lods;
        if (!lods[^1].Billboard) return;
        foreach (float pitch in new[] { 0.15f, 0.6f, 1 }) // from eye level to high above
        {
            float before = 0, after = 0;
            for (int view = 0; view < 8; view++)
            {
                var (a, b) = Rasterizer.Pair(lods[^2].Mesh, lods[^1].Mesh, 96, view * MathF.Tau / 8, pitch);
                before += Brightness(a);
                after += Brightness(b);
            }
            Assert.True(after / before is > 0.8f and < 1.2f, $"{after / before} times as bright at pitch {pitch}");
        }

        static float Brightness(Image image)
        {
            float sum = 0, weight = 0;
            for (int o = 0; o < image.Pixels.Length; o += 4)
            {
                float alpha = image.Pixels[o + 3];
                sum += alpha * (0.2126f * Geo.SrgbToLinear(image.Pixels[o] / 255f) + 0.7152f * Geo.SrgbToLinear(image.Pixels[o + 1] / 255f) + 0.0722f * Geo.SrgbToLinear(image.Pixels[o + 2] / 255f));
                weight += alpha;
            }
            return sum / weight;
        }
    }

    [Theory, MemberData(nameof(Everyone))]
    public void GlbReadsBackTheSame(string species)
    {
        foreach (var lod in Plant.Generate(Recipe(species, style)).Lods)
        {
            var (mesh, distance) = GlbReader.Decode(GlbWriter.Encode(lod.Mesh, "x", lod.MaxDistance));
            Assert.Equal(lod.Mesh.Indices, mesh.Indices);
            Assert.Equal(lod.Mesh.DoubleSided, mesh.DoubleSided);
            Assert.Equal(lod.Mesh.Texture?.Pixels, mesh.Texture?.Pixels);
            Assert.Equal(lod.Mesh.NormalMap?.Pixels, mesh.NormalMap?.Pixels);
            Assert.Equal(lod.Mesh.GlowMap?.Pixels, mesh.GlowMap?.Pixels);
            if (lod.Mesh.GlowMap != null) Assert.Equal(lod.Mesh.Glow, mesh.Glow, 1e-4f);
            Assert.Equal(lod.Mesh.Texture?.Pixelated, mesh.Texture?.Pixelated);
            Assert.Equal(float.IsFinite(lod.MaxDistance) ? lod.MaxDistance : null, distance);
            for (int i = 0; i < mesh.Vertices.Length; i++)
            {
                Vertex a = lod.Mesh.Vertices[i], b = mesh.Vertices[i];
                Assert.Equal(a.Position, b.Position);
                Assert.Equal(a.Uv, b.Uv);
                Assert.True(Vector3.Distance(Vector3.Clamp(a.Color, Vector3.Zero, Vector3.One), b.Color) < 0.004f);
                Assert.True(Vector2.Distance(a.Wind, b.Wind) < 0.0001f);
            }
        }
    }

    [Theory, MemberData(nameof(Everyone))]
    public void PickingTakesTheFruitAndNothingElse(string species)
    {
        var recipe = Recipe(species, style);
        var fruit = Mesher.BuildFruit(recipe);
        Assert.Equal(PlantParameters.HasFruit(recipe) && style != PlantStyle.Voxel, fruit != null);
        var bald = recipe.Clone();
        bald.FruitSize = 0;
        foreach (var lod in Plant.Generate(recipe).Lods)
        {
            var mesh = lod.Mesh;
            // Every triangle is all fruit or all plant, so hiding fruit never tears a leaf.
            for (int i = 0; i < mesh.Indices.Length; i += 3)
                Assert.True(mesh.Vertices[mesh.Indices[i]].Fruit == mesh.Vertices[mesh.Indices[i + 1]].Fruit && mesh.Vertices[mesh.Indices[i]].Fruit == mesh.Vertices[mesh.Indices[i + 2]].Fruit);
            if (fruit == null || lod.Billboard) { Assert.All(mesh.Vertices, v => Assert.Equal(0, v.Fruit)); continue; }
            var numbers = mesh.Vertices.Select(v => v.Fruit).Where(f => f > 0).Distinct().Order().ToList();
            if (lod.Label == "LOD0" && ShowsFruit(recipe)) Assert.NotEmpty(numbers);
            for (int i = 0; i < numbers.Count; i++) Assert.Equal((i + 1f) / numbers.Count, numbers[i], 1e-5f);

            byte[] plain = GlbWriter.Encode(mesh, "x"), marked = GlbWriter.Encode(mesh, "x", pickable: true);
            Assert.Equal(numbers.Count > 0, marked.Length > plain.Length);
            var back = GlbReader.Decode(marked).Mesh;
            for (int i = 0; i < mesh.Vertices.Length; i++) Assert.Equal(mesh.Vertices[i].Fruit, back.Vertices[i].Fruit, 1e-4f);
        }
        if (fruit == null) return;
        AssertSane(fruit);
        Assert.InRange(fruit.TriangleCount, 8, 200);
        var (min, max) = fruit.Bounds();
        Assert.InRange(max.X - min.X, recipe.FruitSize * 0.5f, recipe.FruitSize * MathF.Max(1.1f, 2.2f * MathF.Abs(recipe.FruitCap) + 3.5f));

        // Water vines and such may bear nothing at this budget, which is fine.
        static bool ShowsFruit(PlantRecipe r) => r.FruitPlace != FruitPlace.Stem && r.BloomCount == 0;
    }

    [Theory, MemberData(nameof(Everyone))]
    public void ChoppedPiecesMatchTheTree(string species)
    {
        var recipe = Recipe(species, style);
        var plant = Plant.Generate(recipe);
        if (Chopper.Chop(plant) is not { } chopped) { Assert.False(Chopper.CanChop(recipe)); return; }
        PlantMesh full = plant.Lods[0].Mesh, stump = chopped.Pieces[0].Mesh, top = chopped.Pieces[1].Mesh;
        float cut = chopped.Center.Y, tiny = recipe.Height * 1e-3f;
        foreach (var piece in chopped.Pieces) AssertSane(piece.Mesh);
        Assert.InRange(stump.Bounds().Max.Y, cut - tiny, cut + tiny);
        Assert.Equal(full.Bounds().Max, top.Bounds().Max);

        // Together they have the tree's surface, plus the same fresh cut on both.
        float up = Facing(stump, Vector3.UnitY, cut), down = Facing(top, -Vector3.UnitY, cut);
        Assert.InRange(down, up * 0.99f, up * 1.01f);
        float added = Area(stump) + Area(top) - Area(full);
        Assert.InRange(added, (up + down) * 0.96f - Area(full) * 1e-4f, (up + down) * 1.04f + Area(full) * 1e-4f);
        Assert.InRange(up, 1e-4f, MathF.PI * chopped.Radius * chopped.Radius * (style == PlantStyle.Voxel ? 6 : 2.2f)); // blocks can be wider than the trunk

        var logs = chopped.Pieces.Skip(2).ToList();
        Assert.NotEmpty(logs);
        foreach (var log in logs)
        {
            Assert.InRange(log.Mesh.TriangleCount, 12, style == PlantStyle.Voxel ? 700 : 320);
            var (min, max) = log.Mesh.Bounds();
            float slack = log.Radius * 1.5f + (style == PlantStyle.Voxel ? recipe.Height * 0.1f : 0);
            Assert.InRange(max.Y - min.Y, log.Length - slack, log.Length + slack);
            Assert.True(max.X - min.X < log.Length + slack * 4);
            if (style == PlantStyle.Voxel) continue;
            Assert.True(Facing(log.Mesh, Vector3.UnitY, log.Length / 2, log.Radius) > log.Radius * log.Radius * 0.15f, "open at the top"); // tapered ends are thinner
            Assert.True(Facing(log.Mesh, -Vector3.UnitY, -log.Length / 2, log.Radius) > log.Radius * log.Radius * 0.15f, "open at the bottom");
        }

        float Facing(PlantMesh mesh, Vector3 direction, float height, float tolerance = 1e-3f) => Triangles(mesh)
            .Where(t => Vector3.Dot(Vector3.Normalize(t.Cross), direction) > 0.7f && new[] { t.A, t.B, t.C }.All(p => MathF.Abs(p.Position.Y - height) < tolerance && Vector3.Dot(p.Normal, direction) > 0.7f)).Sum(t => t.Cross.Length() / 2);
        static float Area(PlantMesh mesh) => Triangles(mesh).Sum(t => t.Cross.Length() / 2);
        static IEnumerable<(Vertex A, Vertex B, Vertex C, Vector3 Cross)> Triangles(PlantMesh mesh)
        {
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                Vertex a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
                yield return (a, b, c, Vector3.Cross(b.Position - a.Position, c.Position - a.Position));
            }
        }
    }

    [Theory, MemberData(nameof(Everyone))]
    public void GlbIsWellFormed(string species)
    {
        foreach (var lod in Plant.Generate(Recipe(species, style)).Lods)
        {
            byte[] glb = GlbWriter.Encode(lod.Mesh, "plant");
            Assert.Equal(0x46546C67u, BinaryPrimitives.ReadUInt32LittleEndian(glb));
            Assert.Equal(glb.Length, BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(8)));
            int json = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
            using var doc = JsonDocument.Parse(glb.AsMemory(20, json));
            int bin = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(20 + json));
            Assert.Equal(glb.Length, 28 + json + bin);
            foreach (var view in doc.RootElement.GetProperty("bufferViews").EnumerateArray())
                Assert.True(view.GetProperty("byteOffset").GetInt32() + view.GetProperty("byteLength").GetInt32() <= bin);
            Assert.Single(doc.RootElement.GetProperty("materials").EnumerateArray()); // one draw call, always
        }
    }
}

public class EveryStylizedPlant() : EverySpecies(PlantStyle.Stylized);
public class EveryLowPolyPlant() : EverySpecies(PlantStyle.LowPoly);
public class EveryVoxelPlant() : EverySpecies(PlantStyle.Voxel);
public class EveryRetroPlant() : EverySpecies(PlantStyle.Retro);
public class EveryToonPlant() : EverySpecies(PlantStyle.Toon);

public class EveryRealisticPlant() : EverySpecies(PlantStyle.Realistic);

public static class Helpers
{
    public static PlantRecipe Recipe(string species, PlantStyle style)
    {
        var r = Species.Get(species);
        r.Restyle(style);
        return r;
    }

    public static PlantMesh Mesh(PlantRecipe r, int budget) => Mesher.Build(r, Skeleton.Grow(r), budget);

    public static void AssertSane(PlantMesh mesh)
    {
        foreach (int i in mesh.Indices) Assert.InRange(i, 0, mesh.Vertices.Length - 1);
        foreach (var v in mesh.Vertices)
        {
            Assert.True(float.IsFinite(v.Position.LengthSquared()) && float.IsFinite(v.Color.LengthSquared()), "NaN in mesh");
            Assert.InRange(v.Normal.Length(), 0.98f, 1.02f);
        }
    }
}
