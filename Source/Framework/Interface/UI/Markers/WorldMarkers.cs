using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Markers;

/// <summary>
/// Views that sit over things in the world, a bark, a prompt, an arrow to something off screen: each at the point of a thing, a
/// height over its place, or at a point of the world, where the camera shown sees it this frame. A view sits against its point by
/// its own alignment (left, middle or right of it; over, beside or under it), is hidden while its point is not seen, or is held
/// inside the screen's edge, the way to its thing, while it is kept on screen. A marker goes with its thing. They are one layer, at
/// <see cref="LayerStack.MarkerOrder"/> under the HUD, only while there are some; a still marker is not moved again.
/// </summary>
public sealed class WorldMarkers
{
    /// <summary>How far inside the screen's edge a marker kept on screen is held, in units of the layout.</summary>
    public float EdgeMargin = 32;

    private readonly LayerStack _layers;
    private readonly Pointer _pointer;
    private readonly TransformManager _transforms;
    private readonly Noesis.Canvas _canvas;
    private readonly View _view;
    private Room[] _rooms = new Room[8];
    private View?[] _views = new View?[8];
    private Noesis.Grid?[] _boxes = new Noesis.Grid?[8];
    private Noesis.MatrixTransform?[] _moves = new Noesis.MatrixTransform?[8];
    private int[] _active = new int[8];
    private int[] _free = new int[8];
    private int _roomCount;
    private int _count;
    private int _freeCount;
    private int _moved;

    internal WorldMarkers(LayerStack layers, Pointer pointer, TransformManager transforms)
    {
        _layers = layers;
        _pointer = pointer;
        _transforms = transforms;
        _canvas = new Noesis.Canvas();
        _view = new View("Markers", _canvas, View.NoModel, null);
    }

    /// <summary>How many markers there are.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>How many were moved by the last update.</summary>
    public int Moved
    {
        get
        {
            return _moved;
        }
    }

    /// <summary>A marker at the height over the thing's place, which follows it and goes with it; throws when the view shows somewhere already.</summary>
    public MarkerHandle Add(Entity target, float height, View view)
    {
        return Add(target, height, Vector3.Zero, view);
    }

    /// <summary>A marker at a point of the world; throws when the view shows somewhere already.</summary>
    public MarkerHandle Add(Vector3 point, View view)
    {
        return Add(Entity.None, 0, point, view);
    }

    /// <summary>Takes the marker's view off; false when it is gone already. The view stays the kit's.</summary>
    public bool Remove(MarkerHandle marker)
    {
        if (!Contains(marker))
        {
            return false;
        }

        Free(marker.Index);
        return true;
    }

    public bool Contains(MarkerHandle marker)
    {
        if (marker.IsNone || marker.Index < 0 || marker.Index >= _roomCount)
        {
            return false;
        }

        ref Room room = ref _rooms[marker.Index];
        return room.ActiveAt >= 0 && room.Generation == marker.Generation;
    }

    /// <summary>Kept on screen, a marker whose thing is not seen is held inside the edge, the way to its thing; false when it is gone.</summary>
    public bool SetKeptOnScreen(MarkerHandle marker, bool kept)
    {
        if (!Contains(marker))
        {
            return false;
        }

        _rooms[marker.Index].Kept = kept;
        return true;
    }

    /// <summary>Where the last update placed the marker; false when it is gone.</summary>
    public bool TryGetPlace(MarkerHandle marker, out MarkerPlace place)
    {
        place = default;
        if (!Contains(marker))
        {
            return false;
        }

        place = _rooms[marker.Index].Place;
        return true;
    }

