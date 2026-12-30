using System.Numerics;

namespace BadVeggies.Core;

/// <summary>
/// Turns a skeleton into triangles without ever exceeding a budget.
///
/// Wood: a single error tolerance (in metres) decides ring sides, bend segments and which twigs
/// are too thin to matter. A binary search finds the smallest error the budget can afford.
/// Foliage: gets what is left. When it can't afford every leaf, it uses fewer, larger ones,
/// so the crown keeps its volume.
/// </summary>
public sealed partial class Mesher
{
    public const int MinimumBudget = 12;

    internal static readonly Vector3 FreshWood = new(0.62f, 0.42f, 0.22f);
    internal static readonly Vector2 SolidUv = new(0.75f, 0.5f);
    private Vector2 SolidAt => _r.Glow > 0 ? GlowTexture.Uv(0) : _style.Realistic ? RealisticTexture.SolidUv : SolidUv;
    /// <summary>Plain colour that also glows, from 0 to 1.</summary>
    private Vector2 Lit(float amount) => _r.Glow > 0 ? GlowTexture.Uv(amount) : SolidAt;
    internal static Vector2 SolidUvOf(PlantRecipe r) => r.Glow > 0 ? GlowTexture.Uv(0) : r.Style == PlantStyle.Realistic ? RealisticTexture.SolidUv : SolidUv;

    private readonly PlantRecipe _r;
    private readonly Skeleton _skeleton;
    private readonly int _budget;
    private readonly MeshBuilder _mesh = new();
    private readonly StyleTraits _style;
    private readonly bool _outlined, _glowingTips;
    private readonly bool _textured, _near;
    private Image? _texture, _normalMap;
    private bool _doubleSided;
    private List<Clump> _crown = [];
    private readonly Vector3 _stemTop;
    private readonly Vector3 _stemColor, _foliageColor, _foliageTop, _flowerColor, _heartColor, _fruitColor, _fruitTip, _glowColor;

    private Mesher(PlantRecipe recipe, Skeleton skeleton, int budget)
    {
        _r = recipe;
        _skeleton = skeleton;
        _style = StyleTraits.Of(recipe.Style);
        // Flat leaves have no inside to turn out, so only solid plants get a line. Tiny levels can't afford one.
        _outlined = _style.Outlined && recipe.OutlineWidth > 0 && recipe.Foliage switch
        {
            FoliageKind.Clumps => budget >= recipe.ClumpCount * 45,
            FoliageKind.Tiers => budget >= 150,
            FoliageKind.Bodies => budget >= recipe.StemCount * 120,
            FoliageKind.Caps or FoliageKind.Pitchers => budget >= 300,
            _ => false,
        };
        _glowingTips = recipe.Glow > 0 && recipe.GlowTips > 0 && PlantParameters.HasCurls(recipe);
        _budget = Math.Max(_outlined ? budget / 2 : budget, MinimumBudget);
        _near = budget > recipe.TriangleBudget * 0.6f;
        _textured = !_style.Solid && (recipe.Foliage is FoliageKind.Clumps or FoliageKind.Tiers or FoliageKind.Fronds || recipe.Foliage == FoliageKind.Vine && recipe.Vine != VineForm.Water
            || PlantParameters.IsBare(recipe) && (recipe.Stiff == 0 && !_glowingTips || _style.Realistic) || _style.Realistic && recipe.Foliage is FoliageKind.Pads or FoliageKind.Bodies or FoliageKind.Caps or FoliageKind.Pitchers);
        _stemColor = Geo.Color(recipe.StemColor);
        _stemTop = recipe.StemTopColor == "" ? _stemColor : Geo.Color(recipe.StemTopColor);
        _foliageColor = Geo.Color(recipe.FoliageColor);
        _foliageTop = Geo.Color(recipe.FoliageTopColor);
        _flowerColor = Geo.Color(recipe.FlowerColor);
        if (_style.Realistic)
        {
            // The presets are painted for a brighter, cleaner world.
            _foliageColor = Muted(_foliageColor);
            _foliageTop = Muted(_foliageTop);
        }
        _heartColor = Geo.Color(recipe.HeartColor);
        _fruitColor = Geo.Color(recipe.FruitColor);
        _glowColor = Geo.Color(recipe.GlowColor);
        _fruitTip = recipe.FruitTipColor == "" ? _fruitColor : Geo.Color(recipe.FruitTipColor);
    }

    private static Vector3 Muted(Vector3 c) => Vector3.Lerp(new Vector3(Vector3.Dot(c, new Vector3(0.2126f, 0.7152f, 0.0722f))), c, 0.72f) * 0.85f;

    private LeafTexture.Motif LeafMotif => LeafTexture.Of(_r.LeafShape, _style.Realistic);
    private BarkKind? RealBark => _style.Realistic ? _r.Bark : null;

    /// <summary>Picks the texture for this level, and the normal map if there is one.</summary>
    private void UseTexture(LeafTexture.Motif motif)
    {
        if (!_style.Realistic) { _texture = LeafTexture.Get(motif, _style.Pixelated); return; }
        (_texture, _normalMap) = RealisticTexture.Get(motif, _r.Bark, half: !_near);
        if (!_near) _normalMap = null;
    }

    public static PlantMesh Build(PlantRecipe recipe, Skeleton skeleton, int budget)
    {
        var mesh = Shape(recipe, skeleton, budget);
        // Flowers drawn as pictures already carry their light.
        return mesh.GlowMap is null && GlowTexture.Draw(recipe) is { } light ? mesh with { GlowMap = light, Glow = recipe.Glow } : mesh;
    }

    private static PlantMesh Shape(PlantRecipe recipe, Skeleton skeleton, int budget)
    {
        if (recipe.Style == PlantStyle.Voxel) return Voxelizer.Build(recipe, skeleton, Math.Max(budget, MinimumBudget));
        if (recipe.Style == PlantStyle.Retro && recipe.FlowerSize > 0 && recipe.StemForm == StemForm.Tube && recipe.Foliage is (FoliageKind.Leaves or FoliageKind.None))
        {
            // Flowers were sprites back then: draw a detailed one once, keep only the picture.
            var model = recipe.Clone();
            model.Style = PlantStyle.LowPoly;
            var flower = Build(model, skeleton, 2000);
            return Billboard.Bake(flower, flower, 64, pixelated: true, top: false);
        }
        var m = new Mesher(recipe, skeleton, budget);
        // Crown cards face outwards and stay single-sided: the ones on the far side get culled
        // before they cost any pixels, and none show an inverted, dark back at the outline.
        m._doubleSided = recipe.StemForm == StemForm.Ribbon || recipe.Foliage is FoliageKind.Leaves or FoliageKind.Fronds || recipe.FlowerSize > 0
            || recipe.Foliage == FoliageKind.Pads || recipe.Vine is VineForm.Hanging or VineForm.Water || recipe.Vine != VineForm.None && m._style.Solid
            || PlantParameters.HasCups(recipe) && !m._outlined;
        m.Run();
        if (m._outlined && !PlantParameters.HasCups(recipe)) m._mesh.AddOutline(recipe.Height * recipe.OutlineWidth);
        var mesh = m._mesh.Build(m._texture, m._doubleSided, m._style.Flat, top: recipe.Foliage == FoliageKind.Pads ? recipe.Height : 1e-4f) with { NormalMap = m._normalMap };
        return recipe.Vine is VineForm.None or VineForm.Water ? mesh : Settle(mesh, recipe);
    }

    /// <summary>A branch that is dropped takes its fruit along, so here the wood matters more than the leaves.</summary>
    private bool TipsBearFruit => _r.Foliage == FoliageKind.Fronds && _r.BranchLevels > 0 && _r.FruitPlace == FruitPlace.Tip && PlantParameters.HasFruit(_r);

