using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>
/// What to paint, in order, each over the ones before it: boxes and outlines, each in a group that gives it its place on the target,
/// how solid it is and the box it is cut off at. One draw paints it all. A group's place may change without the shapes being added
/// again, which is what a marker that moves or a page that slides does. Kept and filled again, it allocates nothing once grown.
/// </summary>
public sealed class PaintList
{
    /// <summary>What no clip, no fill entry is known by.</summary>
    public const int None = -1;

    /// <summary>Groups a list holds at most, as a shape names its own in 16 bits.</summary>
    public const int MostGroups = 1 << 16;

    private ShapeRecord[] _shapes = new ShapeRecord[256];
    private GroupRecord[] _groups = new GroupRecord[16];
    private ClipRecord[] _clips = new ClipRecord[4];
    private FillRecord[] _fills = new FillRecord[4];

    public int ShapeCount { get; private set; }

    public int GroupCount { get; private set; }

    public int ClipCount { get; private set; }

    public int FillCount { get; private set; }

    /// <summary>Goes up with every change, so what was drawn from the list tells whether it still holds.</summary>
    public int Version { get; private set; }

    internal ReadOnlySpan<ShapeRecord> Shapes
    {
        get
        {
            return new ReadOnlySpan<ShapeRecord>(_shapes, 0, ShapeCount);
        }
    }

    internal ReadOnlySpan<GroupRecord> Groups
    {
        get
        {
            return new ReadOnlySpan<GroupRecord>(_groups, 0, GroupCount);
        }
    }

    internal ReadOnlySpan<ClipRecord> Clips
    {
        get
        {
            return new ReadOnlySpan<ClipRecord>(_clips, 0, ClipCount);
        }
    }

    internal ReadOnlySpan<FillRecord> Fills
    {
        get
        {
            return new ReadOnlySpan<FillRecord>(_fills, 0, FillCount);
        }
    }

    public void Clear()
    {
        ShapeCount = 0;
        GroupCount = 0;
        ClipCount = 0;
        FillCount = 0;
        Version++;
    }

    /// <summary>
    /// Adds a group and returns its number: where its shapes' own units lie on the target in pixels, how solid they are from 0 to 1, the
    /// clip they are cut off at or <see cref="None"/>, and whether their boxes' edges are moved to whole pixels, which keeps lines
    /// sharp where nothing moves.
    /// </summary>
    public int AddGroup(in Matrix3x2 place, float opacity, int clip, bool isWhole)
    {
        if (GroupCount == MostGroups)
        {
            throw new InvalidOperationException("A paint list holds at most " + MostGroups + " groups.");
        }

        if (GroupCount == _groups.Length)
        {
            Array.Resize(ref _groups, _groups.Length * 2);
        }

        int group = GroupCount;
        GroupCount++;
        SetGroup(group, place, opacity, clip, isWhole);
        return group;
    }

    /// <summary>Gives a group's shapes another place, solidity or clip.</summary>
    public void SetGroup(int group, in Matrix3x2 place, float opacity, int clip, bool isWhole)
    {
        ref GroupRecord record = ref _groups[group];
        record.Place = place;
        record.Opacity = opacity;
        record.Clip = (uint)(clip + 1);
        if (isWhole && IsUpright(place))
        {
            record.Clip |= GroupRecord.WholeBit;
        }

        Version++;
    }

    /// <summary>
    /// Adds a box to cut shapes off at, inside another clip or <see cref="None"/>, and returns its number: its own units' place on the
    /// target, and where it lies in them.
    /// </summary>
    public int AddClip(in Matrix3x2 place, Vector2 position, Vector2 size, in PaintCorners corners, int inside)
    {
        if (ClipCount == _clips.Length)
        {
            Array.Resize(ref _clips, _clips.Length * 2);
        }

        int clip = ClipCount;
        ClipCount++;
        _clips[clip].Next = (uint)(inside + 1);
        SetClip(clip, place, position, size, corners);
        return clip;
    }

    /// <summary>Gives a clip another place, inside the same one as before.</summary>
    public void SetClip(int clip, in Matrix3x2 place, Vector2 position, Vector2 size, in PaintCorners corners)
    {
        float across = new Vector2(place.M11, place.M12).Length();
        float down = new Vector2(place.M21, place.M22).Length();
        Vector2 middle = position + (size * 0.5f);
        Matrix3x2 back;
        if (!Matrix3x2.Invert(place, out back))
        {
            back = default;
        }

        // Back to the box's units, to its middle, and to pixels along its sides.
        Matrix3x2 toMiddle = back * Matrix3x2.CreateTranslation(-middle);
        Matrix3x2 toPixels = toMiddle * Matrix3x2.CreateScale(across, down);
        ref ClipRecord record = ref _clips[clip];
        record.ToBox = toPixels;
        record.Half = size * new Vector2(across, down) * 0.5f;
        record.Corners = Pack(corners, MathF.Min(across, down));
        Version++;
    }

