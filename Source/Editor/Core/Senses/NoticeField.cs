using System;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;
using Straylight.Editor.Core.Overlays;
using Straylight.Extensions.Senses;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Probing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Editor.Core.Senses;

/// <summary>
/// The ground about a perceiver by what it would notice of a stand-in there, in squares laid on the world's own grid. Every frame asks
/// of some more of them and goes round for ever, so a light raised or a wall moved shows in them a moment later, by itself.
/// </summary>
public sealed class NoticeField
{
    /// <summary>Squares asked of in a frame.</summary>
    public const int PerFrame = 240;

    private const int MostAcross = 88;
    private const float LeastCell = 0.5f;
    private const float Lift = 0.03f;

    // How far over the eyes the ground is looked for from: under the ceiling they are under.
    private const float LookAbove = 0.4f;
    private const float LookBelow = 8;
    private const float KnownAlpha = 0.24f;
    private const float SuspectedAlpha = 0.34f;
    private const float HeardAlpha = 0.6f;
    private const float EdgeAlpha = 0.75f;

    private static readonly LayerMask Ground = LayerMask.Of(PhysicsLayerType.Static);
    private static readonly Vector4 Color = EditorIcons.SelectedColor;

    private readonly NoticeCellType[] _cells = new NoticeCellType[MostAcross * MostAcross];
    private readonly float[] _heights = new float[MostAcross * MostAcross];
    private float _cell;
    private int _across;
    private int _firstX;
    private int _firstZ;
    private int _next;
    private Vector3 _place;
    private float _range;

    /// <summary>Whether every square was asked of since the perceiver last moved.</summary>
    public bool IsWhole { get; private set; }

    public void Clear()
    {
        Array.Clear(_cells);
        _next = 0;
        _across = 0;
        IsWhole = false;
    }

    /// <summary>What the square at the place came to.</summary>
    public NoticeCellType Get(Vector3 place)
    {
        int x = (int)MathF.Floor(place.X / _cell) - _firstX;
        int z = (int)MathF.Floor(place.Z / _cell) - _firstZ;
        if (_across == 0 || x < 0 || z < 0 || x >= _across || z >= _across)
        {
            return NoticeCellType.None;
        }

        return _cells[(z * _across) + x];
    }

    /// <summary>Asks of the next squares.</summary>
    public void Advance(Straylight.Framework.Game game, SensesExtension senses, Entity perceiver, in SightShape shape, in StandIn standIn)
    {
        float range = MathF.Max(shape.SightRange, shape.NearRange);
        if (standIn.Speed > 0)
        {
            range = MathF.Max(range, shape.HearingRange);
        }

        if (_across == 0 || range != _range || Vector3.DistanceSquared(_place, shape.Place) > 1e-6f)
        {
            Lay(shape.Place, range);
        }

        int count = _across * _across;
        int asked = 0;
        int passed = 0;
        while (asked < PerFrame && passed < count)
        {
            int index = _next;
            _next++;
            passed++;
            if (_next == count)
            {
                _next = 0;
                IsWhole = true;
            }

            float x = (_firstX + (index % _across) + 0.5f) * _cell;
            float z = (_firstZ + (index / _across) + 0.5f) * _cell;
            float awayX = x - _place.X;
            float awayZ = z - _place.Z;
            if ((awayX * awayX) + (awayZ * awayZ) > range * range)
            {
                continue;
            }

            asked++;
            _cells[index] = Ask(game, senses, perceiver, in shape, in standIn, x, z, out _heights[index]);
        }
    }

    public void Draw(OverlayBuilder overlay)
    {
        for (int z = 0; z < _across; z++)
        {
            int x = 0;
            while (x < _across)
            {
                int index = (z * _across) + x;
                NoticeCellType type = _cells[index];
                int length = 1;
                while (x + length < _across && _cells[index + length] == type && MathF.Abs(_heights[index + length] - _heights[index]) < 0.01f)
                {
                    length++;
                }

                if (type != NoticeCellType.None)
                {
                    DrawRun(overlay, x, z, length, type, _heights[index]);
                }

                DrawEdges(overlay, x, z, length);
                x += length;
            }
        }
    }

    private void Lay(Vector3 place, float range)
    {
        Clear();
        _place = place;
        _range = range;
        _cell = MathF.Max(LeastCell, 2 * range / (MostAcross - 2));
        _firstX = (int)MathF.Floor((place.X - range) / _cell);
        _firstZ = (int)MathF.Floor((place.Z - range) / _cell);
        _across = Math.Min((int)MathF.Ceiling(2 * range / _cell) + 1, MostAcross);
    }

