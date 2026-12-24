using Godot;
using static BadVeggies.World.Noise;

namespace BadVeggies.World;

/// <summary>
/// What grows in and on the water. The island has one water level, so fresh and salt water are told apart by place:
/// the long inlet and the ponds count as fresh, the open coast as sea, warm in the south and east and cold elsewhere.
/// Like <see cref="Planting"/>, every answer depends on the position alone.
/// </summary>
public sealed class WaterGarden(Island island, uint seed, float quality)
{
    public const float Cell = 40, Range = 150;
    /// <summary>Nobody sees further than this through water, from above or from below.</summary>
    private const float Murk = 80;
    private const float Spacing = 1.05f, InletReach = 2150;

    /// <summary>Floating leaves are drawn this much above the surface, or the two would flicker in the distance.</summary>
    private const float Afloat = 0.015f;

    private readonly Dictionary<string, Species> _plants = Load(quality);

    private static Dictionary<string, Species> Load(float quality)
    {
        var plants = new Dictionary<string, Species>();
        void Soft(string names, float wind, float range = Range) { foreach (string n in names.Split(' ')) plants[n] = PlantLibrary.WaterPlant(n, quality * 2.2f, range, wind, solid: false); }
        Soft("water_lily pink_lily giant_lily frogbit duckweed", 0);
        Soft("lotus cattail yellow_iris bulrush arrowhead", 1.2f);
        Soft("crowfoot pondweed milfoil tape_grass seagrass eelgrass bladderwrack red_algae sargassum", 3, Murk);
        Soft("sea_lettuce anemone", 1.5f, 45);
        Soft("kelp bull_kelp", 2, 120);
        foreach (string n in "staghorn fire_coral sea_fan pillar_coral brain_coral table_coral tube_sponge barrel_sponge".Split(' '))
            plants[n] = PlantLibrary.WaterPlant(n, quality * 2.2f, Murk, 0, solid: true);
        return plants;
    }

