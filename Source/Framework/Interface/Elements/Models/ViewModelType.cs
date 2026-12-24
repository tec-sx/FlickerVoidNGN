namespace Straylight.Framework.Elements.Models;

/// <summary>
/// What a kind of view model lets a view read, set and run, by number instead of by name. The build writes one for every class that
/// derives from <see cref="ViewModel"/>, so nothing is looked up by reflection and a native build keeps no more than is used.
/// </summary>
public abstract class ViewModelType
{
    /// <summary>The class with its namespace, as a view's file names its model.</summary>
    public readonly string Name;

    public readonly ViewProperty[] Properties;

    protected ViewModelType(string name, ViewProperty[] properties)
    {
        Name = name;
        Properties = properties;
    }

    /// <summary>The number of the property or method of a name, or -1.</summary>
    public int Find(string name)
    {
        for (int i = 0; i < Properties.Length; i++)
        {
            if (Properties[i].Name == name)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Puts what a property of a model of this kind is into the value.</summary>
    public abstract void Read(ViewModel model, int property, ref ViewValue value);

    /// <summary>Gives a property that can be set the value.</summary>
    public abstract void Write(ViewModel model, int property, in ViewValue value);

    /// <summary>Runs a method; one that takes something is given the list's item whose element ran it.</summary>
    public abstract void Run(ViewModel model, int method, object? item);
}