    private void Run()
    {
        int fruit = PlantParameters.HasFruit(_r) ? FruitBudget() : 0;
        if (_style.Pixelated && _r.StemForm == StemForm.Ribbon)
        {
            if (fruit > 0) AddFruits(_skeleton.Stems, Math.Min(fruit, _budget - 8));
            if (_r.Foliage == FoliageKind.Leaves) AddFronds(); else AddGrassCards();
            return;
        }
        float woodShare = _r.Foliage switch
        {
            FoliageKind.Clumps => _budget < 400 ? 0.2f : 0.35f, // far away, the crown is what you see
            FoliageKind.Tiers => 0.15f,
            FoliageKind.Leaves => 0.35f,
            FoliageKind.Vine => 0.25f,
            FoliageKind.Pads => 0.2f,
            FoliageKind.Bodies => 0.25f,
            FoliageKind.Caps => 0.3f,
            FoliageKind.Pitchers => 0.12f,
            FoliageKind.Fronds => TipsBearFruit ? 0.65f : _r.BranchLevels > 0 ? 0.4f : 0.25f,
            _ => _r.FlowerSize > 0 ? 0.6f : 1f,
        };
        if (PadPlacement.IsMat(_r)) { AddMat(_budget); return; }
        if (_textured && (PlantParameters.IsBare(_r) || _r.Foliage == FoliageKind.Bodies || PlantParameters.HasCups(_r))) UseTexture(_r.Foliage == FoliageKind.Caps ? LeafTexture.Motif.Gills : LeafTexture.Motif.Round); // for the bark
        var kept = AddWood(Math.Max(3, (int)((_budget - fruit) * woodShare)));
        int wood = _mesh.TriangleCount;
        // Fruit in the crown has to wait until it is known which clumps this level has.
        bool inCrown = _r.FruitPlace == FruitPlace.Crown && _r.Foliage is FoliageKind.Clumps or FoliageKind.Bodies;
        if (fruit > 0 && !inCrown) AddFruits(kept, Math.Min(fruit, _budget - wood));
        if (_r.FlowerSize > 0 && _r.Foliage is (FoliageKind.Leaves or FoliageKind.None or FoliageKind.Pads)) AddFlowers(kept.Where(s => PadPlacement.Blooms(_r, s)).ToList());
        int left = _budget - _mesh.TriangleCount - (inCrown ? fruit : 0);
        switch (_r.Foliage)
        {
            case FoliageKind.Clumps: AddClumps(left); break;
            case FoliageKind.Tiers: AddTiers(left); break;
            case FoliageKind.Leaves: AddLeaves(kept, left); break;
            case FoliageKind.Fronds: AddRosettes(left, kept); break;
            case FoliageKind.Vine: AddVineLeaves(left); break;
            case FoliageKind.Pads: AddPads(kept, left); break;
            case FoliageKind.Bodies: AddBodies(left); break;
            case FoliageKind.Caps or FoliageKind.Pitchers: AddCups(left); break;
        }
        if (fruit > 0 && inCrown && _crown.Count > 0) AddFruits(kept, Math.Min(fruit, _budget - _mesh.TriangleCount));
        // Crowns hide most of the wood, so they go first.
        if (_r.Foliage is FoliageKind.Clumps or FoliageKind.Tiers or FoliageKind.Vine) _mesh.MoveToEnd(wood);
    }

    // ---------------------------------------------------------------- wood

    private readonly record struct StemPlan(Stem Stem, List<int> Points, int Sides, bool Bears)
    {
        public int Triangles => Sides == 0
            ? 2 * (Points.Count - 2) + (Bears ? 2 : 1)  // ribbon ending in a point, or as wide as a stalk under a flower or an ear
            : Sides * (2 * (Points.Count - 2) + (Stem.OpenBase ? 2 : 1));     // tube ending in a point, or in a lid at both ends
    }

    private List<Stem> AddWood(int budget)
    {
        int roots = _r.StemCount;
        // Low-poly plants are chunky by choice: fewer, wider blades with visible bends.
        if (_style.Chunky && _r.StemForm == StemForm.Ribbon && _r.Foliage == FoliageKind.None) roots = Math.Max(1, roots * 2 / 5);
        float lo = _r.Height * (_style.Chunky ? 0.004f : 0.0006f), hi = MathF.Max(_r.Height * 0.25f, _r.StemRadius * 4); // enough to drop every branch and root
        var plan = Plan(lo, roots);
        if (Cost(plan) > budget)
        {
            for (int i = 0; i < 18; i++)
            {
                float mid = MathF.Sqrt(lo * hi);
                if (Cost(Plan(mid, roots)) > budget) lo = mid; else hi = mid;
            }
            plan = Plan(hi, roots);
            // Even the crudest version is too expensive: thin the stems out instead.
            while (Cost(plan) > budget && roots > 1)
            {
                roots = Math.Min(roots - 1, Math.Max(1, roots * budget / Cost(plan)));
                plan = Plan(hi, roots);
            }
        }
        float widen = _r.StemForm == StemForm.Ribbon ? MathF.Min(MathF.Sqrt(_r.StemCount / (float)roots) * (_style.Chunky ? 1.5f : 1), 3) : 1;
        foreach (var p in plan)
            if (p.Sides == 0) AddRibbon(p, widen); else AddTube(p);
        return plan.Select(p => p.Stem).ToList();

        static int Cost(List<StemPlan> plan) => plan.Sum(p => p.Triangles);
    }

    private List<StemPlan> Plan(float error, int roots)
    {
        var plan = new List<StemPlan>();
        foreach (var stem in _skeleton.Stems)
        {
            if (!Placement.Keep(stem.Root, roots, _r.StemCount)) continue;
            if (stem.Level != 0 && stem.Radii[0] < error * 0.5f) continue;
            int last = VisibleEnd(stem);
            if (last == 0) continue;
            var points = Simplify(stem, last, error);
            int sides = 0;
            if (_r.StemForm == StemForm.Tube)
            {
                float ratio = MathF.Min(error / stem.RadiusAt(0.15f), 0.9f);
                sides = Math.Clamp((int)MathF.Ceiling(MathF.PI / MathF.Acos(1 - ratio)), 3, _style.MaxSides);
            }
            plan.Add(new StemPlan(stem, points, sides, Bears(stem)));
        }
        return plan;
    }

    /// <summary>Whether something sits on the tip of this blade. It would float if the blade ran out to nothing below it.
    /// From afar that isn't seen, and more stems are worth more than whole ones.</summary>
    private bool Bears(Stem stem) => _budget * 4 > _r.TriangleBudget && _r.StemForm == StemForm.Ribbon && stem.Level == _r.BranchLevels && PadPlacement.Blooms(_r, stem)
        && (_r.FlowerSize > 0 && _r.Foliage is (FoliageKind.Leaves or FoliageKind.None or FoliageKind.Pads) || _r.FruitSize > 0 && _r.FruitPlace == FruitPlace.Tip);

    /// <summary>Wood hidden inside a clump is never seen, so it isn't built. Returns 0 if nothing shows.</summary>
    private int VisibleEnd(Stem stem)
    {
        int last = stem.Points.Length - 1;
        while (last > 0 && IsBuried(stem.Points[last - 1], 0.55f)) last--;
        return stem.Level == 0 ? Math.Max(last, 1) : last;
    }

    private bool IsBuried(Vector3 p, float depth)
    {
        foreach (var c in _skeleton.Clumps) if (c.Depth(p) < depth) return true;
        return false;
    }

    /// <summary>Douglas-Peucker on the centre line, counting radius changes as error too.</summary>
    private static List<int> Simplify(Stem stem, int last, float error)
    {
        var keep = new List<int> { 0 };
        Split(0, last);
        keep.Add(last);
        return keep;

        void Split(int a, int b)
        {
            float worst = 0;
            int index = -1;
            for (int i = a + 1; i < b; i++)
            {
                float t = (i - a) / (float)(b - a);
                float d = Vector3.Distance(stem.Points[i], Vector3.Lerp(stem.Points[a], stem.Points[b], t))
                    + MathF.Abs(stem.Radii[i] - float.Lerp(stem.Radii[a], stem.Radii[b], t));
                if (d > worst) { worst = d; index = i; }
            }
            if (worst <= error) return;
            Split(a, index);
            keep.Add(index);
            Split(index, b);
        }
    }

