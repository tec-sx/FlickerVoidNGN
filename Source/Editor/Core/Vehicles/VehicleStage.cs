using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Creations;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Vehicles;

/// <summary>
/// The vehicle a creator makes, on the workshop's ground: its wheels, the middle of its mass and its seats are handles in the view, its
/// parts are chosen by a click, and it is driven round where it stands and put back as it was.
/// </summary>
public sealed class VehicleStage : CreationStage
{
    /// <summary>The path the stage's scene is shown under; no file has it.</summary>
    public const string ScenePath = "Editor/Vehicle/Stage.slscene";

    private const string GroundMaterial = "Engine/Rendering/Materials/Concrete.slmat";
    private const float GroundSize = 400;

    // How near a click must be to a handle, in pixels.
    private const float Near = 14;

    // How far the mouse goes before a wheel's drag is one along the vehicle or one across it.
    private const float Settles = 6;

    private const float MeasuredSpeed = 50 / VehicleFigures.KilometresAnHour;
    private const float Standing = 0.2f;

    private static readonly EntityId RootId = new EntityId(0x5E1EC7ED00000301);
    private static readonly EntityId GroundId = new EntityId(0x5E1EC7ED00000302);
    private static readonly EntityId DriverId = new EntityId(0x5E1EC7ED00000303);
    private static readonly EntityId LampId = new EntityId(0x5E1EC7ED00000304);

    private static readonly Vector4 Chosen = EditorIcons.SelectedColor;
    private static readonly Vector4 Hovered = new Vector4(1, 0.9f, 0.5f, 1);
    private static readonly Vector4 Quiet = new Vector4(1, 0.93f, 0.8f, 0.5f);
    private static readonly Vector4 Steered = new Vector4(0.5f, 0.72f, 1, 0.8f);

    private readonly IVehicleEditing _editing;
    private VehicleHandle _hovered;
    private VehicleHandle _held;
    private Vector2 _pressed;
    private Vector3 _grip;
    private bool _across;
    private bool _settled;
    private bool _driving;
    private VehicleReading _reading;
    private TimeSpan _now;
    private float _timed;
    private float _brakedFrom;
    private Vector3 _brakedAt;

    public VehicleStage(EditorScene scene, EditorCamera camera, string path, UndoHistory history, Func<bool> save, IVehicleEditing editing)
        : base(scene, camera, ScenePath, path, history, save)
    {
        _editing = editing;
        Keys.Changed += TellKeys;
        Show();
    }

    /// <summary>Raised when a test drive starts, ends or measured something, and when its keys changed.</summary>
    public event Action? DriveChanged;

    /// <summary>The editor's key bindings, with those of a test drive (<see cref="VehicleDriveKeys"/>).</summary>
    public KeyBindings Keys
    {
        get { return Scene.Tools.Bindings; }
    }

    public bool IsDriving
    {
        get { return _driving; }
    }

    public VehicleReading Reading
    {
        get { return _reading; }
    }

    /// <summary>Whether it can be driven here: on wheels, with a seat that drives.</summary>
    public bool CanDrive
    {
        get { return _editing.File.Boat is null && _editing.File.Wheels.Count > 0 && _editing.File.FindDrivingSeat() >= 0; }
    }

    public override void GetBounds(out Vector3 low, out Vector3 high)
    {
        VehicleFile file = _editing.File;
        Vector2 rear;
        Vector2 front;
        VehicleReshape.GetSide(file, out rear, out front);
        float half = VehicleReshape.GetWidth(file) / 2;
        low = new Vector3(-half, 0, rear.X);
        high = new Vector3(half, front.Y, front.X);
    }