    private static NoticeCellType Ask(
        Straylight.Framework.Game game, SensesExtension senses, Entity perceiver, in SightShape shape, in StandIn standIn, float x, float z, out float height)
    {
        Vector3 place;
        height = 0;
        if (!TryFindGround(game, new Vector3(x, shape.Eyes.Y + LookAbove, z), out place))
        {
            return NoticeCellType.None;
        }

        height = place.Y;
        Notice notice = senses.Probe.Look(perceiver, place, in standIn);
        if (notice.Stage == AwarenessType.Sure)
        {
            return NoticeCellType.Known;
        }

        if (notice.Stage > AwarenessType.None)
        {
            return NoticeCellType.Suspected;
        }

        senses.Probe.Listen(perceiver, place, in standIn, ref notice);
        if (notice.Heard > 0)
        {
            return NoticeCellType.Heard;
        }

        return NoticeCellType.None;
    }

    /// <summary>The ground under a point; none where the point is inside something, as in a wall.</summary>
    public static bool TryFindGround(Straylight.Framework.Game game, Vector3 from, out Vector3 ground)
    {
        Ray ray = new Ray(from, -Vector3.UnitY);
        RayHit hit;
        bool found = game.Physics.Raycast(in ray, LookBelow, Ground, out hit) && hit.Distance > 0.01f;
        ground = from;
        if (found)
        {
            ground.Y -= hit.Distance;
        }

        return found;
    }

    private void DrawRun(OverlayBuilder overlay, int x, int z, int length, NoticeCellType type, float height)
    {
        float y = height + Lift;
        Vector4 color = Color;
        if (type == NoticeCellType.Heard)
        {
            color.W = HeardAlpha;
            for (int i = 0; i < length; i++)
            {
                Vector3 middle = new Vector3((_firstX + x + i + 0.5f) * _cell, y, (_firstZ + z + 0.5f) * _cell);
                overlay.AddDot(middle, 1.5f, color);
            }

            return;
        }

        float left = (_firstX + x) * _cell;
        float right = left + (length * _cell);
        float back = (_firstZ + z) * _cell;
        Span<Vector3> corners = stackalloc Vector3[4];
        corners[0] = new Vector3(left, y, back);
        corners[1] = new Vector3(right, y, back);
        corners[2] = new Vector3(right, y, back + _cell);
        corners[3] = new Vector3(left, y, back + _cell);
        color.W = KnownAlpha;
        if (type == NoticeCellType.Suspected)
        {
            color.W = SuspectedAlpha;
        }

        overlay.AddFill(corners, color, type == NoticeCellType.Suspected);
    }

    // A line between what is seen and what is not, along the run's end and its far side.
    private void DrawEdges(OverlayBuilder overlay, int x, int z, int length)
    {
        Vector4 color = Color;
        color.W = EdgeAlpha;
        int index = (z * _across) + x;
        int end = x + length;
        NoticeCellType own = _cells[index];
        NoticeCellType beside = NoticeCellType.None;
        if (end < _across)
        {
            beside = _cells[index + length];
        }

        if (IsEdge(own, beside))
        {
            float height = _heights[index];
            if (own <= NoticeCellType.Heard)
            {
                height = _heights[index + length];
            }

            height += Lift;
            float edge = (_firstX + end) * _cell;
            float back = (_firstZ + z) * _cell;
            overlay.AddLine(new Vector3(edge, height, back), new Vector3(edge, height, back + _cell), color, OverlayLines.Thin);
        }

        if (z + 1 == _across)
        {
            return;
        }

        for (int i = 0; i < length; i++)
        {
            NoticeCellType next = _cells[index + i + _across];
            if (IsEdge(own, next))
            {
                float height = _heights[index + i];
                if (own <= NoticeCellType.Heard)
                {
                    height = _heights[index + i + _across];
                }

                float left = (_firstX + x + i) * _cell;
                float far = (_firstZ + z + 1) * _cell;
                overlay.AddLine(new Vector3(left, height + Lift, far), new Vector3(left + _cell, height + Lift, far), color, OverlayLines.Thin);
            }
        }
    }

    private static bool IsEdge(NoticeCellType one, NoticeCellType other)
    {
        return one != other && (one > NoticeCellType.Heard || other > NoticeCellType.Heard);
    }
}
