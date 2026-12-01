using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>
/// One shape of the interface as the shader reads it (96 bytes): a rectangle in the space of its placement, what it draws there and
/// with which colours, shape values and texture. Made by the factory methods, which say what each kind takes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UiQuad : IEquatable<UiQuad>
{
    /// <summary>The bytes of one quad in the shader's buffer.</summary>
    public const int Size = 96;

    private const uint TiledFlag = 0x100;
    private const uint MaskFlag = 0x200;
    private const uint SrgbTextureFlag = 0x400;

    private readonly UiRect _rect;
    private readonly Vector4 _shape0;
    private readonly Vector4 _shape1;
    private readonly Vector4 _uv;
    private readonly UiColor _fill;
    private readonly UiColor _stroke;
    private readonly uint _texture;
    private readonly int _placement;
    private readonly uint _kind;
    private readonly float _strokeWidth;
    private readonly uint _padding0;
    private readonly uint _padding1;

    private UiQuad(UiRect rect, uint kind, int placement, UiColor fill, UiColor stroke = default, float strokeWidth = 0, Vector4 shape0 = default, Vector4 shape1 = default, uint texture = 0, Vector4 uv = default)
    {
        _rect = rect;
        _kind = kind;
        _placement = placement;
        _fill = fill;
        _stroke = stroke;
        _strokeWidth = strokeWidth;
        _shape0 = shape0;
        _shape1 = shape1;
        _texture = texture;
        _uv = uv;
        _padding0 = 0;
        _padding1 = 0;
    }

    public UiQuadKind Kind => (UiQuadKind)(_kind & 255);

    public UiRect Rect => _rect;

    /// <summary>The index of the placement in its draw list.</summary>
    public int Placement => _placement;

    /// <summary>
    /// A box filled, outlined inside its edge or both, its corners round, cut or square. An outlined box is the shape a pen of that
    /// width draws along a path half its width inside the edge, as Avalonia draws a border: a round corner's radius is the edge's,
    /// and a cut corner is cut that far along the path.
    /// </summary>
    public static UiQuad Box(UiRect rect, UiColor fill, int placement = 0, UiCorners corners = default, UiColor stroke = default, float strokeWidth = 0)
    {
        // A cut along the path reaches further along the edge: the edge's diagonal stands half the pen's width out from the path's.
        float widen = strokeWidth * (1 - MathF.Sqrt(0.5f));
        Vector4 shape = new(Widen(corners.TopLeft, widen), Widen(corners.TopRight, widen), Widen(corners.BottomRight, widen), Widen(corners.BottomLeft, widen));
        return new UiQuad(rect, (uint)UiQuadKind.Box, placement, fill, stroke, strokeWidth, shape);
    }

    private static float Widen(float corner, float widen) => corner < 0 ? corner - widen : corner;

    /// <summary>The ellipse inside a rectangle, filled, outlined inside its edge or both.</summary>
    public static UiQuad Ellipse(UiRect rect, UiColor fill, int placement = 0, UiColor stroke = default, float strokeWidth = 0)
    {
        return new UiQuad(rect, (uint)UiQuadKind.Ellipse, placement, fill, stroke, strokeWidth);
    }

    /// <summary>A polygon of three or four points, such as a diamond or an arrow, filled, outlined inside its edge or both.</summary>
    public static UiQuad Polygon(ReadOnlySpan<Vector2> points, UiColor fill, int placement = 0, UiColor stroke = default, float strokeWidth = 0)
    {
        if (points.Length is < 3 or > 4)
        {
            throw new ArgumentException("A polygon has three or four points.", nameof(points));
        }

        Vector2 last = points[^1];
        Vector4 first = new(points[0].X, points[0].Y, points[1].X, points[1].Y);
        Vector2 third = points[2];
        Vector4 second = new(third.X, third.Y, last.X, last.Y);
        UiRect rect = UiRect.Around(points);
        uint kind = (uint)UiQuadKind.Polygon | ((uint)points.Length << 16);
        return new UiQuad(rect, kind, placement, fill, stroke, strokeWidth, first, second);
    }

    /// <summary>A straight line with square ends, as a pen with square caps draws it.</summary>
    public static UiQuad Line(Vector2 from, Vector2 to, float thickness, UiColor color, int placement = 0)
    {
        ReadOnlySpan<Vector2> ends = [from, to];
        UiRect rect = UiRect.Around(ends).Inflate(thickness * 0.5f);
        Vector4 shape = new(from.X, from.Y, to.X, to.Y);
        return new UiQuad(rect, (uint)UiQuadKind.Line, placement, color, default, thickness, shape);
    }

    /// <summary>A glyph: the coverage of a rectangle of a one-channel atlas texture, in a colour.</summary>
    public static UiQuad Glyph(UiRect rect, uint atlas, Vector4 uv, UiColor color, int placement = 0)
    {
        return new UiQuad(rect, (uint)UiQuadKind.Glyph, placement, color, texture: atlas, uv: uv);
    }

    /// <summary>
    /// A rectangle of a texture (from <paramref name="uv"/>'s first corner to its second) stretched over a rectangle and multiplied by
    /// a tint; coordinates past 0 to 1 tile it when <paramref name="tiled"/>. Texels of an sRGB texture are read back to display values.
    /// </summary>
    public static UiQuad Image(UiRect rect, uint texture, Vector4 uv, UiColor tint, int placement = 0, bool tiled = false, bool srgbTexture = false)
    {
        uint kind = (uint)UiQuadKind.Image;
        if (tiled)
        {
            kind |= TiledFlag;
        }

        if (srgbTexture)
        {
            kind |= SrgbTextureFlag;
        }

        return new UiQuad(rect, kind, placement, tint, texture: texture, uv: uv);
    }

    /// <summary>A colour shown where a texture is opaque, as an opacity mask over a filled rectangle.</summary>
    public static UiQuad Mask(UiRect rect, uint texture, Vector4 uv, UiColor color, int placement = 0, bool tiled = false)
    {
        uint kind = (uint)UiQuadKind.Image | MaskFlag;
        if (tiled)
        {
            kind |= TiledFlag;
        }

        return new UiQuad(rect, kind, placement, color, texture: texture, uv: uv);
    }

    /// <summary>The whole of a texture, from its top left to its bottom right.</summary>
    public static Vector4 WholeTexture { get; } = new(0, 0, 1, 1);

    public bool Equals(UiQuad other)
    {
        ReadOnlySpan<UiQuad> self = new(in this);
        ReadOnlySpan<UiQuad> that = new(in other);
        ReadOnlySpan<byte> left = MemoryMarshal.AsBytes(self);
        ReadOnlySpan<byte> right = MemoryMarshal.AsBytes(that);
        return left.SequenceEqual(right);
    }

    public override bool Equals(object? obj) => obj is UiQuad other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_rect, _kind, _placement, _fill, _texture);

    public static bool operator ==(UiQuad left, UiQuad right) => left.Equals(right);

    public static bool operator !=(UiQuad left, UiQuad right) => !left.Equals(right);
}
