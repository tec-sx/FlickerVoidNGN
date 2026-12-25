using System.Numerics;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A <see cref="Vector3"/> property, such as a position or a size, edited as X, Y and Z.</summary>
public sealed class VectorFieldViewModel : FieldViewModel
{
    private Vector3 _current;
    private Vector3 _ratio;

    public VectorFieldViewModel(IEditableValue property) : base(property)
    {
        JsonFieldValue? field = property as JsonFieldValue;
        if (field is not null && field.IsTransform)
        {
            if (field.Key == "scale" && !IsReadOnly)
            {
                HasLink = true;
                LinkName = "Preserve scale proportions";
            }
            else if (field.Key == "position")
            {
                Unit = "m";
            }
        }
    }

    public double X
    {
        get { return ToShown(_current.X); }
        set { SetAxis(0, value); }
    }

    public double Y
    {
        get { return ToShown(_current.Y); }
        set { SetAxis(1, value); }
    }

    public double Z
    {
        get { return ToShown(_current.Z); }
        set { SetAxis(2, value); }
    }

    protected override void Show(object? value)
    {
        Vector3 vector = (Vector3)value!;
        if (_current != vector)
        {
            _ratio = vector;
            Display(vector);
        }
    }

    private void SetAxis(int axis, double value)
    {
        float amount = (float)value;
        if (IsReadOnly || !float.IsFinite(amount) || amount == _current[axis])
        {
            return;
        }

        Vector3 next = _current;
        if (IsLinked && _ratio[axis] != 0)
        {
            // Keep the starting proportions even when the pointer passes through zero.
            double factor = value / _ratio[axis];
            for (int index = 0; index < 3; index++)
            {
                double scaled = _ratio[index] * factor;
                next[index] = (float)Math.Clamp(scaled, -float.MaxValue, float.MaxValue);
            }
        }
        else if (IsLinked && _ratio == Vector3.Zero)
        {
            _ratio = Vector3.One;
            next = new Vector3(amount);
        }
        else
        {
            next[axis] = amount;
            _ratio = next;
        }

        Display(next);
        Write(next);
    }

    private void Display(Vector3 vector)
    {
        _current = vector;
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
        OnPropertyChanged(nameof(Z));
    }
}