    /// <summary>Drives it with the keys of <see cref="VehicleDriveKeys"/> from where it stands, the view going along, or ends that and puts it back.</summary>
    public void Drive(bool drives)
    {
        Entity vehicle;
        VehicleTable? vehicles = FindVehicle(out vehicle);
        if (drives == _driving || (drives && (vehicles is null || !CanDrive)))
        {
            return;
        }

        _driving = drives;
        Scene.View.IsRunning = drives;
        if (drives)
        {
            _reading = new VehicleReading();
            _now = Scene.Game.Engine.Time.Total;
            _timed = 0;
            _brakedFrom = 0;
            Entity driver = Scene.Game.Names.Find(DriverId);
            int seat = vehicles!.Seats.FindDrivingSeat(vehicle);
            vehicles.Seats.Seat(vehicle, seat, driver);
        }
        else
        {
            Scene.ShowAgain();
            Vector3 low;
            Vector3 high;
            GetBounds(out low, out high);
            Camera.LookAt((low + high) / 2, Camera.Yaw, Camera.Pitch, Camera.PivotDistance);
        }

        DriveChanged?.Invoke();
    }

    public override bool KeyPressed(ViewportKey key, ChordModifiers modifiers)
    {
        if (modifiers != ChordModifiers.None)
        {
            return false;
        }

        if (_driving)
        {
            if (key == ViewportKey.Escape)
            {
                Drive(false);
            }

            return true;
        }

        if (CanDrive && Keys.Is(VehicleDriveKeys.Start, key, ChordModifiers.None))
        {
            Drive(true);
            return true;
        }

        return false;
    }

    public override void Advance(in ViewportInput input, float seconds)
    {
        Entity vehicle;
        VehicleTable? vehicles = FindVehicle(out vehicle);
        if (!_driving || vehicles is null)
        {
            return;
        }

        VehicleControls controls = new VehicleControls();
        KeyBindings keys = Keys;
        controls.Throttle = VehicleDriveKeys.Read(keys, VehicleDriveKeys.Forward, in input) - VehicleDriveKeys.Read(keys, VehicleDriveKeys.Back, in input);
        controls.Steer = VehicleDriveKeys.Read(keys, VehicleDriveKeys.Right, in input) - VehicleDriveKeys.Read(keys, VehicleDriveKeys.Left, in input);
        controls.HandBrake = VehicleDriveKeys.Read(keys, VehicleDriveKeys.HandBrake, in input);
        vehicles.SetControls(vehicle, in controls);
        Vector3 place = Scene.Game.Transforms.GetWorldPosition(vehicle);

        // By the game's clock, which falls behind the room's where frames are slow.
        TimeSpan now = Scene.Game.Engine.Time.Total;
        TimeSpan passed = now - _now;
        _now = now;
        Measure(vehicles.GetSpeed(vehicle), place, controls.Throttle, (float)passed.TotalSeconds);
        Vector3 pivot = place + new Vector3(0, 0.6f, 0);
        Camera.LookAt(pivot, Camera.Yaw, Camera.Pitch, Camera.PivotDistance);
    }

    public override void PointerPressed(Vector2 pixel, int width, int height)
    {
        if (_driving)
        {
            return;
        }

        VehicleHandle handle = FindHandle(pixel, width, height);
        if (handle.Type == VehicleHandleType.None)
        {
            _editing.Choose(FindPart(pixel, width, height));
            return;
        }

        _editing.Choose(handle.GetId(_editing.File));
        _held = handle;
        _pressed = pixel;
        _settled = handle.Type != VehicleHandleType.Wheel;
        _across = false;
        Vector3 place = handle.GetPlace(_editing.File);
        Vector3 hit;
        if (!TryFindPoint(in handle, pixel, width, height, out hit))
        {
            _held = default;
            return;
        }

        _grip = place - hit;
        History.BeginGroup("Drag " + handle.GetId(_editing.File));
    }

