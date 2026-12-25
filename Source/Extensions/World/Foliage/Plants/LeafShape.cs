namespace Straylight.Extensions.Foliage.Plants;

/// <summary>A woody plant's leaves: painted clumps on cards, lit as the masses of the crown.</summary>
internal struct LeafShape
{
    public StrokeType Stroke;

    /// <summary>Cards on one plant at the finest level.</summary>
    public int Clumps;

    /// <summary>A card's side in metres, and the share it varies by.</summary>
    public float Size;
    public float SizeVary;

    /// <summary>The share along a twig below which it is bare.</summary>
    public float Start;

    /// <summary>How far a clump stands off its twig, in cards' sides.</summary>
    public float Spread;

    /// <summary>How many balls the crown is lit as; 0 lights it round the trunk.</summary>
    public int Masses;

    /// <summary>How dark the inside of a mass is.</summary>
    public float Shade;

    /// <summary>How far a card turns to the camera.</summary>
    public float Facing;

    /// <summary>The chance of the painted picture.</summary>
    public int PaintSeed;

    /// <summary>A picture painted by hand in place of the one made here; empty for none.</summary>
    public string Texture;

    /// <summary>The share of clumps that are blossom.</summary>
    public float Blossom;
}
