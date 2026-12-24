using System;
using System.Globalization;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Core.Props;

/// <summary>
/// Draws something new on a prop: a shape by its foot, dragged on the ground or on a side of another part, and then its height, set by
/// a click; a door or a drawer by its front, dragged on a side of the prop or, by a click alone, over all that is still open there.
/// Nothing is made until it is whole.
/// </summary>
public sealed class PropDrawing
{
    private const float Drags = 6;
    private const float Snaps = 9;
    private const float LeastSide = 0.01f;

    // A drawer clicked in is so high, unless little more is open than that.
    private const float DrawerHeight = 0.2f;

    private static readonly Vector4 Line = EditorIcons.SelectedColor;
    private static readonly Vector4 Fill = new Vector4(1, 0.55f, 0.1f, 0.18f);

    private readonly IPropEditing _editing;
    private readonly EditorCamera _camera;
    private PropFace _face;
    private Vector2 _pressed;
    private Vector2 _from;
    private Vector2 _to;
    private float _rise;
    private float _riseGrip;
    private bool _hasFace;
    private bool _isDrawn;

    public PropDrawing(IPropEditing editing, EditorCamera camera)
    {
        _editing = editing;
        _camera = camera;
    }

    public PropToolType Tool { get; private set; }

    /// <summary>Whether the front or the foot is being dragged.</summary>
    public bool IsSpreading { get; private set; }

    /// <summary>Whether the foot is drawn and the mouse sets the height.</summary>
    public bool IsRising { get; private set; }

    /// <summary>What to do next, and how large it is so far.</summary>
    public string Hint
    {
        get
        {
            Vector2 size = Vector2.Abs(_to - _from) * 100;
            string flat = Write(size.X) + " x " + Write(size.Y);
            if (IsRising)
            {
                float rise = MathF.Abs(_rise) * 100;
                return flat + " x " + Write(rise) + " cm. Click for its height.";
            }

            if (IsSpreading)
            {
                return flat + " cm";
            }

            if (Tool == PropToolType.Door)
            {
                return "Click a side for a door over it, or drag where it goes. On the top it is a lid.";
            }

            if (Tool == PropToolType.Drawer)
            {
                return "Click a side for a drawer, or drag where its front goes.";
            }

            return "Drag its foot, then click its height.";
        }
    }

    private bool IsFront
    {
        get { return Tool == PropToolType.Door || Tool == PropToolType.Drawer; }
    }

    public void Take(PropToolType tool)
    {
        Tool = tool;
        Cancel();
    }

    public void Cancel()
    {
        IsSpreading = false;
        IsRising = false;
        _hasFace = false;
    }

    /// <summary>Whether something was made: a click while its height is set.</summary>
    public bool Press(Vector2 pixel, int width, int height)
    {
        if (IsRising)
        {
            bool isMade = MathF.Abs(_rise) >= PropCarpenter.Least;
            if (isMade)
            {
                MakeShape();
            }

            Cancel();
            return isMade;
        }

        Move(pixel, width, height);
        if (_hasFace)
        {
            _pressed = pixel;
            _isDrawn = false;
            IsSpreading = true;
        }

        return false;
    }

    public void Move(Vector2 pixel, int width, int height)
    {
        Ray ray = _camera.GetRay(pixel, width, height);
        if (IsRising)
        {
            Rise(in ray, height);
            return;
        }

        if (!IsSpreading)
        {
            _hasFace = FindFace(in ray);
            if (!_hasFace)
            {
                return;
            }
        }

        Vector3 hit;
        if (!ray.IntersectPlane(_face.Normal * _face.Level, _face.Normal, out hit))
        {
            return;
        }

        float reach = _camera.WorldUnitsPerPixel(hit, height) * Snaps;
        Vector2 at = Settle(hit, reach);
        if (!IsSpreading)
        {
            _from = at;
            _to = at;
            if (IsFront)
            {
                Vector2 under = _face.ToFlat(hit);
                FindOpen(under);
            }

            return;
        }

        if (!_isDrawn && Vector2.Distance(pixel, _pressed) < Drags)
        {
            return;
        }

        if (!_isDrawn)
        {
            _isDrawn = true;
            Vector3 start;
            Ray first = _camera.GetRay(_pressed, width, height);
            if (first.IntersectPlane(_face.Normal * _face.Level, _face.Normal, out start))
            {
                _from = Settle(start, reach);
            }
        }

        _to = at;
    }