    public override void PointerMoved(Vector2 pixel, int width, int height)
    {
        if (_held.Type == VehicleHandleType.None)
        {
            _hovered = default;
            if (!_driving)
            {
                _hovered = FindHandle(pixel, width, height);
            }

            return;
        }

        Vector3 hit;
        if (!TryFindPoint(in _held, pixel, width, height, out hit))
        {
            return;
        }

        VehicleFile file = _editing.File;
        Vector3 wanted = hit + _grip;
        if (!_settled)
        {
            if (Vector2.Distance(pixel, _pressed) < Settles)
            {
                return;
            }

            Vector3 way = wanted - _held.GetPlace(file);
            _across = MathF.Abs(way.X) > MathF.Abs(way.Z);
            _settled = true;
        }

        _held.Move(file, wanted, _across);
        _editing.Keep();
    }

    public override void PointerLeft()
    {
        _hovered = default;
    }

    public override void PointerReleased()
    {
        if (_held.Type != VehicleHandleType.None)
        {
            _held = default;
            History.EndGroup();
        }
    }

    public override void Draw(OverlayBuilder overlay)
    {
        if (_driving)
        {
            return;
        }

        VehicleFile file = _editing.File;
        float radius = file.Wheels.Radius;
        VehicleAxle[] axles = file.Wheels.Axles;
        for (int i = 0; i < axles.Length; i++)
        {
            float half = axles[i].HalfTrack + (file.Wheels.Width / 2);
            Vector3 left = new Vector3(half, radius, axles[i].Z);
            Vector3 right = new Vector3(-half, radius, axles[i].Z);
            Vector4 color = GetColor(VehicleHandleType.Wheel, i, VehicleHandle.GetAxleId(i));
            overlay.AddLine(left, right, color, 1.5f);
            overlay.AddCircle(left, Vector3.UnitX, radius, color, 2);
            overlay.AddCircle(right, Vector3.UnitX, radius, color, 2);
            overlay.AddDot(left, 4, color);
            overlay.AddDot(right, 4, color);
            if (axles[i].Steer > 0)
            {
                DrawSteering(overlay, left, axles[i].Steer, radius);
                DrawSteering(overlay, right, axles[i].Steer, radius);
            }
        }

        Vector4 middle = GetColor(VehicleHandleType.Mass, 0, VehicleHandle.MassId);
        overlay.AddDot(file.CenterOfMass, 5, middle);
        overlay.AddCircle(file.CenterOfMass, Vector3.UnitX, 0.09f, middle, 1.5f);
        Vector3 under = new Vector3(file.CenterOfMass.X, 0, file.CenterOfMass.Z);
        overlay.AddDashedLine(file.CenterOfMass, under, middle, 1);
        for (int i = 0; i < file.Seats.Length; i++)
        {
            DrawSeat(overlay, in file.Seats[i], GetColor(VehicleHandleType.Seat, i, VehicleHandle.GetSeatId(in file.Seats[i])));
        }

        int part = file.FindPart(_editing.ChosenId);
        if (part >= 0)
        {
            Bounds box = GetBox(in file.Parts[part]);
            overlay.AddBox(box.Min, box.Max, Matrix4x4.Identity, Chosen, 1.5f);
        }
    }

    public override void Dispose()
    {
        Keys.Changed -= TellKeys;
        PointerReleased();
        _driving = false;
        Scene.View.IsRunning = false;
        base.Dispose();
    }

    protected override void WriteEntities(JsonArray entities)
    {
        JsonObject ground = new JsonObject();
        ground["box"] = new JsonArray(GroundSize, 1, GroundSize);
        ground["material"] = GroundMaterial;
        ground["obstacle"] = false;
        Vector3 under = new Vector3(0, -1, 0);
        AddEntity(entities, GroundId, "Ground", under, "solid", ground);
        JsonObject vehicle = new JsonObject();
        vehicle["file"] = Path;
        AddEntity(entities, RootId, "Vehicle", Vector3.Zero, VehicleKind.Key, vehicle);
        Vector3 behind = new Vector3(0, 0, -20);
        AddEntity(entities, DriverId, "Driver", behind, null, null);

        // A second light from above and before it, so its form reads and it throws a shadow on the ground.
        JsonObject lamp = new JsonObject();
        lamp["range"] = 24;
        lamp["intensity"] = 26;
        lamp["castsShadows"] = true;
        Vector3 above = new Vector3(3.5f, 6, 4);
        AddEntity(entities, LampId, "Lamp", above, "pointLight", lamp);
    }

