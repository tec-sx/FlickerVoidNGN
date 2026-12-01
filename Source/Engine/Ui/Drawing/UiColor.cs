using System.Globalization;
using System.Runtime.InteropServices;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>A display (sRGB) colour with straight alpha, packed red first as the interface's shader reads it.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiColor(byte R, byte G, byte B, byte A = 255)
{
    public static UiColor Transparent { get; } = new(0, 0, 0, 0);

    public static UiColor White { get; } = new(255, 255, 255);

    public static UiColor Black { get; } = new(0, 0, 0);

    /// <summary>Reads <c>#RRGGBB</c> or <c>#AARRGGBB</c>, as XAML writes colours.</summary>
    public static UiColor Parse(string text)
    {
        string digits = text.TrimStart('#');
        uint value = uint.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (digits.Length == 6)
        {
            value |= 0xFF000000;
        }
        else if (digits.Length != 8)
        {
            throw new FormatException($"'{text}' is not #RRGGBB or #AARRGGBB.");
        }

        return new UiColor((byte)(value >> 16), (byte)(value >> 8), (byte)value, (byte)(value >> 24));
    }

    /// <summary>The colour with its alpha multiplied by an opacity, as a brush's opacity does.</summary>
    public UiColor WithOpacity(float opacity)
    {
        float alpha = Math.Clamp(A * opacity, 0, 255);
        return this with { A = (byte)MathF.Round(alpha) };
    }
}
