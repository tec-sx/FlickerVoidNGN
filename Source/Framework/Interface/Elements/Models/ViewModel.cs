using System;

namespace Straylight.Framework.Elements.Models;

/// <summary>
/// What a view shows and what its buttons do. A view reads its properties by their names and again whenever the model says that it
/// changed; a model knows nothing of its views. A class that derives from it is partial: the build writes the other part.
/// </summary>
public abstract class ViewModel
{
    /// <summary>Counts the changes of all models, so an interface none of whose models changed knows it by one number.</summary>
    internal static int Changes;

    /// <summary>Counts this one's.</summary>
    internal int Version;

    /// <summary>What a view can read of it; the build writes this.</summary>
    public abstract ViewModelType ModelType { get; }

    /// <summary>Says that something a view may show is different now; any number of times a frame costs one reading.</summary>
    protected void Changed()
    {
        Version++;
        Changes++;
    }

    /// <summary>Sets a field and says so when that changes it.</summary>
    protected bool Set(ref string field, string value)
    {
        if (string.Equals(field, value, StringComparison.Ordinal))
        {
            return false;
        }

        field = value;
        Changed();
        return true;
    }

    protected bool Set(ref bool field, bool value)
    {
        if (field == value)
        {
            return false;
        }

        field = value;
        Changed();
        return true;
    }

    protected bool Set(ref int field, int value)
    {
        if (field == value)
        {
            return false;
        }

        field = value;
        Changed();
        return true;
    }

    protected bool Set(ref float field, float value)
    {
        if (field == value)
        {
            return false;
        }

        field = value;
        Changed();
        return true;
    }

    /// <summary>Sets a field to another object and says so when it is another.</summary>
    protected bool Set<T>(ref T field, T value)
        where T : class?
    {
        if (ReferenceEquals(field, value))
        {
            return false;
        }

        field = value;
        Changed();
        return true;
    }
}