    /// <summary>Whether something was made: a door or a drawer, whose depth follows from the prop.</summary>
    public bool Release()
    {
        if (!IsSpreading)
        {
            return false;
        }

        IsSpreading = false;
        Vector2 size = Vector2.Abs(_to - _from);
        if (MathF.Min(size.X, size.Y) < LeastSide)
        {
            return false;
        }

        if (!IsFront)
        {
            IsRising = _isDrawn;
            _rise = 0;
            _riseGrip = float.NaN;
            return false;
        }

        Vector2 low = Vector2.Min(_from, _to);
        Vector2 high = Vector2.Max(_from, _to);
        PropFile file = _editing.File;
        int made;
        if (Tool == PropToolType.Door)
        {
            made = PropCarpenter.AddDoor(file, in _face, low, high);
        }
        else
        {
            made = PropCarpenter.AddDrawer(file, in _face, low, high);
        }

        Keep(file, made);
        _hasFace = false;
        return true;
    }

    public void Draw(OverlayBuilder overlay)
    {
        if (!_hasFace)
        {
            return;
        }

        Vector2 low = Vector2.Min(_from, _to);
        Vector2 high = Vector2.Max(_from, _to);
        Bounds space = PropCarpenter.GetSpace(in _face, low, high, 0.001f, 0.001f + _rise);
        if (IsRising)
        {
            overlay.AddBox(space.Min, space.Max, Matrix4x4.Identity, Line, 2);
        }

        if (low == high)
        {
            Vector3 dot = _face.ToPoint(low, 0);
            overlay.AddDot(dot, 4, Line);
            return;
        }

        Span<Vector3> corners = stackalloc Vector3[4];
        corners[0] = _face.ToPoint(low, 0.001f);
        corners[1] = _face.ToPoint(new Vector2(high.X, low.Y), 0.001f);
        corners[2] = _face.ToPoint(high, 0.001f);
        corners[3] = _face.ToPoint(new Vector2(low.X, high.Y), 0.001f);
        overlay.AddFill(corners, Fill);
        overlay.AddLoop(corners, Line, 2, !IsSpreading && !IsRising);
    }

    private static string Write(float number)
    {
        return number.ToString("0.#", CultureInfo.InvariantCulture);
    }

    // Where a place on the face comes to rest, in line with the parts there are.
    private Vector2 Settle(Vector3 hit, float reach)
    {
        Vector2 at = _face.ToFlat(hit);
        float across = PropSight.Snap(_editing.File, -1, _face.Across, at.X, reach);
        float up = PropSight.Snap(_editing.File, -1, _face.Up, at.Y, reach);
        return new Vector2(across, up);
    }

    // A front goes on the side of the whole prop the mouse is over; anything else on the part under it, or on the ground.
    private bool FindFace(in Ray ray)
    {
        PropFile file = _editing.File;
        if (IsFront)
        {
            Bounds whole = GetStanding(file);
            float enters;
            if (!ray.IntersectBox(whole.Min, whole.Max, out enters))
            {
                return false;
            }

            Vector3 at = ray.GetPoint(enters) - whole.Center;
            Vector3 way = at / Vector3.Max(whole.Extents, new Vector3(1e-4f));
            Vector3 normal = PropFace.GetAxis(way);
            Vector3 deep = Vector3.Abs(normal);
            float level = Vector3.Dot(whole.Center, normal) + Vector3.Dot(whole.Extents, deep);
            _face = PropFace.Of(normal, level);
            return normal.Y >= 0;
        }

        float distance;
        Vector3 faces;
        int part = PropSight.FindPart(file, in ray, out distance, out faces);
        if (part >= 0)
        {
            Vector3 hit = ray.GetPoint(distance);
            Vector3 normal = PropFace.GetAxis(faces);
            float level = Vector3.Dot(hit, normal);
            _face = PropFace.Of(normal, level);
            return true;
        }

        _face = PropFace.Of(Vector3.UnitY, 0);
        return ray.Direction.Y < 0;
    }

    // The box round what stands still: the fronts there are don't push a new one out.
    private static Bounds GetStanding(PropFile file)
    {
        Bounds box = Bounds.Empty;
        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (file.FindMoving(i) < 0)
            {
                Bounds one = PropCarpenter.GetBox(file, i);
                box = box.Include(one);
            }
        }

        if (box.IsEmpty)
        {
            box = PropCarpenter.GetBox(file);
        }

