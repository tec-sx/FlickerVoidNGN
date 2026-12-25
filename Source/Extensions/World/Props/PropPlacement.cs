using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props;

/// <summary>What one placed prop says beside its file: the row <c>prop</c> of a scene.</summary>
public struct PropPlacement
{
    /// <summary>One of the file's variants; empty for its plain looks.</summary>
    public string Variant;

    /// <summary>0 new to 1; from a half on it shows the worn twins of its looks.</summary>
    public float Wear;

    /// <summary>Null takes the file's.</summary>
    public PropBodyType? Body;
    public bool? On;

    /// <summary>It lies in its pieces from the start.</summary>
    public bool IsBroken;

    /// <summary>What happens once when it breaks, and its JSON for writing it back.</summary>
    public EffectList Broke;
    public string? BrokeJson;

    public static PropPlacement Default()
    {
        PropPlacement placement = new PropPlacement();
        placement.Variant = string.Empty;
        placement.Broke = EffectList.Empty;
        return placement;
    }
}