    private static void AddEntity(JsonArray entities, EntityId id, string name, Vector3 position, string? kind, JsonObject? row)
    {
        JsonObject place = new JsonObject();
        place["position"] = new JsonArray(position.X, position.Y, position.Z);
        JsonObject entity = new JsonObject();
        entity["id"] = id.ToString();
        entity["name"] = name;
        entity["transform"] = place;
        if (kind is not null)
        {
            entity[kind] = row;
        }

        entities.Add(entity);
    }

    private void TellKeys()
    {
        DriveChanged?.Invoke();
    }

    private static void DrawSteering(OverlayBuilder overlay, Vector3 wheel, float steer, float radius)
    {
        const int Steps = 8;
        float reach = radius * 1.6f;
        float most = float.DegreesToRadians(steer);
        Vector3 ground = new Vector3(wheel.X, 0.02f, wheel.Z);
        Vector3 before = ground;
        for (int i = 0; i <= Steps; i++)
        {
            float angle = most * ((2f * i / Steps) - 1);
            Vector3 point = ground + (new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle)) * reach);
            overlay.AddLine(before, point, Steered, 1.5f);
            before = point;
        }

        overlay.AddLine(before, ground, Steered, 1.5f);
    }

    private static void DrawSeat(OverlayBuilder overlay, in VehicleSeat seat, Vector4 color)
    {
        Vector3 low = seat.Sit - new Vector3(0.2f, 0.12f, 0);
        Vector3 high = seat.Sit + new Vector3(0.2f, 0, 0.4f);
        overlay.AddBox(low, high, Matrix4x4.Identity, color, 1.5f);
        if (color == Quiet)
        {
            return;
        }

        float lean = float.DegreesToRadians(seat.Lean);
        Vector3 back = new Vector3(0, 0.6f * MathF.Cos(lean), -0.6f * MathF.Sin(lean));
        Vector3 side = new Vector3(0.2f, 0, 0);
        overlay.AddLine(seat.Sit - side, seat.Sit + back - side, color, 1.5f);
        overlay.AddLine(seat.Sit + side, seat.Sit + back + side, color, 1.5f);
        overlay.AddLine(seat.Sit + back - side, seat.Sit + back + side, color, 1.5f);
        if (color == Chosen)
        {
            Vector3 stand = new Vector3(seat.Stand.X, 0.02f, seat.Stand.Z);
            Vector3 sits = new Vector3(seat.Sit.X, 0.02f, seat.Sit.Z);
            overlay.AddCircle(stand, Vector3.UnitY, 0.22f, color, 2);
            overlay.AddDashedLine(stand, sits, color, 1.5f);
        }
    }

    /// <summary>The box round a part as it stands, both sides of the vehicle for one that has a twin.</summary>
    private static Bounds GetBox(in VehiclePart part)
    {
        Bounds box = Bounds.Empty;
        Span<Vector2> outline = stackalloc Vector2[VehiclePiece.MostPoints];
        for (int i = 0; i < part.Pieces.Length; i++)
        {
            ref readonly VehiclePiece piece = ref part.Pieces[i];
            int count = VehicleReshape.WriteOutline(in piece, outline);
            float half = VehicleReshape.GetWidth(in piece) / 2;
            for (int point = 0; point < count; point++)
            {
                Vector3 right = new Vector3(piece.Position.X - half, outline[point].Y, outline[point].X);
                Vector3 left = new Vector3(piece.Position.X + half, right.Y, right.Z);
                box = box.Include(right);
                box = box.Include(left);
                if (piece.Mirror)
                {
                    Vector3 twin = new Vector3(-left.X, right.Y, right.Z);
                    box = box.Include(twin);
                    twin.X = -right.X;
                    box = box.Include(twin);
                }
            }
        }

        return box;
    }

    private Vector4 GetColor(VehicleHandleType type, int index, string id)
    {
        if (string.Equals(_editing.ChosenId, id, StringComparison.Ordinal))
        {
            return Chosen;
        }

        if (_hovered.Type == type && _hovered.Index == index)
        {
            return Hovered;
        }

        return Quiet;
    }

    private void Measure(float speed, Vector3 place, float throttle, float seconds)
    {
        float before = _reading.Speed / VehicleFigures.KilometresAnHour;
        _reading.Speed = speed * VehicleFigures.KilometresAnHour;
        if (MathF.Abs(speed) < Standing)
        {
            if (_brakedFrom > 0)
            {
                _reading.Metres = Vector3.Distance(place, _brakedAt);
            }

            _timed = 0;
            _brakedFrom = 0;
        }

        if (throttle > 0 && speed < MeasuredSpeed)
        {
            _timed += seconds;
        }

        if (before < MeasuredSpeed && speed >= MeasuredSpeed && _timed > 0)
        {
            _reading.Seconds = _timed;
        }

        if (before >= MeasuredSpeed && speed < MeasuredSpeed && throttle < 0)
        {
            _brakedFrom = before;
            _brakedAt = place;
        }

        DriveChanged?.Invoke();
    }

    private VehicleHandle FindHandle(Vector2 pixel, int width, int height)
    {
        VehicleFile file = _editing.File;
        VehicleHandle nearest = default;
        float least = Near;
        for (int i = 0; i < VehicleHandle.GetCount(file); i++)
        {
            VehicleHandle handle = VehicleHandle.Get(file, i);
            Vector2 at = Camera.Project(handle.GetPlace(file), width, height);
            float distance = Vector2.Distance(at, pixel);
            if (distance < least)
            {
                least = distance;
                nearest = handle;
            }
        }

        return nearest;
    }

    // The smallest box the ray meets, so a door is chosen before the body it is in.
    private string FindPart(Vector2 pixel, int width, int height)
    {
        Ray ray = Camera.GetRay(pixel, width, height);
        VehiclePart[] parts = _editing.File.Parts;
        string found = string.Empty;
        float least = float.MaxValue;
        for (int i = 0; i < parts.Length; i++)
        {
            Bounds box = GetBox(in parts[i]);
            float distance;
            if (!ray.IntersectBox(box.Min, box.Max, out distance))
            {
                continue;
            }

            Vector3 size = box.Max - box.Min;
            float room = size.X * size.Y * size.Z;
            if (room < least)
            {
                least = room;
                found = parts[i].Id;
            }
        }

        return found;
    }

    // Where the mouse is on the level the handle moves over: the ground's for a wheel and a seat, the vehicle's middle for its mass.
    private bool TryFindPoint(in VehicleHandle handle, Vector2 pixel, int width, int height, out Vector3 point)
    {
        Ray ray = Camera.GetRay(pixel, width, height);
        Vector3 normal = Vector3.UnitY;
        if (handle.Type == VehicleHandleType.Mass)
        {
            normal = Vector3.UnitX;
        }

        return ray.IntersectPlane(handle.GetPlace(_editing.File), normal, out point);
    }

    private VehicleTable? FindVehicle(out Entity vehicle)
    {
        vehicle = Scene.Game.Names.Find(RootId);
        VehiclesExtension? extension;
        if (!Scene.Game.Modules.TryGet(out extension) || extension is null || vehicle.IsNone || !extension.Vehicles.Has(vehicle))
        {
            return null;
        }

        return extension.Vehicles;
    }
}