    /// <summary>Takes off the markers of the things destroyed.</summary>
    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            int index = _active[i];
            Entity target = _rooms[index].Target;
            if (!target.IsNone && destroyed.IndexOf(target) >= 0)
            {
                Free(index);
            }
        }
    }

    /// <summary>Places the markers where the camera shown sees their points this frame, on a screen of the size in units of the layout.</summary>
    internal void Update(float scale, Vector2 screen)
    {
        _moved = 0;
        Vector2 middle = screen * 0.5f;
        for (int i = _count - 1; i >= 0; i--)
        {
            int index = _active[i];
            View view = _views[index]!;
            if (view.IsDisposed)
            {
                Free(index);
                continue;
            }

            ref Room room = ref _rooms[index];
            room.Place = Find(ref room, scale, screen, middle);
            Show(ref room, _boxes[index]!, _moves[index]!, screen);
        }
    }

    private MarkerHandle Add(Entity target, float height, Vector3 point, View view)
    {
        int index;
        if (_freeCount > 0)
        {
            _freeCount--;
            index = _free[_freeCount];
        }
        else
        {
            index = _roomCount;
            Grow(index + 1);
            _roomCount++;
            _rooms[index].Generation = 1;
            Noesis.Grid made = new Noesis.Grid();
            made.Visibility = Noesis.Visibility.Hidden;

            // Moved by its render transform: moving it by the canvas's place would lay the canvas out again.
            Noesis.MatrixTransform move = new Noesis.MatrixTransform();
            made.RenderTransform = move;
            _canvas.Children.Add(made);
            _boxes[index] = made;
            _moves[index] = move;
        }

        Noesis.Grid box = _boxes[index]!;
        try
        {
            view.Attach(box, 0);
        }
        catch
        {
            _free[_freeCount] = index;
            _freeCount++;
            throw;
        }

        ref Room room = ref _rooms[index];
        room.Target = target;
        room.Height = height;
        room.Point = point;
        room.Kept = false;
        room.Anchor = ToAnchor(view.Root);
        room.Left = float.NaN;
        room.Top = float.NaN;
        room.Shown = false;
        room.Place = default;
        room.ActiveAt = _count;
        _views[index] = view;
        _active[_count] = index;
        _count++;
        if (_count == 1)
        {
            _layers.Add(_view, LayerStack.MarkerOrder);
        }

        return new MarkerHandle(index, room.Generation);
    }

    private void Free(int index)
    {
        ref Room room = ref _rooms[index];
        View? view = _views[index];
        if (view is not null)
        {
            view.Detach();
        }

        Noesis.Grid box = _boxes[index]!;
        if (room.Shown)
        {
            box.Visibility = Noesis.Visibility.Hidden;
        }

        int at = room.ActiveAt;
        int last = _active[_count - 1];
        _active[at] = last;
        _rooms[last].ActiveAt = at;
        _count--;
        room.ActiveAt = -1;
        room.Generation++;
        room.Target = Entity.None;
        _views[index] = null;
        _free[_freeCount] = index;
        _freeCount++;
        if (_count == 0)
        {
            _layers.Remove(_view);
        }
    }

    private MarkerPlace Find(ref Room room, float scale, Vector2 screen, Vector2 middle)
    {
        MarkerPlace place = default;
        Vector3 point = room.Point;
        if (!room.Target.IsNone)
        {
            if (!_transforms.Has(room.Target))
            {
                return place;
            }

            point = _transforms.GetWorldPosition(room.Target);
            point.Y += room.Height;
        }

        Vector2 pixel;
        bool behind;
        if (!_pointer.TryGetPixel(point, out pixel, out behind))
        {
            return place;
        }

        // Whole pixels: text stays sharp, and a marker swaying by less than one is not moved.
        Vector2 at = new Vector2(MathF.Round(pixel.X), MathF.Round(pixel.Y)) / scale;
        Vector2 way = at - middle;
        float length = way.Length();
        if (length > 0)
        {
            place.Direction = way / length;
        }

        place.IsSeen = !behind && at.X >= 0 && at.Y >= 0 && at.X <= screen.X && at.Y <= screen.Y;
        if (place.IsSeen)
        {
            place.Position = at;
            place.IsShown = true;
        }
        else if (room.Kept)
        {
            place.Position = ToEdge(middle, place.Direction);
            place.IsShown = true;
        }

        return place;
    }

    /// <summary>The point inside the edge, by the margin, along the way from the middle.</summary>
    private Vector2 ToEdge(Vector2 middle, Vector2 direction)
    {
        float reachX = MathF.Max(middle.X - EdgeMargin, 0);
        float reachY = MathF.Max(middle.Y - EdgeMargin, 0);
        float across = MathF.Abs(direction.X);
        float upward = MathF.Abs(direction.Y);
        float reach = float.MaxValue;
        if (across > 0)
        {
            reach = reachX / across;
        }

        if (upward > 0)
        {
            reach = MathF.Min(reach, reachY / upward);
        }

        if (reach == float.MaxValue)
        {
            return middle;
        }

        return middle + (direction * reach);
    }

    private void Show(ref Room room, Noesis.Grid box, Noesis.MatrixTransform move, Vector2 screen)
    {
        MarkerPlace place = room.Place;
        if (place.IsShown != room.Shown)
        {
            Noesis.Visibility visibility = Noesis.Visibility.Hidden;
            if (place.IsShown)
            {
                visibility = Noesis.Visibility.Visible;
            }

            box.Visibility = visibility;
            room.Shown = place.IsShown;
        }

        if (!place.IsShown)
        {
            return;
        }

        if (!box.IsMeasureValid())
        {
            box.Measure(new Noesis.Size(float.PositiveInfinity, float.PositiveInfinity));
        }

        Noesis.Size size = box.DesiredSize;
        float left = place.Position.X - (room.Anchor.X * size.Width);
        float top = place.Position.Y - (room.Anchor.Y * size.Height);
        if (!place.IsSeen)
        {
            left = Math.Clamp(left, 0, MathF.Max(screen.X - size.Width, 0));
            top = Math.Clamp(top, 0, MathF.Max(screen.Y - size.Height, 0));
        }

        if (left == room.Left && top == room.Top)
        {
            return;
        }

        // One call into Noesis a move: a translation's X and Y would be two.
        Noesis.Matrix moved = new Noesis.Matrix(1, 0, 0, 1, left, top);
        move.Matrix = moved;
        room.Left = left;
        room.Top = top;
        _moved++;
    }

    private void Grow(int needed)
    {
        if (needed <= _rooms.Length)
        {
            return;
        }

        int size = _rooms.Length * 2;
        Array.Resize(ref _rooms, size);
        Array.Resize(ref _views, size);
        Array.Resize(ref _boxes, size);
        Array.Resize(ref _moves, size);
        Array.Resize(ref _active, size);
        Array.Resize(ref _free, size);
    }

    /// <summary>Where on the view its point is, as parts of its width and height, by its alignment: a stretched view is centered.</summary>
    private static Vector2 ToAnchor(Noesis.FrameworkElement root)
    {
        Vector2 anchor = new Vector2(0.5f, 0.5f);
        Noesis.HorizontalAlignment horizontal = root.HorizontalAlignment;
        if (horizontal == Noesis.HorizontalAlignment.Left)
        {
            anchor.X = 0;
        }
        else if (horizontal == Noesis.HorizontalAlignment.Right)
        {
            anchor.X = 1;
        }

        Noesis.VerticalAlignment vertical = root.VerticalAlignment;
        if (vertical == Noesis.VerticalAlignment.Top)
        {
            anchor.Y = 0;
        }
        else if (vertical == Noesis.VerticalAlignment.Bottom)
        {
            anchor.Y = 1;
        }

        return anchor;
    }

    /// <summary>One marker's room: what it follows and how its view was last placed.</summary>
    private struct Room
    {
        public Entity Target;
        public Vector3 Point;
        public float Height;
        public Vector2 Anchor;
        public float Left;
        public float Top;
        public MarkerPlace Place;
        public int Generation;
        public int ActiveAt;
        public bool Kept;
        public bool Shown;
    }
}
