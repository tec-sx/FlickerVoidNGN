using System;
using System.Numerics;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Entities;
using Straylight.Framework.Input;

namespace Straylight.Framework.UI.Markers;

/// <summary>
/// Views that sit over things in the world, a bark, a prompt, an arrow to something off screen: each at the point of a thing, a
/// height over its place, or at a point of the world, where the camera shown sees it this frame. Which part of a view lies on its
/// point is its first element's align. It is hidden while its point is not seen, or held inside the screen's edge, the way to its
/// thing, while it is kept on screen. A marker goes with its thing. They lie under the HUD; a still marker is not moved again.
/// </summary>
public sealed class WorldMarkers
{
    /// <summary>How far inside the screen's edge a marker kept on screen is held, in units of the layout.</summary>
    public float EdgeMargin = 32;

    private readonly ViewScreen _screen;
    private readonly Pointer _pointer;
    private readonly TransformManager _transforms;
    private Room[] _rooms = new Room[8];
    private View?[] _views = new View?[8];
    private int[] _active = new int[8];
    private int[] _free = new int[8];
    private int _roomCount;
    private int _count;
    private int _freeCount;
    private int _moved;

    internal WorldMarkers(ViewScreen screen, Pointer pointer, TransformManager transforms)
    {
        _screen = screen;
        _pointer = pointer;
        _transforms = transforms;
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

    /// <summary>A marker that shows the model at the height over the thing's place, which follows it and goes with it.</summary>
    public MarkerHandle Add(Entity target, float height, ViewModel model)
    {
        return Add(target, height, Vector3.Zero, model);
    }

    /// <summary>A marker that shows the model at a point of the world.</summary>
    public MarkerHandle Add(Vector3 point, ViewModel model)
    {
        return Add(Entity.None, 0, point, model);
    }

    /// <summary>Takes the marker off; false when it is gone already.</summary>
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

    /// <summary>Places the markers where the camera shown sees their points this frame.</summary>
    internal void Update()
    {
        _moved = 0;
        float scale = _screen.Scale;
        Vector2 size = _screen.Size;
        Vector2 middle = size * 0.5f;
        for (int i = 0; i < _count; i++)
        {
            int index = _active[i];
            ref Room room = ref _rooms[index];
            Vector2 before = room.Place.Position;
            room.Place = Find(ref room, scale, size, middle);
            View view = _views[index]!;
            view.IsVisible = room.Place.IsShown;
            if (room.Place.IsShown)
            {
                view.IsHeldInside = !room.Place.IsSeen;
                view.Follow(room.Place.Position, 1, 1);
                if (room.Place.Position != before)
                {
                    _moved++;
                }
            }
        }
    }

    private MarkerHandle Add(Entity target, float height, Vector3 point, ViewModel model)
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
        }

        ref Room room = ref _rooms[index];
        room.Target = target;
        room.Height = height;
        room.Point = point;
        room.Kept = false;
        room.Place = default;
        room.ActiveAt = _count;

        // Unseen until it has a place.
        View view = _screen.Show(model, ViewOrders.Markers);
        view.IsVisible = false;
        _views[index] = view;
        _active[_count] = index;
        _count++;
        return new MarkerHandle(index, room.Generation);
    }

    private void Free(int index)
    {
        _screen.Close(_views[index]!);
        _views[index] = null;
        ref Room room = ref _rooms[index];
        int at = room.ActiveAt;
        int last = _active[_count - 1];
        _active[at] = last;
        _rooms[last].ActiveAt = at;
        _count--;
        room.ActiveAt = -1;
        room.Generation++;
        room.Target = Entity.None;
        _free[_freeCount] = index;
        _freeCount++;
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

    private void Grow(int needed)
    {
        if (needed <= _rooms.Length)
        {
            return;
        }

        int size = _rooms.Length * 2;
        Array.Resize(ref _rooms, size);
        Array.Resize(ref _views, size);
        Array.Resize(ref _active, size);
        Array.Resize(ref _free, size);
    }

    /// <summary>One marker's room: what it follows and where it was last placed.</summary>
    private struct Room
    {
        public Entity Target;
        public Vector3 Point;
        public float Height;
        public MarkerPlace Place;
        public int Generation;
        public int ActiveAt;
        public bool Kept;
    }
}
