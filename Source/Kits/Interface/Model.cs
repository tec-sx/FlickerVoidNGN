using System.ComponentModel;

namespace Straylight.Kits.Interface;

/// <summary>A view model the kit's views bind to: it tells a property changed only when its value did, with arguments kept in static fields.</summary>
public abstract class Model : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Notify(PropertyChangedEventArgs changed)
    {
        PropertyChanged?.Invoke(this, changed);
    }

    protected void Set(ref string field, string value, PropertyChangedEventArgs changed)
    {
        if (string.Equals(field, value, System.StringComparison.Ordinal))
        {
            return;
        }

        field = value;
        Notify(changed);
    }

    protected void Set(ref bool field, bool value, PropertyChangedEventArgs changed)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        Notify(changed);
    }

    protected void Set(ref float field, float value, PropertyChangedEventArgs changed)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        Notify(changed);
    }
}
