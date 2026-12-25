using System.Numerics;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Inspector;

/// <summary>Two numbers written together, such as a width and a height or a least and a most, each kept within the range their kind names.</summary>
public sealed class PairFieldViewModel : FieldViewModel
{
    private Vector2 _current;

    public PairFieldViewModel(IEditableValue property) : base(property)
    {
        Lowest = double.NegativeInfinity;
        Highest = double.PositiveInfinity;
        EditRangeAttribute? range = property.GetAttribute<EditRangeAttribute>();
        if (range is not null)
        {
            Lowest = range.Minimum;
            Highest = range.Maximum;
        }
    }

    /// <summary>The least each may be, minus infinity where nothing holds them.</summary>
    public double Lowest { get; }

    /// <summary>The most each may be, infinity where nothing holds them.</summary>
    public double Highest { get; }

    public double First
    {
        get { return ToShown(_current.X); }
        set { SetNumber(0, value); }
    }

    public double Second
    {
        get { return ToShown(_current.Y); }
        set { SetNumber(1, value); }
    }

    protected override void Show(object? value)
    {
        Vector2 pair = (Vector2)value!;
        if (_current != pair)
        {
            Display(pair);
        }
    }

    private void SetNumber(int index, double value)
    {
        double held = Math.Clamp(value, Lowest, Highest);
        float number = (float)held;
        if (IsReadOnly || !float.IsFinite(number) || number == _current[index])
        {
            return;
        }

        Vector2 next = _current;
        next[index] = number;
        Display(next);
        Write(next);
    }

    private void Display(Vector2 pair)
    {
        _current = pair;
        OnPropertyChanged(nameof(First));
        OnPropertyChanged(nameof(Second));
    }
}
