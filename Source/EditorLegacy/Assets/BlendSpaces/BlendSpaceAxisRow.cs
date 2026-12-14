using FlickerVoid.EngineLegacy.Animation.BlendSpaces;

namespace FlickerVoid.EditorLegacy.Assets.BlendSpaces;

/// <summary>
/// A blend space's axis as the Dimensions card lists it: its letter, its parameter, what it measures and its range, the build's
/// (the file's widened to hold the examples); changing the parameter or an end of the range edits the file.
/// </summary>
public sealed class BlendSpaceAxisRow(BlendSpaceToolViewModel owner, int index, string name, BlendSpaceMeasure measure, float minimum, float maximum)
{
    private static readonly string[] Letters = ["X", "Y", "Z"];

    public int Index => index;

    /// <summary>The axis's letter: X, Y or Z.</summary>
    public string Label => Letters[Math.Min(index, Letters.Length - 1)];

    public BlendSpaceMeasure Measure => measure;

    /// <summary>The parameter setting the axis; setting it renames the axis.</summary>
    public string Name
    {
        get => name;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && value != name)
            {
                owner.SetAxisName(index, value.Trim());
            }
        }
    }

    public float Minimum
    {
        get => minimum;
        set => owner.SetAxisBound(index, "minimum", value);
    }

    public float Maximum
    {
        get => maximum;
        set => owner.SetAxisBound(index, "maximum", value);
    }

    /// <summary>The examples list's column heading: the unit, or the letter for an axis without one.</summary>
    public string Heading => Unit.Length > 0 ? Unit : Label;

    /// <summary>The unit of the axis's values: "m/s" for speed, "°" for direction, "°/s" for turn, none otherwise.</summary>
    public string Unit => Measure switch
    {
        BlendSpaceMeasure.Speed => "m/s",
        BlendSpaceMeasure.Direction => "°",
        BlendSpaceMeasure.Turn => "°/s",
        _ => "",
    };
}
