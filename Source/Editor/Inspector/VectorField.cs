using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Inspector;

/// <summary>Two to four numbers in a row, such as a position or a colour, written back as one array.</summary>
public sealed class VectorField : FieldItem
{
    public const int MostValues = 4;

    public readonly int Count;

    private readonly double[] _values;

    public VectorField(JsonObject owner, string key, SceneDocument document, double[] values)
        : base(owner, key, document)
    {
        _values = values;
        Count = values.Length;
    }

    public double X
    {
        get { return Get(0); }
        set { Set(0, value, nameof(X)); }
    }

    public double Y
    {
        get { return Get(1); }
        set { Set(1, value, nameof(Y)); }
    }

    public double Z
    {
        get { return Get(2); }
        set { Set(2, value, nameof(Z)); }
    }

    public double W
    {
        get { return Get(3); }
        set { Set(3, value, nameof(W)); }
    }

    public bool HasZ
    {
        get { return Count > 2; }
    }

    public bool HasW
    {
        get { return Count > 3; }
    }

    private double Get(int index)
    {
        if (index >= Count)
        {
            return 0;
        }

        return _values[index];
    }

    private void Set(int index, double value, string property)
    {
        if (index >= Count || _values[index] == value)
        {
            return;
        }

        _values[index] = value;
        JsonArray array = new JsonArray();
        for (int i = 0; i < Count; i++)
        {
            array.Add(JsonValue.Create(_values[i]));
        }

        Write(array);
        Raise(property);
    }
}