    /// <summary>Adds a gradient to fill boxes with and returns its number.</summary>
    public int AddGradient(in PaintGradient gradient)
    {
        ref FillRecord record = ref AddFill();
        record.Kind = FillRecord.Linear;
        if (gradient.IsRound)
        {
            record.Kind = FillRecord.Round;
        }

        record.Way = new Vector4(gradient.Start, gradient.End.X, gradient.End.Y);
        record.Color0 = gradient.Color0.Packed;
        record.Color1 = gradient.Color1.Packed;
        record.Color2 = gradient.Color2.Packed;
        record.Color3 = gradient.Color3.Packed;
        record.Stops = gradient.Stops;
        return FillCount - 1;
    }

    /// <summary>Adds a picture to fill boxes with and returns its number.</summary>
    public int AddPicture(in PaintPicture picture)
    {
        ref FillRecord record = ref AddFill();
        record.Kind = FillRecord.Picture;
        if (picture.Texture.Description.Format.IsSrgb())
        {
            record.Kind |= FillRecord.SrgbBit;
        }

        if (picture.IsPremultiplied)
        {
            record.Kind |= FillRecord.PremultipliedBit;
        }

        record.Texture = picture.Texture.BindlessIndex;
        record.Sampler = picture.Sampler.BindlessIndex;
        record.Way = new Vector4(picture.Start, picture.End.X, picture.End.Y);
        record.Color0 = picture.Tint.Packed;
        return FillCount - 1;
    }

    public void AddBox(int group, in PaintBox box)
    {
        ref ShapeRecord record = ref AddShape();
        record.Place = new Vector4(box.Position, box.Size.X, box.Size.Y);
        record.Kind = (uint)group << ShapeRecord.GroupShift;
        record.Fill = box.Fill.Packed;
        if (box.FillEntry >= 0)
        {
            record.Kind |= ShapeRecord.EntryBit;
            record.Fill = (uint)box.FillEntry;
        }

        record.Line = box.Line.Packed;
        record.Outline = 0;
        record.Corners = 0;
        if (!box.Corners.IsZero)
        {
            record.Corners = Pack(box.Corners, 1);
        }

        record.LineWidths = 0;
        if (!box.LineWidths.IsZero)
        {
            record.LineWidths = Pack(box.LineWidths);
        }
    }

    /// <summary>
    /// Adds an outline of the table the list is drawn with, its origin at a position and its units scaled, for a letter by the font's
    /// size. A position made whole lands on a pixel, across, down or both: a line of text is sharpest standing on one.
    /// </summary>
    public void AddOutline(int group, int outline, Vector2 position, Vector2 scale, PaintColor color, bool isWholeX, bool isWholeY)
    {
        if (outline < 0)
        {
            return;
        }

        ref ShapeRecord record = ref AddShape();
        record.Place = new Vector4(position, scale.X, scale.Y);
        uint kind = ((uint)group << ShapeRecord.GroupShift) | ShapeRecord.OutlineBit;
        if (isWholeX)
        {
            kind |= ShapeRecord.WholeXBit;
        }

        if (isWholeY)
        {
            kind |= ShapeRecord.WholeYBit;
        }

        record.Kind = kind;
        record.Fill = color.Packed;
        record.Line = 0;
        record.Outline = (uint)outline;
        record.Corners = 0;
        record.LineWidths = 0;
    }

    /// <summary>Whether a place neither turns nor slants, so boxes' edges run along the pixels.</summary>
    private static bool IsUpright(in Matrix3x2 place)
    {
        return place.M12 == 0 && place.M21 == 0;
    }

    private static ulong Pack(in PaintCorners corners, float scale)
    {
        return Pack(corners.TopLeft * scale, corners.TopRight * scale, corners.BottomRight * scale, corners.BottomLeft * scale);
    }

    private static ulong Pack(in PaintSides sides)
    {
        return Pack(sides.Left, sides.Top, sides.Right, sides.Bottom);
    }

    private static ulong Pack(float first, float second, float third, float fourth)
    {
        ulong a = BitConverter.HalfToUInt16Bits((Half)first);
        ulong b = BitConverter.HalfToUInt16Bits((Half)second);
        ulong c = BitConverter.HalfToUInt16Bits((Half)third);
        ulong d = BitConverter.HalfToUInt16Bits((Half)fourth);
        return a | (b << 16) | (c << 32) | (d << 48);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref ShapeRecord AddShape()
    {
        if (ShapeCount == _shapes.Length)
        {
            Array.Resize(ref _shapes, _shapes.Length * 2);
        }

        ref ShapeRecord record = ref _shapes[ShapeCount];
        ShapeCount++;
        Version++;
        return ref record;
    }

    private ref FillRecord AddFill()
    {
        if (FillCount == _fills.Length)
        {
            Array.Resize(ref _fills, _fills.Length * 2);
        }

        ref FillRecord record = ref _fills[FillCount];
        record = default;
        FillCount++;
        Version++;
        return ref record;
    }
}
