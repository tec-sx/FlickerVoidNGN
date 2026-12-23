using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Extensions.Architect.Seeing;

/// <summary>
/// The room a building takes, in its own space: the outlines of each storey's floors, its rooms' boxes and the box round all of it with
/// its roofs. Who asks which storey a place is on asks this.
/// </summary>
internal sealed class BuildingSpace
{
    // A floor is stood on from a little under it, and one going up or down belongs to the storey he came from for the first steps.
    private const float Under = 0.3f;
    private const float Leaving = 0.6f;

    // What hangs out over the walls: eaves, sills, open leaves.
    private const float Around = 1.2f;

    private readonly List<Vector2[]> _outlines = new List<Vector2[]>();
    private readonly List<int> _outlineStoreys = new List<int>();
    private readonly List<RoomPlace> _rooms = new List<RoomPlace>();
    private readonly List<float> _levels = new List<float>();
    private readonly List<float> _heights = new List<float>();

    public Vector3 Min { get; private set; }

    public Vector3 Max { get; private set; }

    public void Begin()
    {
        _outlines.Clear();
        _outlineStoreys.Clear();
        _rooms.Clear();
        _levels.Clear();
        _heights.Clear();
        Min = new Vector3(float.MaxValue);
        Max = new Vector3(float.MinValue);
    }

    public void AddStorey(PlanStorey storey, List<Vector2[]> outlines)
    {
        int index = _levels.Count;
        _levels.Add(storey.Level);
        _heights.Add(storey.Height);
        for (int i = 0; i < outlines.Count; i++)
        {
            Vector2 min;
            Vector2 max;
            PlanGeometry.GetBounds(outlines[i], out min, out max);
            Vector3 low = new Vector3(min.X - Around, storey.Level - 1, min.Y - Around);
            Vector3 high = new Vector3(max.X + Around, storey.Level + storey.Height, max.Y + Around);
            Min = Vector3.Min(Min, low);
            Max = Vector3.Max(Max, high);
            _outlines.Add(outlines[i]);
            _outlineStoreys.Add(index);
        }
    }

    public void AddRoom(in RoomPlace room)
    {
        _rooms.Add(room);
    }

    /// <summary>Takes a roof into the box, up to its ridge.</summary>
    public void AddRoof(float highest)
    {
        Vector3 max = Max;
        max.Y = MathF.Max(max.Y, highest);
        Max = max;
    }

    /// <summary>The number of the storey a place in the building is on, or -1 for a place outside; <paramref name="last"/> is where he was, or -1.</summary>
    public int FindStorey(Vector3 place, int last)
    {
        if (Vector3.Max(place, Min) != place || Vector3.Min(place, Max) != place)
        {
            return -1;
        }

        Vector2 at = new Vector2(place.X, place.Z);
        int found = -1;
        for (int i = 0; i < _outlines.Count; i++)
        {
            int storey = _outlineStoreys[i];
            float under = Under;
            if (storey == last)
            {
                under = Leaving;
            }

            if (storey > found && place.Y >= _levels[storey] - under && PlanGeometry.Contains(_outlines[i], at))
            {
                found = storey;
            }
        }

        // On the roof of a lower wing one is outside.
        if (found >= 0 && place.Y > _levels[found] + _heights[found] + Under)
        {
            return -1;
        }

        return found;
    }

    /// <summary>How high the building is seen whole for who stands at a height on a storey: to its ceiling, and over his head while he climbs.</summary>
    public float GetTop(int storey, float height, float headroom)
    {
        float ceiling = _levels[storey] + _heights[storey] - 0.01f;
        return MathF.Max(ceiling, height + headroom);
    }

    /// <summary>The height of the storey's floor, and the box round all of its rooms; false for one without a room.</summary>
    public bool TryFindRooms(int storey, out float floor, out Vector3 min, out Vector3 max)
    {
        floor = _levels[storey];
        min = new Vector3(float.MaxValue);
        max = new Vector3(float.MinValue);
        bool found = false;
        for (int i = 0; i < _rooms.Count; i++)
        {
            if (_rooms[i].Storey == storey)
            {
                min = Vector3.Min(min, _rooms[i].Min);
                max = Vector3.Max(max, _rooms[i].Max);
                found = true;
            }
        }

        return found;
    }

    /// <summary>The smallest room of the storey round a place.</summary>
    public bool TryFindRoom(int storey, Vector3 place, out RoomPlace room)
    {
        room = new RoomPlace();
        float smallest = float.MaxValue;
        for (int i = 0; i < _rooms.Count; i++)
        {
            RoomPlace other = _rooms[i];
            if (other.Storey != storey || place.X < other.Min.X || place.X > other.Max.X || place.Z < other.Min.Z || place.Z > other.Max.Z)
            {
                continue;
            }

            float size = (other.Max.X - other.Min.X) * (other.Max.Z - other.Min.Z);
            if (size < smallest)
            {
                smallest = size;
                room = other;
            }
        }

        return smallest < float.MaxValue;
    }
}
