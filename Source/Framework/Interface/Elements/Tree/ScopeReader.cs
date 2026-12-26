using System.Globalization;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What the parts that read a scope mean for one kind of model: its properties' numbers, and what they are compared with.</summary>
internal sealed class ScopeReader
{
    public const int Missing = -1;

    public readonly ViewModelType Type;

    /// <summary>For each part the property's number, or <see cref="Missing"/>.</summary>
    public readonly int[] Properties;

    /// <summary>For each part the number that what it is compared with stands for.</summary>
    public readonly double[] Compared;

    public ScopeReader(ViewModelType type, PlanScope scope)
    {
        Type = type;
        Properties = new int[scope.Parts.Count];
        Compared = new double[scope.Parts.Count];
        for (int i = 0; i < Properties.Length; i++)
        {
            PlanPart part = scope.Parts[i];
            Properties[i] = Missing;
            if (part.Property == null)
            {
                continue;
            }

            int property = type.Find(part.Property);
            Properties[i] = property;
            if (property == Missing || part.Compared == null)
            {
                continue;
            }

            Compared[i] = FindNumber(type.Properties[property], part.Compared);
        }
    }

    // An enum's name is its number; one that is no name of it is none's.
    private static double FindNumber(in ViewProperty property, string compared)
    {
        if (property.Type == ViewValueType.Choice)
        {
            for (int i = 0; i < property.Choices.Length; i++)
            {
                if (property.Choices[i] == compared)
                {
                    return property.Numbers[i];
                }
            }

            return double.NaN;
        }

        if (property.Type == ViewValueType.Switch)
        {
            if (compared == "true")
            {
                return 1;
            }

            return 0;
        }

        double number;
        if (double.TryParse(compared, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
        {
            return number;
        }

        return double.NaN;
    }
}