    public CellContent? Grow(int cx, int cz)
    {
        var sorter = new Planting.Sorter();
        const int n = (int)(Cell / Spacing);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int gi = cx * n + i, gj = cz * n + j;
                float x = cx * Cell + (i + Noise.Random(gi, gj, seed + 200)) * Cell / n, z = cz * Cell + (j + Noise.Random(gi, gj, seed + 201)) * Cell / n;
                if (Math.Abs(x) > Island.Width / 2 - 8 || Math.Abs(z) > Island.Width / 2 - 8) continue;
                float depth = -island.HeightAt(x, z);
                if (depth is < -0.35f or > 17) continue;
                var spot = new Spot(x, z, depth, Noise.Random(gi, gj, seed + 202), Noise.Random(gi, gj, seed + 203), Noise.Random(gi, gj, seed + 204));
                if (IsFresh(x, z)) Fresh(sorter, spot); else Salt(sorter, spot);
            }
        return sorter.Finish(3);
    }

    /// <param name="Pick">Decides whether anything grows here.</param>
    /// <param name="Kind">Decides what.</param>
    private readonly record struct Spot(float X, float Z, float Depth, float Pick, float Kind, float Size)
    {
        /// <summary>True in a share of all places.</summary>
        public bool Takes(float share) => Pick < share;
    }

    /// <summary>In the inlet, or in a pond with land on all sides.</summary>
    private bool IsFresh(float x, float z)
    {
        if (x * x + z * z < InletReach * InletReach) return true;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Tau / 8;
            bool land = false;
            for (int r = 1; r <= 6 && !land; r++) land = island.HeightAt(x + MathF.Cos(a) * r * 16, z + MathF.Sin(a) * r * 16) > 0;
            if (!land) return false;
        }
        return true;
    }

    /// <summary>-0.6 to 0.6 or so, in patches of about this many metres.</summary>
    private float Patches(in Spot s, float metres, uint channel) => Fbm(s.X / metres, s.Z / metres, seed + channel, 3);

    private void Fresh(Planting.Sorter sorter, in Spot s)
    {
        var biome = Biomes.At(s.X, s.Z, seed);
        float d = s.Depth, stands = Patches(s, 26, 210), pads = Patches(s, 34, 211), weeds = Patches(s, 30, 212);
        float share = 0;

        // A belt of tall plants along the shore, with gaps to look through. The swamp has its reeds already.
        if (d < 0.75f && biome != Biome.Wetlands && s.Takes(0.42f * Smooth(0.02f, 0.2f, stands) * Smooth(-0.35f, -0.1f, d)))
        {
            float kind = Smooth(-0.35f, 0.35f, Patches(s, 40, 213)) * 0.8f + s.Kind * 0.2f;
            Stand(sorter, kind < 0.45f ? "cattail" : kind < 0.62f ? "bulrush" : kind < 0.8f ? "yellow_iris" : "arrowhead", s, 0.75f, 1.2f);
            return;
        }
        // Leaves on the water want a calm place that isn't too deep.
        if (d is > 0.25f and < 3.2f && pads > 0.06f)
        {
            share = 0.24f * Smooth(0.06f, 0.2f, pads) * (1 - Smooth(2.2f, 3.2f, d));
            bool warm = biome == Biome.Wetlands;
            if (s.Takes(share))
            {
                float kind = Smooth(-0.3f, 0.3f, Patches(s, 22, 214)) * 0.75f + s.Kind * 0.25f;
                string plant = warm ? kind < 0.3f ? "giant_lily" : kind < 0.6f ? "pink_lily" : "lotus" : kind < 0.42f ? "water_lily" : kind < 0.6f ? "pink_lily" : kind < 0.75f ? "frogbit" : "water_lily";
                // Leaves of three metres need more room than this grid gives.
                if (plant == "giant_lily" && s.Kind > 0.3f) return;
                Float(sorter, plant, s);
                return;
            }
        }
        if (d is > 0.05f and < 1.3f && s.Takes(share + 0.2f * Smooth(0.14f, 0.3f, Patches(s, 17, 215)))) { Float(sorter, "duckweed", s); return; }
        if (d is > 0.7f and < 6.5f && s.Takes(share + 0.3f * Smooth(-0.05f, 0.25f, weeds) * (1 - Smooth(4, 6.5f, d))))
            Weed(sorter, s.Kind switch { < 0.3f => "crowfoot", < 0.55f => "pondweed", < 0.8f => "milfoil", _ => "tape_grass" }, s, 0.7f, 1.3f);
    }

    private void Salt(Planting.Sorter sorter, in Spot s)
    {
        if (s.Depth < 0.5f) return; // surf
        var biome = Biomes.At(s.X, s.Z, seed);
        float d = s.Depth, reef = Patches(s, 42, 220), meadow = Patches(s, 55, 221);
        if (biome is Biome.Rainforest or Biome.Outback or Biome.Savanna or Biome.Wetlands)
        {
            float grown = Smooth(0.0f, 0.22f, reef) * Smooth(1.0f, 2.4f, d) * (1 - Smooth(9, 15, d));
            if (s.Takes(0.42f * grown))
            {
                // Neighbours are alike, so a reef has a brain coral corner and a staghorn thicket.
                float kind = Smooth(-0.35f, 0.35f, Patches(s, 9, 222)) * 0.55f + s.Kind * 0.45f;
                string plant = kind switch
                {
                    < 0.24f => "brain_coral", < 0.36f => "pillar_coral", < 0.54f => "staghorn", < 0.64f => "table_coral", < 0.73f => "fire_coral",
                    < 0.82f => "sea_fan", < 0.90f => "tube_sponge", < 0.94f => "barrel_sponge", _ => "anemone",
                };
                Rest(sorter, plant, s, 0.8f, 2.4f);
            }
            else if (d is > 0.8f and < 7 && s.Takes(0.42f * grown + 0.5f * Smooth(-0.02f, 0.25f, meadow) * (1 - grown))) Weed(sorter, s.Kind < 0.97f ? "seagrass" : "sargassum", s, 0.8f, 1.35f);
            return;
        }
        // Cold water: kelp forests offshore, brown and red weed on the stones closer in.
        float forest = Smooth(-0.05f, 0.2f, reef) * Smooth(3.5f, 5.5f, d) * (1 - Smooth(13, 17, d));
        if (s.Takes(0.075f * forest)) { Weed(sorter, s.Kind < 0.8f ? "kelp" : "bull_kelp", s, 0.6f, 1.35f); return; }
        if (d < 9 && s.Takes(0.075f * forest + 0.3f * Smooth(-0.05f, 0.25f, meadow) * (1 - Smooth(5, 9, d))))
            Weed(sorter, s.Kind switch { < 0.4f => "bladderwrack", < 0.62f => "red_algae", < 0.75f => "sea_lettuce", _ => "eelgrass" }, s, 0.7f, 1.35f);
    }

    private void Stand(Planting.Sorter sorter, string name, in Spot s, float small, float large) =>
        sorter.Add(_plants[name], s.X, -s.Depth - 0.05f, s.Z, Lerp(small, large, s.Size), s.Kind * 70, Vector3.Up);

    private void Float(Planting.Sorter sorter, string name, in Spot s) =>
        sorter.Add(_plants[name], s.X, Afloat + s.Size * 0.01f, s.Z, Lerp(0.75f, 1.3f, s.Size), s.Kind * 70, Vector3.Up);

    /// <summary>Something that grows up from the bottom but never out of the water, and leans with the current.</summary>
    private void Weed(Planting.Sorter sorter, string name, in Spot s, float small, float large)
    {
        var plant = _plants[name];
        float scale = Math.Min(Lerp(small, large, s.Size), s.Depth * 0.92f / plant.Height);
        if (scale < small * 0.45f) return;
        // The inlet flows south to the sea; along the coast the current wanders. +X of the export has to point downstream.
        float flow = IsInlet(s) ? -Mathf.Pi / 2 : Fbm(s.X / 260, s.Z / 260, seed + 230, 2) * 7;
        sorter.Add(plant, s.X, -s.Depth - 0.04f, s.Z, scale, flow + (s.Kind - 0.5f) * 0.9f, Vector3.Up);
    }

    private static bool IsInlet(in Spot s) => s.X * s.X + s.Z * s.Z < InletReach * InletReach;

    /// <summary>A coral, tilted with the ground.</summary>
    private void Rest(Planting.Sorter sorter, string name, in Spot s, float small, float large)
    {
        var plant = _plants[name];
        var (sx, sz) = island.SlopeAt(s.X, s.Z);
        float scale = Math.Min(Lerp(small, large, s.Size * s.Size), s.Depth * 0.8f / plant.Height);
        sorter.Add(plant, s.X, -s.Depth - 0.05f * scale, s.Z, scale, s.Kind * 700, new Vector3(-sx, 1.5f, -sz).Normalized());
    }
}