    private void AddTube(StemPlan plan)
    {
        var (stem, points, sides, _) = plan;
        var (n, _) = Geo.Frame(stem.DirectionAt(0));
        float brightness = Vary(stem.Key);
        int columns = _textured ? sides + 1 : sides; // the texture needs a seam
        int previous = -1, baseRing = -1;
        for (int k = 0; k < points.Count - 1; k++)
        {
            int i = points[k];
            var p = stem.Points[i];
            // Ring faces the average of the segments it joins.
            var t = Vector3.Normalize(stem.Points[points[k + 1]] - (k == 0 ? p : stem.Points[points[k - 1]]));
            n = Geo.SafeNormalize(n - t * Vector3.Dot(n, t), Geo.Frame(t).N);
            var b = Vector3.Cross(t, n);
            float along = i / (float)(stem.Points.Length - 1);
            var color = Bark(stem, along) * brightness * (stem.Level == 0 ? 0.75f + 0.25f * MathF.Min(along * 4, 1) : 0.9f);
            bool lit = _textured && _glowingTips && along >= LitFrom;
            int ring = Ring(lit);
            if (previous >= 0)
                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % columns;
                    _mesh.Triangle(previous + s, previous + next, ring + next);
                    _mesh.Triangle(previous + s, ring + next, ring + s);
                }
            if (k == 0) baseRing = ring;
            previous = ring;
            // From here on without bark, on the strip that glows: a second ring in the same place, no more triangles.
            if (_textured && _glowingTips && !lit && points[k + 1] / (float)(stem.Points.Length - 1) >= LitFrom) previous = Ring(true);

            int Ring(bool plain)
            {
                int first = -1;
                for (int s = 0; s < columns; s++)
                {
                    float a = MathF.Tau * s / sides;
                    var normal = n * MathF.Cos(a) + b * MathF.Sin(a);
                    int v = _mesh.Add(p + normal * stem.Radii[i], normal, color, _textured && !plain ? BarkUv(stem, s / (float)sides, along) : StemUv(along));
                    if (s == 0) first = v;
                }
                return first;
            }
        }
        if (stem.OpenBase) Lid(baseRing, stem.Points[0], -stem.DirectionAt(0));
        if (stem.OpenEnd && stem.Radii[points[^2]] > 0) { Lid(previous, stem.Points[points[^1]], stem.DirectionAt(1)); return; }
        int end = points[^1];
        var tipDir = Vector3.Normalize(stem.Points[end] - stem.Points[points[^2]]);
        int tip = _mesh.Add(stem.Points[end], tipDir, Bark(stem, 1) * brightness, _textured && !_glowingTips ? BarkUv(stem, 0.5f, 1) : StemUv(1));
        for (int s = 0; s < sides; s++) _mesh.Triangle(previous + s, previous + (s + 1) % columns, tip);