        return box;
    }

    // All of the side that no other front covers, as seen from where the mouse is.
    private void FindOpen(Vector2 at)
    {
        PropFile file = _editing.File;
        Bounds whole = GetStanding(file);
        Vector2 one = _face.ToFlat(whole.Min);
        Vector2 other = _face.ToFlat(whole.Max);
        Vector2 low = Vector2.Min(one, other);
        Vector2 high = Vector2.Max(one, other);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            PropFace front = PropCarpenter.FindFront(file, i);
            if (file.Parts[i].Joint.Type == PropJointType.None || Vector3.Dot(front.Normal, _face.Normal) < 0.5f)
            {
                continue;
            }

            Bounds box = PropCarpenter.GetBox(file, i);
            one = _face.ToFlat(box.Min);
            other = _face.ToFlat(box.Max);
            Vector2 least = Vector2.Min(one, other);
            Vector2 most = Vector2.Max(one, other);
            if (most.X <= low.X || least.X >= high.X || most.Y <= low.Y || least.Y >= high.Y)
            {
                continue;
            }

            CutAway(at, least, most, ref low, ref high);
        }

        if (Tool == PropToolType.Drawer && high.Y - low.Y > DrawerHeight * 1.5f)
        {
            low.Y = high.Y - DrawerHeight;
        }

        _from = low;
        _to = high;
        if (high.X - low.X < LeastSide || high.Y - low.Y < LeastSide)
        {
            _hasFace = false;
        }
    }

    // The largest side of the other front the mouse is beside of is kept.
    private static void CutAway(Vector2 at, Vector2 least, Vector2 most, ref Vector2 low, ref Vector2 high)
    {
        if (at.Y >= most.Y)
        {
            low.Y = most.Y;
        }
        else if (at.Y <= least.Y)
        {
            high.Y = least.Y;
        }
        else if (at.X >= most.X)
        {
            low.X = most.X;
        }
        else if (at.X <= least.X)
        {
            high.X = least.X;
        }
        else
        {
            high = low;
        }
    }

    private void Rise(in Ray ray, int height)
    {
        Vector2 middle = (_from + _to) / 2;
        Vector3 foot = _face.ToPoint(middle, 0);
        float along;
        if (!ray.ClosestOnLine(foot, _face.Normal, out along))
        {
            return;
        }

        if (float.IsNaN(_riseGrip))
        {
            _riseGrip = along;
        }

        float reach = _camera.WorldUnitsPerPixel(foot, height) * Snaps;
        float wanted = _face.Level + along - _riseGrip;
        _rise = PropSight.Snap(_editing.File, -1, _face.Normal, wanted, reach) - _face.Level;
    }

    private void MakeShape()
    {
        PropFile file = _editing.File;
        Vector2 low = Vector2.Min(_from, _to);
        Vector2 high = Vector2.Max(_from, _to);
        int look = 0;
        if (_editing.ChosenPart >= 0)
        {
            look = file.Parts[_editing.ChosenPart].Look;
        }

        int made;
        if (Tool == PropToolType.Box)
        {
            Bounds space = PropCarpenter.GetSpace(in _face, low, high, 0, _rise);
            made = PropCarpenter.AddBox(file, string.Empty, in space, look, -1);
            Vector3 extents = space.Extents;
            float thinnest = MathF.Min(extents.X, extents.Y);
            thinnest = MathF.Min(thinnest, extents.Z);
            float bevel = MathF.Min(thinnest * 0.2f, 0.006f);
            file.Parts[made].Bevel = MathF.Round(bevel, 4);
        }
        else
        {
            Vector2 middle = (low + high) / 2;
            Vector2 flat = high - low;
            float under = MathF.Min(_rise, 0);
            Vector3 foot = _face.ToPoint(middle, under);
            Quaternion turn = PropCarpenter.GetTurn(_face.Normal);
            Vector3 size = Vector3.Abs(new Vector3(flat.X, _rise, flat.Y));
            PropShapeType type = PropShapeType.Wedge;
            if (Tool == PropToolType.Cylinder)
            {
                type = PropShapeType.Cylinder;
                size.X = MathF.Min(flat.X, flat.Y) / 2;
            }

            made = PropCarpenter.Add(file, type, string.Empty, foot, turn, size, look, -1);
        }

        Keep(file, made);
    }

    private void Keep(PropFile file, int made)
    {
        _editing.Keep();
        _editing.ChoosePart(made);
    }
}
