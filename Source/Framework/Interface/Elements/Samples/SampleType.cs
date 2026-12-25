using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Straylight.Framework.Elements.Models;

namespace Straylight.Framework.Elements.Samples;

/// <summary>What the models of one sample let a view read: every name the view asks for, whichever model it asks.</summary>
internal sealed class SampleType : ViewModelType
{
    private readonly SampleReader _reader;

    public SampleType(string name, List<string> names, SampleReader reader)
        : base(name, CreateProperties(names))
    {
        _reader = reader;
    }

    public override void Read(ViewModel model, int property, ref ViewValue value)
    {
        value = Unsafe.As<SampleModel>(model).Values[property];
    }

    /// <summary>Keeps what a control sets, a switch as a switch.</summary>
    public override void Write(ViewModel model, int property, in ViewValue value)
    {
        SampleModel sample = Unsafe.As<SampleModel>(model);
        ViewValue written = value;
        if (sample.Values[property].Type == ViewValueType.Switch)
        {
            written.Set(value.IsGiven);
        }

        sample.Set(property, written);
    }

    /// <summary>Does nothing but tell that it was asked to.</summary>
    public override void Run(ViewModel model, int method, object? item)
    {
        _reader.Ran = Properties[method].Name;
        _reader.Runs++;
    }

    private static ViewProperty[] CreateProperties(List<string> names)
    {
        ViewProperty[] properties = new ViewProperty[names.Count];
        for (int i = 0; i < properties.Length; i++)
        {
            properties[i] = new ViewProperty(names[i], ViewValueType.Object, true);
        }

        return properties;
    }
}
