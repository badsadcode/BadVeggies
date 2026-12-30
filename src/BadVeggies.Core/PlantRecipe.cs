using System.Text.Json;
using System.Text.Json.Serialization;

namespace BadVeggies.Core;

public enum PlantStyle { Stylized, LowPoly, Voxel, Retro, Toon, Realistic }
public enum StemForm { Tube, Ribbon }
/// <summary>Flat: all branches reach for the same height, like an acacia's table top.</summary>
public enum CrownShape { Round, Cone, Column, Umbrella, Flat }
/// <summary>Fronds: a rosette of long leaves on every branch tip, or on the stem if there are no branches. Palms, yuccas, aloes.</summary>
/// <summary>Vine: leaves lying on the surface a climbing plant holds on to, see <see cref="VineForm"/>.</summary>
/// <summary>Pads: round leaves on the water at y = 0, and on stems above it. Bodies: smooth solids on the stems, for corals.</summary>
/// <summary>Caps: mushroom caps on the trunk and every branch. Pitchers: open vessels with a lid, standing in a rosette of leaves.</summary>
public enum FoliageKind { None, Clumps, Tiers, Leaves, Fronds, Vine, Pads, Bodies, Caps, Pitchers }
/// <summary>Branches: separate drooping boughs. Layers: stacked cones covered in leaf cards, simpler and cheaper.</summary>
public enum ConiferForm { Branches, Layers }
public enum LeafArrangement { Paired, Spiral }
/// <summary>Lobed: oak. Palmate: maple, vine. Compound: rowan, rose. Those three only differ in the realistic style.</summary>
public enum LeafShape { Round, Pointed, Needle, Lobed, Palmate, Compound }
/// <summary>Only the realistic style has room for the difference.</summary>
public enum BarkKind { Ridged, Plated, Smooth, Birch, Ringed, Polyps, Maze, Veined }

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

    /// <summary>Winds the trunk into a corkscrew this wide, as a share of its height.</summary>
    public float Coil { get; set; }
    public float CoilTurns { get; set; } = 2;
    /// <summary>Rolls up the ends of the outermost stems, in full turns: tentacles, unopened fern leaves.</summary>
    public float TipCurl { get; set; }

    // Climbing plants. Height is the length of the strands, spread half the width of the patch.
    public VineForm Vine { get; set; }
    /// <summary>Of the trunk or pillar it wraps.</summary>
    public float VineRadius { get; set; } = 0.25f;

    // Water
    /// <summary>How far a plant bends downstream, towards +X.</summary>
    public float Current { get; set; }
    /// <summary>1: stone or shell, moves in no wind or current.</summary>
    public int Stiff { get; set; }
    /// <summary>Height of the rim around floating leaves, in multiples of their radius.</summary>
    public float PadRim { get; set; }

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
    /// <summary>1: all branches in one plane, across Z. A sea fan.</summary>
    public float Planar { get; set; }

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
    /// <summary>Width of the middle, as a share of the flower's.</summary>
    public float HeartSize { get; set; } = 0.28f;

    /// <summary>0 opens flat, 1 is a cup of two rows of petals.</summary>
    public float FlowerCup { get; set; }
    /// <summary>How many stems end in a flower or an ear. 0: all of them.</summary>
    public int BloomCount { get; set; }
    /// <summary>0 looks up, 1 to the side.</summary>
    public float FlowerTilt { get; set; }

    // Fruit: anything you would harvest, from berries to ears of wheat to carrots
    /// <summary>Width in metres. 0: no fruit.</summary>
    public float FruitSize { get; set; }
    /// <summary>In multiples of the width. Below 1 is flat, like a pumpkin.</summary>
    public float FruitLength { get; set; } = 1;
    /// <summary>On the whole plant, or on each stem for <see cref="FruitPlace.Stem"/>.</summary>
    public int FruitCount { get; set; } = 12;
    public FruitShape FruitShape { get; set; }
    public FruitPlace FruitPlace { get; set; }
    /// <summary>1 hangs down, 0 sticks out, -1 points up.</summary>
    public float FruitHang { get; set; } = 1;
    /// <summary>Length of the leaves at the stalk, in multiples of the fruit's width. Negative: they point away from the fruit.</summary>
    public float FruitCap { get; set; }
    /// <summary>Grooves from end to end.</summary>
    public float FruitRibs { get; set; }
    /// <summary>How much of a root is out of the soil.</summary>
    public float FruitShown { get; set; } = 0.35f;

    // Caps and pitchers. ClumpSize is their radius.
    /// <summary>In multiples of the radius.</summary>
    public float CupHeight { get; set; } = 0.6f;
    /// <summary>-1 rolls the rim in, 1 turns it up or out.</summary>
    public float RimCurl { get; set; }
    /// <summary>On the largest one; smaller ones get fewer.</summary>
    public int SpotCount { get; set; }
    /// <summary>Threads that hang from the rim of a cap.</summary>
    public int StrandCount { get; set; }
    /// <summary>In multiples of the radius.</summary>
    public float StrandLength { get; set; } = 0.6f;
    /// <summary>Around the mouth of a pitcher.</summary>
    public int ToothCount { get; set; }

    // Glow
    /// <summary>Strength of all light the plant gives off. 0: none. Above 1 only shows in engines with HDR.</summary>
    public float Glow { get; set; }
    // What glows, from 0 to 1.
    /// <summary>Tips of blades, leaves, fronds and strands, and the rim of caps and floating leaves.</summary>
    public float GlowTips { get; set; }
    /// <summary>The underside of caps, the inside of pitchers.</summary>
    public float GlowInside { get; set; }
    public float GlowSpots { get; set; }
    public float GlowFruit { get; set; }
    /// <summary>Only for <see cref="BarkKind.Veined"/>.</summary>
    public float GlowVeins { get; set; }
    /// <summary>The hearts of flowers, and a little of their petals.</summary>
    public float GlowFlowers { get; set; }

    // Style specific
    /// <summary>Voxel: finest allowed resolution, in blocks along the plant's longest side.</summary>
    public int VoxelDetail { get; set; } = 26;
    /// <summary>Toon: ink line thickness, as a share of the plant's height.</summary>
    public float OutlineWidth { get; set; } = 0.006f;

    // Colour
    public BarkKind Bark { get; set; }
    public string StemColor { get; set; } = "#6B4A32";
    /// <summary>Bark of the upper trunk and the branches. Empty: the same as <see cref="StemColor"/>.</summary>
    public string StemTopColor { get; set; } = "";
    public string FoliageColor { get; set; } = "#3F6B2A";
    public string FoliageTopColor { get; set; } = "#8DB548";
    public string FlowerColor { get; set; } = "#E8628C";
    public string HeartColor { get; set; } = "#E1AD2F";
    public string FruitColor { get; set; } = "#C22A1E";
    /// <summary>The far end. Empty: the same as <see cref="FruitColor"/>.</summary>
    public string FruitTipColor { get; set; } = "";
    public string GlowColor { get; set; } = "#3FE0D0";
    public float ColorVariation { get; set; } = 0.15f;

    /// <summary>Changes the style, and with it the budget and fruit size if the new style needs others.</summary>
    public PlantRecipe Restyle(PlantStyle style)
    {
        TriangleBudget = Math.Max((int)MathF.Round(TriangleBudget * StyleTraits.Detail(style) / StyleTraits.Detail(Style)), Mesher.MinimumBudget);
        // Fruit in crowns is drawn larger than life, or it would be lost among large leaves.
        if (FruitPlace == FruitPlace.Crown && FruitShape != FruitShape.Crystal) FruitSize *= StyleTraits.FruitScale(style) / StyleTraits.FruitScale(Style);
        Style = style;
        return this;
    }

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