        // Bare wood with its own corners, so the edge stays sharp.
        void Lid(int ring, Vector3 center, Vector3 facing)
        {
            bool bottom = Vector3.Dot(facing, stem.DirectionAt(0.5f)) < 0;
            // The mouth of a sponge is dark inside.
            var wood = (_r.Stiff > 0 ? _stemColor * 0.42f : Vector3.Lerp(_stemColor, FreshWood, 0.6f)) * brightness;
            int first = -1;
            for (int s = 0; s < sides; s++)
            {
                int v = _mesh.Add(_mesh.Position(ring + s), facing, wood * 0.8f, SolidAt);
                if (s == 0) first = v;
            }
            int middle = _mesh.Add(center, facing, wood, SolidAt);
            for (int s = 0; s < sides; s++)
            {
                int next = first + (s + 1) % sides;
                if (bottom) _mesh.Triangle(next, first + s, middle); else _mesh.Triangle(first + s, next, middle);
            }
        }
    }

    /// <summary>Stems without a texture can't show veins, so all of the stem glows, most at the top.</summary>
    private Vector2 StemUv(float along)
    {
        if (_r.Glow <= 0) return Vector2.Zero;
        float veins = _r.Bark == BarkKind.Veined && !_glowingTips ? _r.GlowVeins * 0.45f * along * along : 0;
        return Lit(MathF.Max(veins, _glowingTips ? _r.GlowTips * MathF.Pow(Math.Clamp((along - 0.45f) / 0.55f, 0, 1), 1.5f) : 0));
    }

    /// <summary>Where realistic tentacles change from bark to plain, glowing skin.</summary>
    private const float LitFrom = 0.45f;

    private Vector2 BarkUv(Stem stem, float around, float along)
    {
        // The strip that says how much something glows has to stay free.
        if (!_style.Realistic) return new Vector2(0.5f + 0.02f + (_r.Glow > 0 ? 0.38f : 0.46f) * around, along * stem.Length * 0.5f);
        // Once around, and as many times along as keeps the bark's proportions.
        float girth = MathF.Tau * stem.RadiusAt(0.3f), repeats = stem.Length / MathF.Max(girth * 512 / (1024 * RealisticTexture.BarkWidth), 1e-4f);
        return new Vector2(RealisticTexture.BarkLeft + 0.004f + (RealisticTexture.BarkWidth - 0.008f) * around, along * MathF.Min(repeats, 60));
    }

    private Vector3 Bark(Stem stem, float along)
    {
        float t = stem.Level == Stem.Stilt ? 0 : stem.Level > 0 ? 1 : Math.Clamp((along - 0.25f) / 0.35f, 0, 1);
        return Vector3.Lerp(_stemColor, _stemTop, t);
    }

    private void AddRibbon(StemPlan plan, float widen)
    {
        var (stem, points, _, bears) = plan;
        var across = Geo.SafeNormalize(Vector3.Cross(stem.DirectionAt(0.5f), Vector3.UnitY), Vector3.UnitX);
        float brightness = Vary(stem.Key);
        float flutter = bears ? 0.1f : 0.3f; // like what it carries, or the wind pulls them apart
        int previous = -1;
        for (int k = 0; k < points.Count; k++)
        {
            int i = points[k];
            float t = i / (float)(stem.Points.Length - 1);
            var dir = stem.DirectionAt(t);
            var normal = Vector3.Normalize(Vector3.Cross(across, dir));
            var side = across;
            // A stalk turns a quarter on its way up, so there is no side from which all of it is edge-on.
            if (bears) (side, normal) = (across * MathF.Cos(t * MathF.PI / 2) + normal * MathF.Sin(t * MathF.PI / 2), normal * MathF.Cos(t * MathF.PI / 2) - across * MathF.Sin(t * MathF.PI / 2));
            var color = Vector3.Lerp(_foliageColor, _foliageTop, t) * brightness * (0.5f + 0.5f * MathF.Min(t * 2.5f, 1));
            var half = side * (_r.StemRadius * widen * MathF.Max(1 - (_r.TipCurl > 0 ? 0.8f * MathF.Pow(t, 4) : t * t), bears ? 0.4f : 0)); // curls stay wide enough to be seen
            if (k == points.Count - 1 && !bears)
            {
                int tip = _mesh.Add(stem.Points[i], normal, color, Lit(_r.GlowTips), 0.3f);
                _mesh.Triangle(previous, previous + 1, tip);
                break;
            }
            int left = _mesh.Add(stem.Points[i] - half, normal, color, Lit(_r.GlowTips * t * t * t), flutter * t);
            _mesh.Add(stem.Points[i] + half, normal, color, Lit(_r.GlowTips * t * t * t), flutter * t);
            if (previous >= 0)
            {
                _mesh.Triangle(previous, previous + 1, left + 1);
                _mesh.Triangle(previous, left + 1, left);
            }
            previous = left;
        }
    }

    // ---------------------------------------------------------------- clumps

    private void AddClumps(int budget)
    {
        var all = _skeleton.Clumps;
        if (all.Count == 0) return;
        if (_style.Pixelated && budget >= 16) { AddCrosses(all, budget); return; }
        // Stylized: a dark solid core per clump hides everything behind it, so leaves only
        // need to cover the shell and the GPU can reject what the core occludes.
        bool solid = _style.Solid;
        if (!solid && budget < all.Count * (_style.Realistic ? 60 : 24) && budget >= 16) { AddTufts(all, budget); return; }
        int solidBudget = solid ? budget : (int)(budget * 0.4f);
        // Cores under leaves are barely seen: a crude one for every clump beats round ones for half of them.
        var basic = solidBudget >= all.Count * (solid ? 12 : 20) ? Icosphere.Coarse : Icosphere.Crude;
        int basicCost = basic.Indices.Length / 3;
        int count = Math.Clamp(solidBudget / basicCost, 0, all.Count);
        if (_outlined) count = Math.Min(count, (all.Count * 3 + 4) / 5); // fewer, bigger, rounder
        if (count < 2) { if (budget >= 8) AddOctahedron(all); return; }
        float grow = MathF.Min(MathF.Cbrt(all.Count / (float)count), 1.6f);
        var clumps = all.Take(count).Select(c => c with { Radius = c.Radius * grow }).ToList();
        _crown = clumps;
        float bottom = clumps.Min(c => c.Center.Y - c.Radius * c.Flatten), top = clumps.Max(c => c.Center.Y + c.Radius * c.Flatten);

        if (solid)
        {
            int detailed = basic == Icosphere.Coarse ? (budget - count * 20) / 60 : 0;
            float size = basic == Icosphere.Crude ? 1.28f : 1;
            int smooth = _outlined ? (budget - count * 80) / 240 : 0;
            var order = clumps.OrderByDescending(c => c.Radius).ToList();
            for (int i = 0; i < order.Count; i++)
                AddBlob(order[i], order, i < smooth ? Icosphere.Smooth : i < detailed ? Icosphere.Fine : basic, size, 1, bottom, top);
            return;
        }

        foreach (var c in clumps) AddBlob(c, clumps, basic, _style.Realistic ? 0.38f : 0.55f, _style.Realistic ? 0.25f : 0.4f, bottom, top);
        AddClumpCards(clumps, (budget - count * basicCost) / 2, bottom, top);
    }

    /// <summary>
    /// Far crowns: a few big cards per clump, each a picture of many leaf cards, see <see cref="LeafTexture.Tuft"/>.
    /// Keeps the leaves and the ragged outline where single leaf cards would be unaffordable.
    /// </summary>
    private void AddTufts(List<Clump> all, int budget)
    {
        const int perClump = 5; // more look the same and only add overdraw
        const float half = 0.95f, lift = 0.35f; // in clump radii
        int cards = budget / 2;
        int count = Math.Clamp(cards / 4, 1, all.Count);
        float grow = MathF.Min(MathF.Cbrt(all.Count / (float)count), 1.6f);
        var clumps = all.Take(count).Select(c => c with { Radius = c.Radius * grow }).ToList();
        float bottom = clumps.Min(c => c.Center.Y - c.Radius * c.Flatten), top = clumps.Max(c => c.Center.Y + c.Radius * c.Flatten);
        _crown = clumps;
        var middle = clumps.Aggregate(Vector3.Zero, (sum, c) => sum + c.Center) / count;

        int span = Math.Clamp((int)MathF.Round(clumps.Average(c => c.Radius) * half * 2 / _r.LeafSize), 2, 6);
        _texture = LeafTexture.Tuft(LeafMotif, Math.Clamp((int)(_r.Density * 2.1f * span * span), 6, 200), span, RealBark);

        var planned = new List<(ulong Key, Clump Clump, Vector3 Position, Vector3 Out)>();
        PlanTufts(clumps);
        // Clumps that share the same space hide each other, and then neither is left. Let the first ones stay.
        if (planned.Count < count * 2) { planned.Clear(); PlanTufts(null); }

        foreach (var (key, clump, position, dir) in planned.OrderByDescending(c => Vector3.DistanceSquared(c.Position, middle)))
        {
            var rng = new Rng(key);
            var (n, b) = Geo.Frame(dir);
            float spin = rng.Range(0, MathF.Tau), size = clump.Radius * half * rng.Range(0.92f, 1.08f);
            var u = n * MathF.Cos(spin) + b * MathF.Sin(spin);
            var v = Vector3.Cross(dir, u);
            var flat = new Vector3(1, clump.Flatten, 1);
            AddCard(position, u * size * flat, v * size * flat,
                p => Geo.SafeNormalize(Geo.SafeNormalize(p - clump.Center, dir) + 0.6f * Geo.SafeNormalize(p - middle, dir), dir),
                p => CrownColor(p, bottom, top) * Vary(key) * 1.2f);
        }

        void PlanTufts(List<Clump>? blockers)
        {
            for (int c = 0; c < count; c++)
            {
                var clump = clumps[c];
                int each = Math.Min(cards / count + (c < cards % count ? 1 : 0), perClump);
                float turn = new Rng(clump.Key).Range(0, MathF.Tau);
                for (int i = 0; i < each; i++)
                {
                    float y = 1 - 2 * (i + 0.5f) / each, ring = MathF.Sqrt(1 - y * y), a = turn + i * 2.39996323f;
                    var dir = new Vector3(ring * MathF.Cos(a), y, ring * MathF.Sin(a));
                    var p = clump.Center + dir * clump.Radius * lift * new Vector3(1, clump.Flatten, 1);
                    if (IsVisible(blockers ?? clumps[..c], clump, p, dir)) planned.Add((Rng.Key(clump.Key, i), clump, p, dir));
                }
            }
        }
    }

    private void AddBlob(Clump clump, List<Clump> all, Icosphere sphere, float scale, float shade, float bottom, float top)
    {
        var rng = new Rng(clump.Key);
        float brightness = Vary(clump.Key) * shade;
        // Turned at random: identical orientations are very visible in a forest.
        var turn = Quaternion.CreateFromYawPitchRoll(rng.Range(0, MathF.Tau), rng.Signed() * 0.35f, rng.Signed() * 0.35f);
        var normals = sphere.Points.Select(p => Vector3.Transform(p, turn)).ToArray();
        var points = new Vector3[normals.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var p = normals[i] * (clump.Radius * scale * (_style.Outlined ? rng.Range(0.99f, 1.01f) : rng.Range(0.86f, 1.12f)));
            p.Y *= clump.Flatten * (p.Y < 0 ? 0.75f : 1);
            points[i] = clump.Center + p;
        }
        var map = new int[points.Length];
        Array.Fill(map, -1);
        for (int i = 0; i < sphere.Indices.Length; i += 3)
        {
            int a = sphere.Indices[i], b = sphere.Indices[i + 1], c = sphere.Indices[i + 2];
            // A face completely inside a neighbouring clump can never be seen.
            if (all.Any(o => o.Key != clump.Key && Inside(o, a) && Inside(o, b) && Inside(o, c))) continue;
            _mesh.Triangle(Vertex(a), Vertex(b), Vertex(c));
        }

        bool Inside(Clump other, int i) => other.Depth(points[i]) < 0.6f * scale;
        int Vertex(int i)
        {
            if (map[i] >= 0) return map[i];
            var p = points[i];
            // Toon: a light top and a dark belly instead of a gradient.
            float tone = _style.Outlined ? (normals[i].Y > -0.15f ? 1 : 0.5f) : 0.72f + 0.28f * (normals[i].Y * 0.5f + 0.5f);
            var color = CrownColor(p, bottom, top) * brightness * tone;
            return map[i] = _mesh.Add(p, normals[i], color, SolidAt, 0.15f);
        }
    }

    /// <summary>Last resort for tiny budgets: one 8-triangle shape for the entire crown.</summary>
    private void AddOctahedron(List<Clump> clumps)
    {
        var min = clumps.Aggregate(new Vector3(float.MaxValue), (m, c) => Vector3.Min(m, c.Center - new Vector3(c.Radius * 0.8f)));
        var max = clumps.Aggregate(new Vector3(float.MinValue), (m, c) => Vector3.Max(m, c.Center + new Vector3(c.Radius * 0.8f)));
        Vector3 mid = (min + max) / 2, half = (max - min) / 2;
        int[] ids = new[] { Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitY }
            .Select(d => _mesh.Add(mid + d * half, d, CrownColor(mid + d * half, min.Y, max.Y) * 0.9f, SolidAt, 0.15f)).ToArray();
        for (int i = 0; i < 4; i++)
        {
            _mesh.Triangle(ids[(i + 1) % 4], ids[i], ids[4]);
            _mesh.Triangle(ids[i], ids[(i + 1) % 4], ids[5]);
        }
    }

    private void AddClumpCards(List<Clump> clumps, int budget, float bottom, float top)
    {
        var cards = new List<(ulong Priority, Clump Clump, Vector3 Position, Vector3 Out)>();
        // Real twigs are smaller, and there are gaps between their leaves.
        float leafSize = _r.LeafSize * (_style.Realistic ? 0.85f : 1), density = _r.Density * (_style.Realistic ? 1.35f : 1);
        foreach (var clump in clumps)
        {
            int count = (int)MathF.Ceiling(MathF.Tau * 2 * clump.Radius * clump.Radius * density * 2.1f / (leafSize * leafSize));
            if (_r.Weep > 0) count = (int)(count * (1 + clump.Flatten) / 2); // a stretched clump has more surface
            count = Math.Min(count, 2000);
            for (int i = 0; i < count; i++)
            {
                ulong key = Rng.Key(clump.Key, i);
                var rng = new Rng(key);
                float y = 1 - 2 * (i + 0.5f) / count;
                float ring = MathF.Sqrt(1 - y * y), a = i * 2.39996323f;
                var dir = Vector3.Normalize(new Vector3(ring * MathF.Cos(a), y, ring * MathF.Sin(a)) + 0.25f * RandomVector(rng));
                var offset = dir * (clump.Radius * rng.Range(0.55f, 0.84f));
                offset.Y *= clump.Flatten * (offset.Y < 0 ? 0.75f : 1);
                var p = clump.Center + offset;
                if (IsVisible(clumps, clump, p, dir)) cards.Add((key, clump, p, dir));
            }
        }
        if (cards.Count == 0) return;
        cards.Sort((x, y) => x.Priority.CompareTo(y.Priority)); // random order, so cutting the tail thins evenly
        int keep = Math.Min(cards.Count, budget);
        if (keep <= 0) return;
        float grow = MathF.Min(MathF.Sqrt(cards.Count / (float)keep), 2);
        var middle = clumps.Aggregate(Vector3.Zero, (sum, c) => sum + c.Center) / clumps.Count;
        // Outermost first: they hide the ones further in.
        foreach (var (key, clump, position, dir) in cards.Take(keep).OrderByDescending(c => Vector3.DistanceSquared(c.Position, middle)))
        {
            var rng = new Rng(key ^ 0xCA4D);
            var facing = Vector3.Normalize(dir + 0.45f * RandomVector(rng));
            var (n, b) = Geo.Frame(facing);
            float spin = rng.Range(0, MathF.Tau);
            var u = n * MathF.Cos(spin) + b * MathF.Sin(spin);
            var v = Vector3.Cross(facing, u);
            if (_style.Realistic)
            {
                // The picture is a twig: it grows outwards from the middle of the clump and sinks under its own weight.
                facing = Vector3.Normalize(dir + Vector3.UnitY * 0.35f + 0.6f * RandomVector(rng));
                var growth = dir + 0.7f * RandomVector(rng) - Vector3.UnitY * 0.25f;
                v = Geo.SafeNormalize(growth - facing * Vector3.Dot(growth, facing), Geo.Frame(facing).N);
                u = Vector3.Cross(v, facing);
            }
            float half = MathF.Min(leafSize * grow, clump.Radius * 1.5f) * 0.5f * rng.Range(0.85f, 1.2f);
            if (_r.Weep > 0)
            {
                // Hanging twigs: every card points down and is longer than it is wide.
                facing = Geo.SafeNormalize(facing with { Y = facing.Y * 0.25f }, Vector3.UnitX);
                u = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, facing)) * 0.75f;
                v = Vector3.Cross(facing, u) * 1.8f;
            }
            AddCard(position, u * half, v * half,
                // Normals point away from the clump, not the card. That is what makes flat cards read as a soft volume.
                p => Geo.SafeNormalize(Geo.SafeNormalize(p - clump.Center, dir) + 0.6f * Geo.SafeNormalize(p - middle, dir), dir),
                p => CrownColor(p, bottom, top) * Vary(key) * (0.62f + 0.38f * Math.Clamp(clump.Depth(p), 0, 1)));
        }
    }

    /// <summary>26 directions: towards every neighbour in a 3x3x3 block.</summary>
    private static readonly Vector3[] ViewDirections =
        (from x in new[] { -1, 0, 1 } from y in new[] { -1, 0, 1 } from z in new[] { -1, 0, 1 }
         where (x, y, z) != (0, 0, 0) select Vector3.Normalize(new Vector3(x, y, z))).ToArray();

    /// <summary>
    /// Can a card be seen from any direction it faces? Cards are single-sided, so the others don't matter.
    /// Neighbours count as slightly smaller than they are, because their edges are ragged.
    /// </summary>
    private static bool IsVisible(List<Clump> clumps, Clump own, Vector3 position, Vector3 facing)
    {
        foreach (var direction in ViewDirections)
        {
            if (Vector3.Dot(direction, facing) < 0.25f) continue;
            bool blocked = false;
            foreach (var other in clumps)
                if (other.Key != own.Key && other.Blocks(position, direction, 0.75f)) { blocked = true; break; }
            if (!blocked) return true;
        }
        return false;
    }

    private void AddCard(Vector3 center, Vector3 u, Vector3 v, Func<Vector3, Vector3> normal, Func<Vector3, Vector3> color)
    {
        if (_texture is null) UseTexture(LeafMotif);
        int a = Corner(-1, -1), b = Corner(1, -1), c = Corner(1, 1), d = Corner(-1, 1);
        _mesh.Triangle(a, b, c);
        _mesh.Triangle(a, c, d);
        int Corner(int x, int y)
        {
            var p = center + u * x + v * y;
            return _mesh.Add(p, normal(p), color(p), new Vector2(0.25f + 0.246f * x, 0.5f - 0.492f * y), 1);
        }
    }

    // ---------------------------------------------------------------- retro cards

    /// <summary>Two crossed pictures per clump, the way it was done when 500 triangles was a whole level.</summary>
    private void AddCrosses(List<Clump> all, int budget)
    {
        const int planes = 2;
        int count = Math.Min((all.Count * 2 + 2) / 3, budget / (planes * 4)); // crossed cards stack up fast, so use fewer, bigger clumps
        float grow = MathF.Min(MathF.Cbrt(all.Count / (float)count), 1.6f) * 1.05f;
        float bottom = all.Min(c => c.Center.Y - c.Radius * c.Flatten), top = all.Max(c => c.Center.Y + c.Radius * c.Flatten);
        var clumps = all.Take(count).ToList();
        _crown = clumps;
        var middle = clumps.Aggregate(Vector3.Zero, (sum, c) => sum + c.Center) / count;
        foreach (var clump in clumps.OrderByDescending(c => Vector3.DistanceSquared(c.Center, middle)))
        {
            var rng = new Rng(clump.Key);
            float turn = rng.Range(0, MathF.PI), brightness = Vary(clump.Key);
            for (int i = 0; i < planes; i++)
            {
                float a = turn + MathF.PI * i / planes;
                var u = new Vector3(MathF.Cos(a), rng.Signed() * 0.25f, MathF.Sin(a));
                AddTwoSided(clump.Center, u * clump.Radius * grow, Vector3.UnitY * clump.Radius * clump.Flatten * grow,
                    p => CrownColor(p, bottom, top) * brightness);
            }
        }
    }

    private void AddGrassCards()
    {
        var points = _skeleton.Stems.SelectMany(s => s.Points).ToList();
        // Ears should stand in the picture, not float above it.
        float height = MathF.Max(points.Max(p => p.Y), 0.01f) * (_r.FruitSize > 0 ? 1.2f : 1), lean = _skeleton.Stems.Average(s => s.Points[^1].X - s.Points[0].X);
        // Blades in a current all lean the same way, so the picture leans with them.
        if (_r.Current == 0) lean = 0;
        float reach = points.Max(p => new Vector2(p.X - lean * p.Y / height, p.Z).Length()) * 0.85f + _r.StemRadius;
        int planes = Math.Clamp((_budget - _mesh.TriangleCount) / 4, 1, 2);
        _texture = LeafTexture.Get(LeafTexture.Motif.Blades, true);
        _doubleSided = false;
        for (int i = 0; i < planes; i++)
        {
            float a = _r.Seed % 7 + MathF.PI * i / planes;
            AddTwoSided(new Vector3(lean, height, 0) / 2, new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * reach, new Vector3(lean, height, 0) / 2,
                p => Vector3.Lerp(_foliageColor * 0.6f, _foliageTop, p.Y / height));
        }
    }

    /// <summary>One bent, textured strip per frond.</summary>
    private void AddFronds()
    {
        int budget = _budget - _mesh.TriangleCount, kept = Math.Clamp(budget / 2, 1, _r.StemCount);
        int segments = Math.Clamp(budget / (2 * kept), 1, 3);
        _texture = LeafTexture.Get(LeafTexture.Motif.Frond, true);
        foreach (var stem in _skeleton.Stems)
        {
            if (stem.Level > 0 || !Placement.Keep(stem.Root, kept, _r.StemCount)) continue;
            var across = Geo.SafeNormalize(Vector3.Cross(stem.DirectionAt(0.5f), Vector3.UnitY), Vector3.UnitX) * _r.LeafSize * 0.65f;
            int previous = -1;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                // The strip narrows with the frond, and the picture is cropped to match.
                float width = MathF.Min(1, 1.2f - 0.85f * t);
                var half = across * width;
                var normal = Vector3.Normalize(Vector3.Cross(across, stem.DirectionAt(t)));
                var color = Vector3.Lerp(_foliageColor * 0.7f, _foliageTop, t) * Vary(stem.Key);
                int left = _mesh.Add(stem.PointAt(t) - half, normal, color, new Vector2(0.25f - 0.246f * width, 0.992f - 0.984f * t), t * 0.4f);
                _mesh.Add(stem.PointAt(t) + half, normal, color, new Vector2(0.25f + 0.246f * width, 0.992f - 0.984f * t), t * 0.4f);
                if (previous >= 0)
                {
                    _mesh.Triangle(previous, previous + 1, left + 1);
                    _mesh.Triangle(previous, left + 1, left);
                }
                previous = left;
            }
        }
    }

    /// <summary>Real front and back faces: engines flip normals on double-sided backs, which would point these at the ground.</summary>
    private void AddTwoSided(Vector3 center, Vector3 u, Vector3 v, Func<Vector3, Vector3> color)
    {
        var facing = Vector3.Normalize(Vector3.Cross(u, v));
        AddCard(center, u, v, _ => Vector3.Normalize(facing * 0.4f + Vector3.UnitY), color);
        AddCard(center, -u, v, _ => Vector3.Normalize(-facing * 0.4f + Vector3.UnitY), color);
    }

    // ---------------------------------------------------------------- conifer tiers

    private bool HasBoughs => PlantParameters.HasConiferForms(_r) && _r.ConiferForm == ConiferForm.Branches;

    private void AddTiers(int budget)
    {
        if (HasBoughs)
        {
            if (!AddBoughs(budget)) AddSkirts(budget);
            return;
        }
        bool solid = _style.Solid;
        int solidBudget = solid ? budget : (int)(budget * 0.3f);
        if (!solid && !CanAffordCards(solidBudget)) { AddSkirts(budget); return; }
        int sides = Math.Clamp(solidBudget / (2 * _r.ClumpCount), 4, _style.MaxTierSides);
        int count = Math.Clamp(solidBudget / (2 * sides), 1, _r.ClumpCount);
        if (budget < 2 * sides) return;

        var tiers = Placement.Tiers(_r, _skeleton, count);
        float bottom = tiers[0].Base.Y, top = tiers[^1].Apex.Y;

        foreach (var (at, apex, radius, key) in tiers)
        {
            var rng = new Rng(key);
            float r = solid ? radius : radius * 0.72f;
            float brightness = Vary(key) * (solid ? 1 : _style.Realistic ? 0.8f : 0.45f); // realistic needles have gaps to look through
            float turn = rng.Range(0, MathF.Tau);
            var rim = new int[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = turn + MathF.Tau * s / sides;
                var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                var p = at + o * (r * rng.Range(0.88f, 1.12f)) + Vector3.UnitY * (radius * rng.Range(-0.1f, 0.06f));
                rim[s] = _mesh.Add(p, Vector3.Normalize(o + Vector3.UnitY * 0.6f), CrownColor(p, bottom, top) * brightness, SolidAt, 0.15f);
            }
            int tip = _mesh.Add(apex, Vector3.UnitY, CrownColor(apex, bottom, top) * brightness * 0.8f, SolidAt);
            var inner = Vector3.Lerp(at, apex, 0.2f);
            int under = _mesh.Add(inner, -Vector3.UnitY, CrownColor(inner, bottom, top) * brightness * 0.4f, SolidAt);
            for (int s = 0; s < sides; s++)
            {
                _mesh.Triangle(rim[(s + 1) % sides], rim[s], tip);
                _mesh.Triangle(rim[s], rim[(s + 1) % sides], under);
            }
        }
        if (!solid) AddTierCards(tiers, (budget - count * sides * 2) / 2, bottom, top);
    }

    /// <summary>
    /// Near conifers: branches spiral up the trunk, denser around each tier, reaching as far as the tiers that other
    /// styles and levels draw. Each is a kite folded along its spine like a shallow roof, so it shows from the side too.
    /// Returns false if the budget is too small to cover the crown.
    /// </summary>
    private bool AddBoughs(int budget)
    {
        const int coreSides = 6, coreRings = 3;
        const float leastCover = 1.5f; // boughs may grow this much wider before the tree would look like another one
        var tiers = Placement.Tiers(_r, _skeleton, _r.ClumpCount);
        float bottom = tiers[0].Base.Y, top = tiers[^1].Apex.Y, height = top - bottom, widest = tiers.Max(t => t.Radius);
        int left = budget - coreSides * 2 * coreRings;
        float width = _r.LeafSize * (_style.Realistic ? 0.7f : 0.95f);
        int wanted = Math.Clamp((int)(_r.Density * 15.5f * MathF.Sqrt(widest * widest + height * height) / width) * 2, 24, 1200);
        // From far enough away the dark undersides can go.
        bool under = left / 8 >= wanted / leastCover;
        int count = Math.Min(wanted, left / (under ? 8 : 4));
        if (height <= 0 || count < wanted / leastCover) return false;
        width *= wanted / (float)count;

        AddCore();
        var boughs = new List<(ulong Key, float U, float Angle)>();
        for (int i = 0; i < count; i++)
        {
            ulong key = Rng.Key(_r.Seed, 800_000 + i);
            var rng = new Rng(key);
            // The lower crown has more surface, so more boughs.
            float u = 1 - MathF.Pow(1 - (i + 0.5f) / count, 0.68f), tier = u * tiers.Count;
            tier = float.Lerp(tier, MathF.Floor(tier) + 0.3f, 0.5f * (1 - u));
            boughs.Add((key, tier / tiers.Count, i * 2.39996323f + rng.Signed() * 0.35f));
        }
        UseTexture(LeafTexture.Motif.Bough);
        foreach (var (key, u, angle) in boughs.OrderBy(b => b.U)) // the lowest reach out farthest
        {
            var rng = new Rng(key ^ 0xB006);
            var o = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            var across = Vector3.Cross(Vector3.UnitY, o);
            // The lowest hang below the first tier's rim, like the hem of the cones that far levels draw.
            float y = bottom + height * (u - 0.06f * (1 - u)), reach = MathF.Max(Radius(y) * rng.Range(0.9f, 1.08f), widest * 0.16f);
            // Old branches hang, young ones near the top reach for the light.
            float drop = reach * (0.5f - 1.6f * MathF.Pow(u, 12)) * rng.Range(0.8f, 1.2f);
            var tip = Axis(y) + o * reach;
            var start = Axis(y + drop) with { Y = y + drop };
            float half = MathF.Min(width * (0.6f + 0.4f * reach / widest), reach * 1.1f) * 0.5f * rng.Range(0.9f, 1.15f);
            var middle = Vector3.Lerp(start, tip, LeafTexture.BoughWidest) + Vector3.UnitY * (reach * 0.09f);
            var edge = across * half - Vector3.UnitY * (half * 0.8f);
            var otherEdge = -across * half - Vector3.UnitY * (half * 0.8f);
            float tint = Vary(key);
            for (int face = 0; face < (under ? 2 : 1); face++)
            {
                bool above = face == 0;
                int a = Corner(start, 0, 0), m = Corner(middle, 0, LeafTexture.BoughWidest), t = Corner(tip, 0, 1);
                int l = Corner(middle + edge, 1, LeafTexture.BoughWidest), r = Corner(middle + otherEdge, -1, LeafTexture.BoughWidest);
                Face(a, l, m); Face(a, m, r); Face(m, l, t); Face(m, t, r);

                void Face(int i, int j, int k) { if (above) _mesh.Triangle(i, k, j); else _mesh.Triangle(i, j, k); }
                int Corner(Vector3 p, float side, float along)
                {
                    var normal = above ? o * (0.35f + 0.65f * along) + Vector3.UnitY * 0.75f + across * side * 0.45f : o * 0.8f - Vector3.UnitY * 0.5f + across * side * 0.3f;
                    // Light fades towards the trunk.
                    float shade = tint * (0.5f + 0.6f * along) * (above ? 1 : 0.8f);
                    return _mesh.Add(p, Vector3.Normalize(normal), CrownColor(p, bottom, top) * shade, new Vector2(0.25f + 0.246f * side, 0.996f - 0.992f * along), 0.25f + 0.75f * along);
                }
            }
        }
        return true;

        // Outline of the crown: straight between tiers, closing at the top.
        float Radius(float y)
        {
            for (int i = 0; i < tiers.Count; i++)
            {
                var (y1, r1) = i + 1 < tiers.Count ? (tiers[i + 1].Base.Y, tiers[i + 1].Radius) : (top, 0);
                if (y <= y1) return float.Lerp(tiers[i].Radius, r1, Math.Clamp((y - tiers[i].Base.Y) / MathF.Max(y1 - tiers[i].Base.Y, 1e-4f), 0, 1));
            }
            return 0;
        }

        Vector3 Axis(float y)
        {
            var points = _skeleton.Stems[0].Points;
            for (int i = 1; i < points.Length; i++)
                if (points[i].Y >= y) return Vector3.Lerp(points[i - 1], points[i], Math.Clamp((y - points[i - 1].Y) / MathF.Max(points[i].Y - points[i - 1].Y, 1e-4f), 0, 1));
            return points[^1];
        }

        // A dark spindle: no daylight through the middle, and it hides the far side's boughs from the pixel shader.
        void AddCore()
        {
            var rings = new int[coreRings][];
            for (int k = 0; k < coreRings; k++)
            {
                float u = k / (float)coreRings, y = bottom + height * (0.05f + (_style.Realistic ? 0.75f : 0.87f) * u), r = Radius(y) * (k == 0 ? 0.17f : 0.27f - 0.12f * u) * (_style.Realistic ? 0.75f : 1);
                rings[k] = new int[coreSides];
                for (int s = 0; s < coreSides; s++)
                {
                    float a = MathF.Tau * (s + k * 0.5f) / coreSides;
                    var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                    var p = Axis(y) with { Y = y } + o * r;
                    rings[k][s] = _mesh.Add(p, Vector3.Normalize(o + Vector3.UnitY * 0.4f), CrownColor(p, bottom, top) * 0.3f, SolidAt, 0.1f);
                }
            }
            float end = bottom + height * (_style.Realistic ? 0.8f : 0.88f);
            int tip = _mesh.Add(Axis(end) with { Y = end }, Vector3.UnitY, CrownColor(Axis(end), bottom, top) * 0.35f, SolidAt);
            int below = _mesh.Add(Axis(bottom) + Vector3.UnitY * height * 0.05f, -Vector3.UnitY, _foliageColor * 0.2f, SolidAt);
            for (int s = 0; s < coreSides; s++)
            {
                int n = (s + 1) % coreSides;
                _mesh.Triangle(rings[0][s], rings[0][n], below);
                _mesh.Triangle(rings[^1][n], rings[^1][s], tip);
                for (int k = 0; k + 1 < coreRings; k++)
                {
                    _mesh.Triangle(rings[k][n], rings[k][s], rings[k + 1][s]);
                    _mesh.Triangle(rings[k][n], rings[k + 1][s], rings[k + 1][n]);
                }
            }
        }
    }

    private float TierLeafSize => _r.LeafSize * (_style.Pixelated ? 1.5f : 1);

    /// <summary>Cards on one square metre of a tier.</summary>
    private float TierCardDensity => _r.Density * 2.6f / (TierLeafSize * TierLeafSize);

    /// <summary>With much fewer cards, the rest would have to grow so much that they look like another tree.</summary>
    private bool CanAffordCards(int coreBudget)
    {
        if (_budget < _r.ClumpCount * 24) return false;
        int cards = TierCards(Placement.Tiers(_r, _skeleton, _r.ClumpCount)).Count;
        return (_budget * 0.85f - coreBudget) / 2 >= cards * 0.6f;
    }

    /// <summary>
    /// Far conifers: each tier is a cone with its leaf cards painted on, see <see cref="LeafTexture.Skirt"/>.
    /// Looks like the leafy version from a distance, with neither its triangles nor its overdraw.
    /// </summary>
    private void AddSkirts(int budget)
    {
        // An even number of sides, so the texture can run back and forth around the cone without a seam.
        int count = Math.Clamp(budget / 4, 1, _r.ClumpCount);
        int sides = Math.Clamp(budget / (2 * count) / 2 * 2, 4, _style.Pixelated ? 6 : 8);
        bool under = sides >= 6 || budget < 6 * count;
        if (!under) sides = 6; // roundness shows from afar, undersides don't
        if (budget < sides * count * (under ? 2 : 1)) { count = Math.Max(budget / 8, 1); (sides, under) = (4, true); }
        if (budget < 8) return;

        float reach = TierLeafSize * LeafTexture.SkirtSpan(_style.Pixelated);
        _texture = LeafTexture.Skirt(HasBoughs ? LeafTexture.Motif.Bough : LeafMotif, _style.Pixelated, Math.Clamp((int)(TierCardDensity * reach * reach), 1, 60), RealBark);
        var tiers = Placement.Tiers(_r, _skeleton, count);
        float bottom = tiers[0].Base.Y, top = tiers[^1].Apex.Y;
        float hem = HasBoughs ? 0.9f : 1; // boughs leave gaps that a closed cone doesn't
        foreach (var (at, apex, radius, key) in tiers.AsEnumerable().Reverse()) // the top tiers hide the ones below
        {
            var rng = new Rng(key);
            float brightness = Vary(key), turn = rng.Range(0, MathF.Tau);
            float slant = MathF.Sqrt(radius * radius + Vector3.DistanceSquared(at, apex));
            // Real cards sit up to 90% down the slant and hang on by half their length.
            float length = 0.9f + MathF.Min(TierLeafSize, radius * 1.3f) * 0.5f / slant;
            slant *= length;
            float width = MathF.Min(MathF.Tau * radius * length / sides / reach, 1), left = rng.Range(0, 1 - width);
            int[] rim = new int[sides], inner = new int[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = turn + MathF.Tau * s / sides;
                var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                var edge = at + o * (radius * hem * rng.Range(0.94f, 1.06f)) + Vector3.UnitY * (radius * rng.Range(-0.08f, 0.04f));
                var p = apex + (edge - apex) * length;
                var normal = Vector3.Normalize(o + Vector3.UnitY * 0.7f);
                rim[s] = _mesh.Add(p, normal, CrownColor(p, bottom, top) * brightness, SkirtUv(left + (s % 2) * width, 0), 0.6f);
                if (!under) continue;
                p = Vector3.Lerp(apex, edge, 0.8f);
                inner[s] = _mesh.Add(p, Vector3.Normalize(o * 0.3f - Vector3.UnitY), CrownColor(p, bottom, top) * brightness * 0.4f, SolidAt, 0.15f);
            }
            int tip = _mesh.Add(apex, Vector3.UnitY, CrownColor(apex, bottom, top) * brightness * 0.75f, SkirtUv(left + width / 2, slant / reach));
            int middle = under ? _mesh.Add(Vector3.Lerp(at, apex, 0.35f), -Vector3.UnitY, CrownColor(at, bottom, top) * brightness * 0.3f, SolidAt) : 0;
            for (int s = 0; s < sides; s++)
            {
                _mesh.Triangle(rim[(s + 1) % sides], rim[s], tip);
                if (under) _mesh.Triangle(inner[s], inner[(s + 1) % sides], middle);
            }
        }

        static Vector2 SkirtUv(float x, float up) => new(0.004f + 0.492f * x, 0.996f - 0.992f * MathF.Min(up, 1));
    }

    private List<(ulong Priority, int Tier, float Along, float Angle)> TierCards(List<Tier> tiers)
    {
        var cards = new List<(ulong Priority, int Tier, float Along, float Angle)>();
        for (int t = 0; t < tiers.Count; t++)
        {
            var tier = tiers[t];
            float slant = MathF.Sqrt(tier.Radius * tier.Radius + Vector3.DistanceSquared(tier.Base, tier.Apex));
            int count = Math.Min((int)MathF.Ceiling(MathF.PI * tier.Radius * slant * TierCardDensity) + 3, 2000);
            for (int i = 0; i < count; i++)
            {
                ulong key = Rng.Key(tier.Key, i);
                // sqrt: a cone has more surface near the rim.
                float along = MathF.Sqrt((i + 0.5f) / count);
                if (t + 1 < tiers.Count)
                {
                    // Tucked under the skirt of the tier above: never seen.
                    var above = tiers[t + 1];
                    float y = float.Lerp(tier.Apex.Y, tier.Base.Y, along * 0.9f);
                    float skirt = above.Radius * (above.Apex.Y - y) / MathF.Max(above.Apex.Y - above.Base.Y, 1e-4f);
                    if (y > above.Base.Y && along * 0.9f * tier.Radius < skirt * 0.85f) continue;
                }
                cards.Add((key, t, along, i * 2.39996323f + new Rng(key).Signed() * 0.3f));
            }
        }
        return cards;
    }

    private void AddTierCards(List<Tier> tiers, int budget, float bottom, float top)
    {
        float leafSize = TierLeafSize;
        var cards = TierCards(tiers);
        cards.Sort((x, y) => x.Priority.CompareTo(y.Priority));
        int keep = Math.Min(cards.Count, budget);
        if (keep <= 0) return;
        float grow = MathF.Min(MathF.Sqrt(cards.Count / (float)keep), 2);
        foreach (var (key, index, along, angle) in cards.Take(keep).OrderByDescending(c => c.Along * tiers[c.Tier].Radius))
        {
            var rng = new Rng(key ^ 0xCA4D);
            var (at, apex, radius, _) = tiers[index];
            var o = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            var rim = at + o * radius;
            var down = Vector3.Normalize(rim - apex + o * radius * rng.Range(0, 0.6f)); // lifted a bit off the cone
            var across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, o));
            float half = MathF.Min(leafSize * grow, radius * 1.3f) * 0.5f * rng.Range(0.85f, 1.15f);
            var p = Vector3.Lerp(apex, rim, along * 0.9f);
            var outward = Vector3.Normalize(o + Vector3.UnitY * 0.7f);
            // across × -down points away from the trunk, so the front face does too.
            AddCard(p, across * half, -down * half,
                q => Geo.SafeNormalize(outward + (q - p) * 0.4f / half, outward),
                q => CrownColor(q, bottom, top) * Vary(key) * (0.6f + 0.4f * Math.Clamp(new Vector2(q.X - at.X, q.Z - at.Z).Length() / radius, 0, 1)));
        }
    }

    // ---------------------------------------------------------------- single leaves and flowers

    private void AddLeaves(List<Stem> stems, int budget)
    {
        var bearing = stems.Where(s => s.Level == _r.BranchLevels).ToList();
        if (bearing.Count == 0) return;
        int wanted = _style.Chunky ? Math.Max(2, _r.LeafCount * 3 / 5) : _r.LeafCount;
        int perStem = Math.Min(wanted, budget / (2 * bearing.Count));
        if (perStem == 0) return;
        float widen = MathF.Min(_r.LeafCount / (float)perStem, 3);
        bool paired = _r.LeafArrangement == LeafArrangement.Paired;
        foreach (var stem in bearing)
            foreach (var leaf in Placement.Leaves(_r, stem, perStem))
            {
                float width = leaf.Length * (paired ? MathF.Min(0.2f * widen, 0.45f) : MathF.Min(0.2f * widen, 0.4f));
                var color = Vector3.Lerp(_foliageColor, _foliageTop, paired ? leaf.Along : leaf.Order * 0.7f) * Vary(stem.Key) * leaf.Tint;
                AddLeaf(leaf.Start, leaf.Direction, leaf.Length, width, color * 0.75f, color, paired ? 0.12f : 0.25f, glow: _r.GlowTips);
            }
    }

    /// <summary>A folded diamond, 2 triangles. Real geometry instead of a cutout card: no wasted pixels at all.</summary>
    /// <param name="level">Turns the shading normals sideways. Engines flip them on the back, so what looks up is black from below.</param>
    private void AddLeaf(Vector3 start, Vector3 dir, float length, float width, Vector3 baseColor, Vector3 tipColor, float sag, float fold = 0.35f, float level = 0, float glow = 0)
    {
        var across = Geo.SafeNormalize(Vector3.Cross(dir, Vector3.UnitY), Vector3.UnitX);
        var up = Vector3.Cross(across, dir);
        var mid = start + dir * (length * 0.45f);
        int root = _mesh.Add(start, Soft(up), baseColor, SolidAt, 0.3f);
        int right = _mesh.Add(mid + across * width + up * width * fold, Soft(up - across * 0.35f), tipColor, SolidAt, 0.5f);
        int tip = _mesh.Add(start + dir * length - Vector3.UnitY * length * sag, Soft(up + dir * 0.3f), tipColor, Lit(glow), 0.8f);
        int left = _mesh.Add(mid - across * width + up * width * fold, Soft(up + across * 0.35f), tipColor, SolidAt, 0.5f);
        _mesh.Triangle(root, right, tip);
        _mesh.Triangle(root, tip, left);

        Vector3 Soft(Vector3 n) => Vector3.Normalize(n with { Y = n.Y * (1 - level) });
    }

    private void AddFlowers(List<Stem> stems)
    {
        var tips = stems.Where(s => s.Level == _r.BranchLevels).ToList();
        if (tips.Count == 0) return;
        int each = (_budget - _mesh.TriangleCount) * (_r.Foliage == FoliageKind.Pads ? 1 : 2) / (_r.Foliage == FoliageKind.Pads ? 2 : 3) / tips.Count;
        const int center = 5;
        int petals = Math.Min(_style.Chunky ? Math.Max(3, _r.PetalCount * 2 / 3) : _r.PetalCount, (each - center) / 2);
        bool heartless = petals < 4;
        if (heartless) petals = Math.Min(_r.PetalCount, each / 2);
        foreach (var stem in tips)
        {
            var at = stem.Points[^1];
            var side = Geo.SafeNormalize(stem.DirectionAt(1) with { Y = 0 }, Vector3.UnitZ);
            var facing = Vector3.Normalize(Vector3.Lerp(stem.DirectionAt(1) + Vector3.UnitY * 0.4f, side, _r.FlowerTilt));
            var (n, b) = Geo.Frame(facing);
            float radius = _r.FlowerSize * 0.5f * Vary(stem.Key);
            var color = _flowerColor * Vary(stem.Key ^ 5);
            if (petals < 3)
            {
                if (each < 2) continue;
                AddLeaf(at - n * radius, n, radius * 2, radius, color, color, 0, 0, glow: 0.6f * _r.GlowFlowers);
                continue;
            }
            for (int i = 0; i < petals; i++)
            {
                float a = MathF.Tau * i / petals;
                var o = Vector3.Normalize(n * MathF.Cos(a) + b * MathF.Sin(a) + facing * (0.25f + _r.FlowerCup * (i % 2 == 0 ? 0.5f : 1.7f)));
                AddLeaf(at, o, radius * (i % 2 == 0 ? 1 : 1 - 0.2f * _r.FlowerCup), radius * MathF.Min((2.2f + 1.6f * _r.FlowerCup) / petals, 0.6f), heartless ? _heartColor : color * 0.8f, color, 0.1f, 0.1f, 0.85f * _r.FlowerCup, 0.55f * _r.GlowFlowers);
            }
            if (heartless) continue;
            int top = _mesh.Add(at + facing * radius * 0.3f, facing, _heartColor, Lit(_r.GlowFlowers), 0.5f);
            int first = -1;
            for (int i = 0; i < center; i++)
            {
                float a = MathF.Tau * i / center;
                var o = n * MathF.Cos(a) + b * MathF.Sin(a);
                int v = _mesh.Add(at + o * radius * _r.HeartSize + facing * radius * 0.1f, Vector3.Normalize(o + facing), _heartColor * 0.7f, Lit(0.6f * _r.GlowFlowers), 0.5f);
                if (i == 0) first = v;
            }
            for (int i = 0; i < center; i++) _mesh.Triangle(first + i, first + (i + 1) % center, top);
        }
    }

    // ---------------------------------------------------------------- shared

    private Vector3 CrownColor(Vector3 p, float bottom, float top)
    {
        float t = Math.Clamp((p.Y - bottom) / MathF.Max(top - bottom, 1e-4f), 0, 1);
        return Vector3.Lerp(_foliageColor, _foliageTop, t * t * (3 - 2 * t));
    }

    private float Vary(ulong key) => 1 + _r.ColorVariation * new Rng(key ^ 0xC0105).Signed();

    private static Vector3 RandomVector(Rng rng) => new(rng.Signed(), rng.Signed(), rng.Signed());
}

