using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>Edits one value, such as a property of a component; the inspector's view picks the control by the field's type.</summary>
public abstract class FieldViewModel(IEditableValue property) : ObservableObject
{
    private bool _refreshing;

    public string Label => Property.Label;

    public bool IsReadOnly => !Property.CanWrite;

    public string? Unit { get; set; }

    public bool HasLink { get; protected set; }

    public string? LinkName { get; protected set; }

    private bool _linked;

    public bool IsLinked
    {
        get { return _linked; }
        set
        {
            if (HasLink)
            {
                SetProperty(ref _linked, value);
            }
        }
    }

    /// <summary>Whether the field holds fields of its own, shown under its label rather than beside it.</summary>
    public virtual bool IsNested => false;

    protected IEditableValue Property { get; } = property;

    /// <summary>Shows the property's value in the world, without writing it back.</summary>
    public void Refresh()
    {
        _refreshing = true;
        try
        {
            object? value = Property.Get();
            Show(value);
        }
        finally
        {
            _refreshing = false;
        }
    }

    protected abstract void Show(object? value);

    /// <summary>The float as written, 1.6 rather than the 1.600000023841858 a plain conversion to double shows.</summary>
    protected static double ToShown(float value)
    {
        if (!float.IsFinite(value) || MathF.Abs(value) >= (float)decimal.MaxValue)
        {
            return value;
        }

        decimal rounded = (decimal)value;
        return (double)rounded;
    }

    /// <summary>Writes a value the user entered; does nothing while the field is showing the world's value.</summary>
    protected void Write(object? value)
    {
        if (_refreshing || IsReadOnly)
        {
            return;
        }

        Property.Set(value);
    }
}
