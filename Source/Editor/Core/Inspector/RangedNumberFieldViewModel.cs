namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// A number with both limits, which the view drags across them in about two hundred steps, a whole one by ones at most, as well as
/// taking typed values.
/// </summary>
public sealed class RangedNumberFieldViewModel(IEditableValue property) : NumberFieldViewModel(property)
{
    private const double DragSteps = 200;

    public double Lowest => Minimum!.Value;

    public double Highest => Maximum!.Value;

    public double DragStep
    {
        get
        {
            double step = (Highest - Lowest) / DragSteps;
            return Property.Type == typeof(int) ? Math.Min(step, 1) : step;
        }
    }
}
