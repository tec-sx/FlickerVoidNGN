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

    /// <summary>The clips a list holds at most.</summary>
    public const int MostClips = (1 << GroupRecord.WarpShift) - 1;

    private const float Radians = MathF.PI / 180;

    // Half the size of a box no target reaches past.
    private const float Everywhere = 1e6f;

    // A ripple's waves, by how far it runs.
    private const float WavesOfReach = 5;

    private ShapeRecord[] _shapes = new ShapeRecord[256];
    private GroupRecord[] _groups = new GroupRecord[16];
    private ClipRecord[] _clips = new ClipRecord[4];
    private FillRecord[] _fills = new FillRecord[4];
    private WarpRecord[] _warps = new WarpRecord[2];

    public int ShapeCount { get; private set; }

    public int GroupCount { get; private set; }

    public int ClipCount { get; private set; }

    public int FillCount { get; private set; }

    public int WarpCount { get; private set; }

    /// <summary>The seconds gone by, for what moves by itself: glitches and ripples.</summary>
    public float Seconds { get; set; }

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

    internal ReadOnlySpan<WarpRecord> Warps
    {
        get
        {
            return new ReadOnlySpan<WarpRecord>(_warps, 0, WarpCount);
        }
    }

    public void Clear()
    {
        ShapeCount = 0;
        GroupCount = 0;
        ClipCount = 0;
        FillCount = 0;
        WarpCount = 0;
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
        _groups[group] = default;
        SetGroup(group, place, opacity, clip, isWhole);
        return group;
    }

    /// <summary>Gives a group's shapes another place, solidity or clip.</summary>
    public void SetGroup(int group, in Matrix3x2 place, float opacity, int clip, bool isWhole)
    {
        ref GroupRecord record = ref _groups[group];
        record.Place = place;
        record.Opacity = opacity;
        record.Clip = (record.Clip & GroupRecord.WarpBits) | (uint)(clip + 1);
        if (isWhole && IsUpright(place))
        {
            record.Clip |= GroupRecord.WholeBit;
        }

        Version++;
    }

    /// <summary>Has a glitch or a ripple, or <see cref="None"/>, move the pixels of a group's shapes.</summary>
    public void SetWarp(int group, int warp)
    {
        ref GroupRecord record = ref _groups[group];
        record.Clip = (record.Clip & ~GroupRecord.WarpBits) | ((uint)(warp + 1) << GroupRecord.WarpShift);
        Version++;
    }

    /// <summary>
    /// Adds a glitch, counting its slices from a point of units whose place on the target is given, and returns its number. The clip
    /// around it, or <see cref="None"/>, stays where it is; the warp around it, or <see cref="None"/>, moves what is in this one too.
    /// </summary>
    public int AddGlitch(in Matrix3x2 place, Vector2 position, in PaintGlitch glitch, int clip, int around)
    {
        int warp = AddWarp(clip, around);
        SetGlitch(warp, place, position, glitch);
        return warp;
    }

    /// <summary>Gives a glitch another place, or has it do more or less.</summary>
    public void SetGlitch(int warp, in Matrix3x2 place, Vector2 position, in PaintGlitch glitch)
    {
        float scale = GetScale(place);
        ref WarpRecord record = ref _warps[warp];
        record.Middle = Vector2.Transform(position, place);
        record.Push = glitch.Slip * scale;
        record.Split = glitch.Split * scale;
        record.Length = MathF.Max(glitch.Slice * scale, 1);
        SetRoom(ref record, record.Push + record.Split);
    }

    /// <summary>Adds a ripple among units whose place on the target is given, inside a clip and a warp as a glitch is, and returns its number.</summary>
    public int AddRipple(in Matrix3x2 place, in PaintRipple ripple, int clip, int around)
    {
        int warp = AddWarp(clip, around);
        SetRipple(warp, place, ripple);
        return warp;
    }

    /// <summary>Gives a ripple another place.</summary>
    public void SetRipple(int warp, in Matrix3x2 place, in PaintRipple ripple)
    {
        float scale = GetScale(place);
        ref WarpRecord record = ref _warps[warp];
        record.Middle = Vector2.Transform(ripple.Middle, place);
        record.Push = ripple.Push * scale;
        record.Reach = ripple.Reach * scale;
        record.Length = MathF.Max(record.Reach / WavesOfReach, 1);
        record.Start = ripple.Start;
        record.Speed = record.Reach / MathF.Max(ripple.Seconds, 0.001f);
        record.Color = ripple.Color.Packed;
        SetRoom(ref record, record.Push);
    }

    /// <summary>
    /// Adds a box to cut shapes off at, inside another clip or <see cref="None"/>, and returns its number: its own units' place on the
    /// target, where it lies in them, and whether its edges are moved to whole pixels as those of a group's boxes are.
    /// </summary>
    public int AddClip(in Matrix3x2 place, Vector2 position, Vector2 size, in PaintCorners corners, int inside, bool isWhole)
    {
        if (ClipCount == MostClips)
        {
            throw new InvalidOperationException("A paint list holds at most " + MostClips + " clips.");
        }

        if (ClipCount == _clips.Length)
        {
            Array.Resize(ref _clips, _clips.Length * 2);
        }

        int clip = ClipCount;
        ClipCount++;
        _clips[clip] = default;
        _clips[clip].Next = (uint)(inside + 1);
        SetClip(clip, place, position, size, corners, isWhole);
        return clip;
    }

    /// <summary>Gives a clip another place, inside the same one as before.</summary>
    public void SetClip(int clip, in Matrix3x2 place, Vector2 position, Vector2 size, in PaintCorners corners, bool isWhole)
    {
        Vector2 scale = PlaceClip(clip, place, position, size);
        ref ClipRecord record = ref _clips[clip];
        record.Half = size * scale * 0.5f;
        if (isWhole && IsUpright(place))
        {
            Vector2 start = Vector2.Transform(position, place);
            Vector2 end = Vector2.Transform(position + size, place);
            Vector2 least = Vector2.Round(start);
            Vector2 most = Vector2.Round(end);
            record.ToBox = Matrix3x2.CreateTranslation((least + most) * -0.5f);
            record.Half = (most - least) * 0.5f;
        }

        record.Corners = Pack(corners, MathF.Min(scale.X, scale.Y));
        record.Cuts = 0;
        Version++;
    }

    /// <summary>
    /// Adds a clip that keeps what a cut leaves of a box, and what lies past its sides, inside another clip or <see cref="None"/>, and
    /// returns its number.
    /// </summary>
    public int AddCut(in Matrix3x2 place, Vector2 position, Vector2 size, in PaintCut cut, int inside)
    {
        int clip = AddClip(place, position, size, default, inside, false);
        SetCut(clip, place, position, size, cut);
        return clip;
    }

    /// <summary>Gives a cut another place, or has it leave more or less.</summary>
    public void SetCut(int clip, in Matrix3x2 place, Vector2 position, Vector2 size, in PaintCut cut)
    {
        Vector2 scale = PlaceClip(clip, place, position, size);
        ref ClipRecord record = ref _clips[clip];
        record.Half = new Vector2(Everywhere);
        record.Corners = 0;
        record.Cuts = 0;
        Vector2 half = size * scale * 0.5f;
        float swept = cut.SweepTo - cut.SweepFrom;
        if (swept <= 0 || cut.Reveal <= 0)
        {
            record.Cuts = ClipRecord.NothingBit;
        }

        if (swept < PaintCut.WholeTurn)
        {
            record.Cuts |= ClipRecord.SweepBit;
            if (swept > PaintCut.WholeTurn / 2)
            {
                record.Cuts |= ClipRecord.WideBit;
            }

            Vector2 from = FindWay(cut.SweepFrom);
            Vector2 to = FindWay(cut.SweepTo);
            record.Sweep = new Vector4(from, -to.X, -to.Y);
        }

        if (cut.Segments > 1)
        {
            SetSegments(ref record, cut, half, MathF.Min(scale.X, scale.Y));
        }

        if (cut.Reveal < 1)
        {
            Vector2 way = FindWay(cut.RevealTurn);
            float reach = (MathF.Abs(way.X) * half.X) + (MathF.Abs(way.Y) * half.Y);
            record.Cuts |= ClipRecord.RevealBit;
            record.Reveal = new Vector3(way, reach * ((cut.Reveal * 2) - 1));
        }

        Version++;
    }

    /// <summary>How many pixels a warp and those around it move a pixel at most.</summary>
    public float GetWarpRoom(int warp)
    {
        return _warps[warp].Room;
    }

    private int AddWarp(int clip, int around)
    {
        if (WarpCount == _warps.Length)
        {
            Array.Resize(ref _warps, _warps.Length * 2);
        }

        int warp = WarpCount;
        WarpCount++;
        ref WarpRecord record = ref _warps[warp];
        record = default;
        record.Next = (uint)(around + 1);
        record.Clip = (uint)(clip + 1);
        if (around != None)
        {
            record.Clip = _warps[around].Clip;
        }

        return warp;
    }

    // Those around lie before it, so theirs is known.
    private void SetRoom(ref WarpRecord record, float room)
    {
        record.Room = room;
        if (record.Next != 0)
        {
            record.Room += _warps[record.Next - 1].Room;
        }

        Version++;
    }

    private static float GetScale(in Matrix3x2 place)
    {
        float across = new Vector2(place.M11, place.M12).Length();
        float down = new Vector2(place.M21, place.M22).Length();
        return MathF.Min(across, down);
    }

    private static void SetSegments(ref ClipRecord record, in PaintCut cut, Vector2 half, float scale)
    {
        float gap = cut.Gap * scale * 0.5f;
        if (cut.Way == PaintSegmentType.Around)
        {
            // Those of a whole turn have a gap where it begins, those of a part of one only between them.
            float swept = MathF.Min(cut.SweepTo - cut.SweepFrom, PaintCut.WholeTurn);
            int gaps = cut.Segments - 1;
            if (swept == PaintCut.WholeTurn)
            {
                gaps = cut.Segments;
            }

            record.Cuts |= ClipRecord.AroundBit;
            record.Segments = new Vector4(swept * Radians / cut.Segments, gap, cut.SweepFrom * Radians, gaps);
            return;
        }

        float length = half.X;
        record.Cuts |= ClipRecord.AcrossBit;
        if (cut.Way == PaintSegmentType.Down)
        {
            length = half.Y;
            record.Cuts ^= ClipRecord.AcrossBit | ClipRecord.DownBit;
        }

        float lean = MathF.Tan(cut.Lean * Radians);
        record.Segments = new Vector4(length * 2 / cut.Segments, gap, lean, -length);
    }

    // The way an angle points, 0 to the right and 90 down; for one from the top it is the way a sweep goes on there.
    private static Vector2 FindWay(float degrees)
    {
        return new Vector2(MathF.Cos(degrees * Radians), MathF.Sin(degrees * Radians));
    }

    // Says where a clip's box lies, and gives the pixels in a unit across and down.
    private Vector2 PlaceClip(int clip, in Matrix3x2 place, Vector2 position, Vector2 size)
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
        _clips[clip].ToBox = toPixels;
        return new Vector2(across, down);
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

    /// <summary>Adds a pattern to fill a box of a size with and returns its number.</summary>
    public int AddPattern(in PaintPattern pattern, Vector2 size)
    {
        ref FillRecord record = ref AddFill();
        record.Kind = FillRecord.Pattern | ((uint)pattern.Type << FillRecord.PatternShift);
        record.Way = new Vector4(size, pattern.Cell, pattern.Width);
        record.Color0 = pattern.Color.Packed;
        record.Color1 = pattern.Behind.Packed;
        record.Stops = new Vector4(FindWay(pattern.Turn), 0, 0);
        return FillCount - 1;
    }

    /// <summary>
    /// Adds the glow of a box, by its place, its size and its corners: outside it, where the box itself doesn't lie, or inside its edge.
    /// A box of a line alone, with nothing to fill it, glows on both sides of the line.
    /// </summary>
    public void AddGlow(int group, in PaintBox box, in PaintGlow glow)
    {
        ref ShapeRecord record = ref AddShape();
        record.Place = new Vector4(box.Position, box.Size.X, box.Size.Y);
        record.Kind = ((uint)group << ShapeRecord.GroupShift) | ShapeRecord.GlowBit;
        float frame = 0;
        if (glow.IsInside)
        {
            record.Kind |= ShapeRecord.InsideBit;
        }
        else if (box.Fill.Alpha == 0 && box.FillEntry < 0 && box.Line.Alpha > 0)
        {
            frame = MathF.Min(MathF.Min(box.LineWidths.Left, box.LineWidths.Top), MathF.Min(box.LineWidths.Right, box.LineWidths.Bottom));
        }

        record.Fill = glow.Color.Packed;
        record.Line = 0;
        record.Outline = 0;
        record.Corners = Pack(box.Corners, 1);
        record.LineWidths = Pack(glow.Reach, glow.Offset.X, glow.Offset.Y, frame);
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

    /// <summary>
    /// Adds the glow of an outline, by its curves (<see cref="Outlines.OutlineTable.FindCurves"/>); one after another they lie over each
    /// other as light does, so those of a word's letters come before the letters.
    /// </summary>
    public void AddOutlineGlow(int group, int curves, Vector2 position, Vector2 scale, in PaintGlow glow, bool isWholeX, bool isWholeY)
    {
        if (curves < 0)
        {
            return;
        }

        AddOutline(group, curves, position + glow.Offset, scale, glow.Color, isWholeX, isWholeY);
        ref ShapeRecord record = ref _shapes[ShapeCount - 1];
        record.Kind |= ShapeRecord.GlowBit;
        record.LineWidths = Pack(glow.Reach, 0, 0, 0);
    }

    /// <summary>Whether a place neither turns nor slants, so boxes' edges run along the pixels.</summary>
    private static bool IsUpright(in Matrix3x2 place)
    {
        return place.M12 == 0 && place.M21 == 0 && place.M11 > 0 && place.M22 > 0;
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
