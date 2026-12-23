using System.Text.Json;
using System.Text.Json.Serialization;

namespace BadVeggies.Core;

public enum PlantStyle { Stylized, LowPoly, Voxel, Retro, Toon }
public enum StemForm { Tube, Ribbon }
/// <summary>Flat: all branches reach for the same height, like an acacia's table top.</summary>
public enum CrownShape { Round, Cone, Column, Umbrella, Flat }
/// <summary>Fronds: a rosette of long leaves on every branch tip, or on the stem if there are no branches. Palms, yuccas, aloes.</summary>
public enum FoliageKind { None, Clumps, Tiers, Leaves, Fronds }
/// <summary>Branches: separate drooping boughs. Layers: stacked cones covered in leaf cards, simpler and cheaper.</summary>
public enum ConiferForm { Branches, Layers }
public enum LeafArrangement { Paired, Spiral }
public enum LeafShape { Round, Pointed, Needle }

/// <summary>
/// Everything that defines a plant. Same recipe, same plant. Kept flat on purpose:
/// it makes cloning, undo, sliders and mutation trivial (see <see cref="PlantParameters"/>).
/// Lengths are metres, angles are degrees, colours are sRGB hex.
/// </summary>
public sealed class PlantRecipe
{
    public string Name { get; set; } = "Plant";
    public string Species { get; set; } = "";
    public ulong Seed { get; set; } = 1;
    public PlantStyle Style { get; set; }
    /// <summary>Hard upper limit for LOD0. The mesher fits the plant to this.</summary>
    public int TriangleBudget { get; set; } = 2000;

    // Stems
    public StemForm StemForm { get; set; }
    public int StemCount { get; set; } = 1;
    public float Height { get; set; } = 5;
    public float HeightVariation { get; set; } = 0.1f;
    public float StemRadius { get; set; } = 0.2f;
    public float Taper { get; set; } = 0.7f;
    public float RootFlare { get; set; }
    public float BaseSpread { get; set; }
    public float Lean { get; set; }
    public float Gnarl { get; set; } = 0.2f;
    public float Droop { get; set; }
    /// <summary>How much thicker the trunk is in the middle; 1 doubles it.</summary>
    public float Bulge { get; set; }

    // Dead wood. Only for plants without foliage, see PlantParameters.IsBare.
    /// <summary>Share of the trunk that is missing: 0.4 is a snag, 0.9 a stump.</summary>
    public float Snap { get; set; }
    /// <summary>1: lies on the ground, cut or torn off at the base.</summary>
    public int Fallen { get; set; }

    // Stilt roots, arching from the trunk to the ground. Height and spread are shares of the plant's height.
    public int StiltRoots { get; set; }
    public float StiltHeight { get; set; } = 0.2f;
    public float StiltSpread { get; set; } = 0.2f;

    // Branches
    public int BranchLevels { get; set; }
    public int BranchCount { get; set; } = 6;
    public float BranchStart { get; set; } = 0.35f;
    public float BranchAngle { get; set; } = 55;
    public float BranchLength { get; set; } = 0.5f;
    public CrownShape Crown { get; set; }

    // Foliage
    public FoliageKind Foliage { get; set; }
    /// <summary>Only stylized conifers with needles have both; see <see cref="PlantParameters.HasConiferForms"/>.</summary>
    public ConiferForm ConiferForm { get; set; }
    public int ClumpCount { get; set; } = 12;
    public float ClumpSize { get; set; } = 1;
    public float ClumpFlatten { get; set; } = 0.8f;
    /// <summary>Stretches clumps towards the ground, the outer ones most: a weeping crown.</summary>
    public float Weep { get; set; }
    public float Density { get; set; } = 0.6f;
    public float LeafSize { get; set; } = 0.5f;
    public int LeafCount { get; set; } = 10;
    public LeafArrangement LeafArrangement { get; set; }
    public LeafShape LeafShape { get; set; }
    /// <summary>Share of the frond's length.</summary>
    public float FrondWidth { get; set; } = 0.3f;
    public float FrondDroop { get; set; } = 0.8f;

    // Flowers
    public float FlowerSize { get; set; }
    public int PetalCount { get; set; } = 6;

    // Style specific
    /// <summary>Voxel: finest allowed resolution, in blocks along the plant's longest side.</summary>
    public int VoxelDetail { get; set; } = 26;
    /// <summary>Toon: ink line thickness, as a share of the plant's height.</summary>
    public float OutlineWidth { get; set; } = 0.006f;

    // Colour
    public string StemColor { get; set; } = "#6B4A32";
    /// <summary>Bark of the upper trunk and the branches. Empty: the same as <see cref="StemColor"/>.</summary>
    public string StemTopColor { get; set; } = "";
    public string FoliageColor { get; set; } = "#3F6B2A";
    public string FoliageTopColor { get; set; } = "#8DB548";
    public string FlowerColor { get; set; } = "#E8628C";
    public float ColorVariation { get; set; } = 0.15f;

    public PlantRecipe Clone() => (PlantRecipe)MemberwiseClone();

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static PlantRecipe FromJson(string json) =>
        JsonSerializer.Deserialize<PlantRecipe>(json, Json) ?? throw new InvalidDataException("Empty recipe.");
}
