using System.Numerics;

namespace Straylight.Editor.Core.Inspector;

/// <summary>Edits the original linear RGB channels, with a separate 8-bit sRGB projection for the picker.</summary>
public sealed class ColorFieldViewModel : FieldViewModel
{
    private Vector3 _linear;
    private Vector3 _color;

    public ColorFieldViewModel(IEditableValue property)
        : base(property)
    {
    }

    public double R
    {
        get { return _linear.X; }
        set { Edit((float)value, _linear.Y, _linear.Z); }
    }

    public double G
    {
        get { return _linear.Y; }
        set { Edit(_linear.X, (float)value, _linear.Z); }
    }

    public double B
    {
        get { return _linear.Z; }
        set { Edit(_linear.X, _linear.Y, (float)value); }
    }

    public Vector3 Color
    {
        get { return _color; }
        set
        {
            float red = Pick(value.X, _color.X, _linear.X);
            float green = Pick(value.Y, _color.Y, _linear.Y);
            float blue = Pick(value.Z, _color.Z, _linear.Z);
            Edit(red, green, blue);
        }
    }

    protected override void Show(object? value)
    {
        Vector3 linear = (Vector3)value!;
        Display(linear);
    }

    private void Edit(float red, float green, float blue)
    {
        Vector3 linear = new Vector3(red, green, blue);
        if (IsReadOnly || linear == _linear || !float.IsFinite(red) || !float.IsFinite(green) || !float.IsFinite(blue))
        {
            return;
        }

        Display(linear);
        Write(linear);
    }

    /// <summary>A linear colour as a screen shows it.</summary>
    public static Vector3 ToSrgb(Vector3 linear)
    {
        float red = ToSrgbByte(linear.X) / 255f;
        float green = ToSrgbByte(linear.Y) / 255f;
        float blue = ToSrgbByte(linear.Z) / 255f;
        return new Vector3(red, green, blue);
    }

    private void Display(Vector3 linear)
    {
        Vector3 previous = _linear;
        _linear = linear;
        Vector3 color = ToSrgb(linear);
        SetProperty(ref _color, color, nameof(Color));
        if (previous.X != linear.X)
        {
            OnPropertyChanged(nameof(R));
        }

        if (previous.Y != linear.Y)
        {
            OnPropertyChanged(nameof(G));
        }

        if (previous.Z != linear.Z)
        {
            OnPropertyChanged(nameof(B));
        }
    }

    private static float Pick(float channel, float shown, float original)
    {
        byte picked = ToByte(channel);
        if (picked == ToByte(shown))
        {
            return original;
        }

        return ToLinear(picked);
    }

    private static byte ToByte(float channel)
    {
        float clamped = Math.Clamp(channel, 0, 1);
        float scaled = MathF.Round(clamped * 255);
        return (byte)scaled;
    }

    private static byte ToSrgbByte(float linear)
    {
        float clamped = Math.Clamp(linear, 0, 1);
        float srgb;
        if (clamped <= 0.0031308f)
        {
            srgb = clamped * 12.92f;
        }
        else
        {
            srgb = (1.055f * MathF.Pow(clamped, 1 / 2.4f)) - 0.055f;
        }

        float scaled = MathF.Round(srgb * 255);
        return (byte)scaled;
    }

    private static float ToLinear(byte value)
    {
        float srgb = value / 255f;
        if (srgb <= 0.04045f)
        {
            return srgb / 12.92f;
        }

        return MathF.Pow((srgb + 0.055f) / 1.055f, 2.4f);
    }
}
