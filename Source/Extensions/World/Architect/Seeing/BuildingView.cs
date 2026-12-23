using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Extensions.Architect.Seeing;

/// <summary>
/// The building somebody is in, opened to the camera: its roof and the storeys over him, and what stands before his room. The height it
/// is cut at and the room's box move with him at a walk's pace, never at once, and rest where they arrive: the house closes from the
/// opening's edge as he leaves. Only the picture is cut; shadows, light, bodies and paths keep the whole house.
/// </summary>
public sealed class BuildingView
{
    private const float Speed = 6;
    private const float MuteSpeed = 2;
    private const float SoftSpeed = 2;

    // How much of the house thins out at once while the height moves, in metres.
    private const float MostSoft = 0.6f;

    // Room over a climber's feet that stays, so a stair's upper steps and his head are not cut before he is up.
    private const float Headroom = 2.2f;

    private readonly Game _game;
    private readonly BuildingTable _buildings;
    private float _top;
    private float _soft;
    private float _muted;
    private bool _opensRoom;
    private bool _isHeld;
    private Vector3 _roomMin;
    private Vector3 _roomMax;

    public BuildingView(Game game, BuildingTable buildings)
    {
        _game = game;
        _buildings = buildings;
    }

    /// <summary>Whom the buildings open for, the player as a rule; <see cref="Entity.None"/> leaves them closed.</summary>
    public Entity Viewer { get; set; }

    /// <summary>The building that is open or still closing, or <see cref="Entity.None"/>.</summary>
    public Entity Building { get; private set; }

    /// <summary>The number of the storey the viewer is on in <see cref="Building"/>, from the lowest; -1 while it closes after him.</summary>
    public int Storey { get; private set; } = -1;

    /// <summary>Whether a place is cut out of the picture with the storeys over the viewer, so that a click passes through it.</summary>
    public bool IsUnseen(Vector3 place)
    {
        Cutaway cut = _game.Lighting.Indoors.Cutaway;
        if (!cut.OpensHouse || place.Y <= cut.Top)
        {
            return false;
        }

        Vector3 within = IndoorVolumes.ToBox(cut.Turn, place);
        return Vector3.Max(within, cut.HouseMin) == within && Vector3.Min(within, cut.HouseMax) == within;
    }

    /// <summary>Opens the building at once for somebody on the storey and holds it so, whoever the viewer is; <see cref="Entity.None"/> lets it go.</summary>
    public void Show(Entity building, int storey)
    {
        _isHeld = !building.IsNone;
        if (!_isHeld)
        {
            Building = Entity.None;
            _game.Lighting.Indoors.Cutaway = new Cutaway();
            return;
        }

        Building = building;
        Storey = storey;
        BuildingSpace space = _buildings.GetSpace(building);
        float floor;
        _opensRoom = space.TryFindRooms(storey, out floor, out _roomMin, out _roomMax);
        _top = MathF.Min(space.Max.Y, space.GetTop(storey, floor, Headroom));
        _soft = 0;
        _muted = 0;
        Vector3 position = _game.Transforms.GetWorldPosition(building);
        Quaternion rotation = _game.Transforms.GetWorldRotation(building);
        Write(position, rotation);
    }

    internal void Update(float seconds)
    {
        if (_isHeld)
        {
            return;
        }

        Vector3 place = Vector3.Zero;
        Entity inside = Entity.None;
        int storey = -1;
        if (_game.Entities.IsAlive(Viewer))
        {
            place = GetFeet(Viewer);
            inside = _buildings.FindInside(place, Building, Storey, out storey);
        }

        if (!_buildings.Has(Building))
        {
            Building = Entity.None;
        }

        if (Building.IsNone)
        {
            if (inside.IsNone)
            {
                Storey = -1;
                _game.Lighting.Indoors.Cutaway = new Cutaway();
                return;
            }

            Building = inside;
            BuildingSpace entered = _buildings.GetSpace(inside);
            _top = entered.Max.Y;
            _soft = 0;
            _muted = 0;
            _opensRoom = false;
        }

        // One house closes before the next one opens.
        Storey = -1;
        if (inside == Building)
        {
            Storey = storey;
        }

        Vector3 position = _game.Transforms.GetWorldPosition(Building);
        Quaternion rotation = _game.Transforms.GetWorldRotation(Building);
        Quaternion back = Quaternion.Conjugate(rotation);
        Vector3 local = Vector3.Transform(place - position, back);
        Move(_buildings.GetSpace(Building), local, seconds);
        Write(position, rotation);
    }

