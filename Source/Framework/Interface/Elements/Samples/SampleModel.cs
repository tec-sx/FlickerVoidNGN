using Straylight.Framework.Elements.Models;

namespace Straylight.Framework.Elements.Samples;

/// <summary>A model that is nothing but values, for a view shown without the game: from a sample's file, or made up from what the view reads.</summary>
public sealed class SampleModel : ViewModel
{
    /// <summary>What it says of each property of its type.</summary>
    internal readonly ViewValue[] Values;

    private readonly ViewModelType _type;

    internal SampleModel(SampleType type)
    {
        _type = type;
        Values = new ViewValue[type.Properties.Length];
    }

    public override ViewModelType ModelType
    {
        get
        {
            return _type;
        }
    }

    /// <summary>What it says a property is.</summary>
    public ViewValue Get(int property)
    {
        return Values[property];
    }

    public void Set(int property, in ViewValue value)
    {
        Values[property] = value;
        Changed();
    }
}
