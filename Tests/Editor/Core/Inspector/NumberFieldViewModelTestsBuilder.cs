using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>
/// The field the inspector makes for one number of a row held in memory, whose kind keeps density at 0 or more, edge softness within 0
/// to 1, and an order and a count whole.
/// </summary>
internal sealed class NumberFieldViewModelTestsBuilder
{
    private readonly RangedRoot _root;

    public NumberFieldViewModelTestsBuilder()
    {
        _root = new RangedRoot("{ \"density\": 0.5, \"edgeSoftness\": 0.3, \"color\": 2, \"order\": 3, \"sides\": 4 }");
        _root.WithRange("density", 0, double.PositiveInfinity).WithRange("edgeSoftness", 0, 1);
        _root.WithRange("order", -1000, 1000).WithWhole("order");
        _root.WithRange("sides", 3, 23).WithWhole("sides");
    }

    public FieldViewModel Build(string key)
    {
        JsonFieldValue value = new JsonFieldValue(_root, "fog", new string[] { key }, null);
        FieldViewModel field = FieldFactory.Create(value);
        field.Refresh();
        return field;
    }

    public double Held(string key)
    {
        return _root.Read()![key]!.GetValue<double>();
    }

    public string HeldJson(string key)
    {
        return _root.Read()![key]!.ToJsonString();
    }
}