internal sealed record Icosphere(Vector3[] Points, int[] Indices)
{
    /// <summary>8 triangles.</summary>
    public static Icosphere Crude { get; } = new(
        [Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitY],
        [1, 0, 4, 2, 1, 4, 3, 2, 4, 0, 3, 4, 0, 1, 5, 1, 2, 5, 2, 3, 5, 3, 0, 5]);
    /// <summary>20 triangles.</summary>
    public static Icosphere Coarse { get; } = Create();
    /// <summary>80 triangles.</summary>
    public static Icosphere Fine { get; } = Coarse.Subdivide();
    /// <summary>320 triangles.</summary>
    public static Icosphere Smooth { get; } = Fine.Subdivide();

    private static Icosphere Create()
    {
        float g = (1 + MathF.Sqrt(5)) / 2;
        Vector3[] p =
        [
            new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g),
            new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1),
        ];
        return new(p.Select(Vector3.Normalize).ToArray(),
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        ]);
    }

    private Icosphere Subdivide()
    {
        var points = Points.ToList();
        var edges = new Dictionary<(int, int), int>();
        var indices = new List<int>();
        for (int i = 0; i < Indices.Length; i += 3)
        {
            int a = Indices[i], b = Indices[i + 1], c = Indices[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            indices.AddRange([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca]);
        }
        return new(points.ToArray(), indices.ToArray());

        int Mid(int a, int b)
        {
            var key = (Math.Min(a, b), Math.Max(a, b));
            if (edges.TryGetValue(key, out int m)) return m;
            points.Add(Vector3.Normalize(points[a] + points[b]));
            return edges[key] = points.Count - 1;
        }
    }
}