    private Vector3 GetFeet(Entity entity)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(entity))
        {
            return movers.GetGround(entity);
        }

        return _game.Transforms.GetWorldPosition(entity);
    }

    private void Move(BuildingSpace space, Vector3 place, float seconds)
    {
        float step = Speed * seconds;
        float top = space.Max.Y;
        float muted = 0;
        bool hasRoom = false;
        RoomPlace room = new RoomPlace();
        if (Storey >= 0)
        {
            top = MathF.Min(top, space.GetTop(Storey, place.Y, Headroom));
            hasRoom = space.TryFindRoom(Storey, place, out room);
        }

        float soft = 0;
        if (_top != top)
        {
            soft = MostSoft;
        }

        _top = Approach(_top, top, step);
        _soft = Approach(_soft, soft, SoftSpeed * seconds);
        if (hasRoom)
        {
            if (!_opensRoom)
            {
                _opensRoom = true;
                _roomMin = Vector3.Clamp(place, room.Min, room.Max);
                _roomMax = _roomMin;
            }

            muted = room.OutsideMuted;
            _roomMin = Approach(_roomMin, room.Min, step);
            _roomMax = Approach(_roomMax, room.Max, step);
        }
        else if (_opensRoom && Storey < 0)
        {
            Vector3 middle = (_roomMin + _roomMax) / 2;
            _roomMin = Approach(_roomMin, middle, step);
            _roomMax = Approach(_roomMax, middle, step);
            _opensRoom = _roomMin != _roomMax;
        }
        else if (_opensRoom)
        {
            muted = _muted;
        }

        _muted = Approach(_muted, muted, MuteSpeed * seconds);
        if (Storey < 0 && !_opensRoom && _top == top && _muted == 0)
        {
            Building = Entity.None;
        }
    }

    private void Write(Vector3 position, Quaternion rotation)
    {
        Cutaway cut = new Cutaway();
        if (!Building.IsNone)
        {
            BuildingSpace space = _buildings.GetSpace(Building);
            cut.OpensHouse = true;
            cut.Top = position.Y + _top;
            cut.Soft = _soft;
            WriteBox(position, rotation, space.Min, space.Max, out cut.HouseMin, out cut.HouseMax, out cut.Turn);
            if (_opensRoom)
            {
                cut.OpensRoom = true;
                cut.OutsideMuted = _muted;
                WriteBox(position, rotation, _roomMin, _roomMax, out cut.RoomMin, out cut.RoomMax, out cut.Turn);
            }
        }

        _game.Lighting.Indoors.Cutaway = cut;
    }

    private static void WriteBox(Vector3 position, Quaternion rotation, Vector3 min, Vector3 max, out Vector3 worldMin, out Vector3 worldMax, out float turn)
    {
        Vector3 middle = Vector3.Transform((min + max) / 2, rotation);
        IndoorTable.FindBox(position + middle, rotation, (max - min) / 2, out worldMin, out worldMax, out turn);
    }

    private static float Approach(float value, float target, float step)
    {
        float way = Math.Clamp(target - value, -step, step);
        if (MathF.Abs(target - value) <= step)
        {
            return target;
        }

        return value + way;
    }

    private static Vector3 Approach(Vector3 value, Vector3 target, float step)
    {
        float x = Approach(value.X, target.X, step);
        float y = Approach(value.Y, target.Y, step);
        float z = Approach(value.Z, target.Z, step);
        return new Vector3(x, y, z);
    }
}
