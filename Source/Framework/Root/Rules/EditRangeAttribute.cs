using System;

namespace Straylight.Framework.Rules;

/// <summary>The least and the most a number of a definition may be, as its schema and the editor's field keep it.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class EditRangeAttribute : Attribute
{
    public EditRangeAttribute(double minimum, double maximum)
    {
        Minimum = minimum;
        Maximum = maximum;
    }

    public double Minimum { get; }

    public double Maximum { get; }
}
