using System.Numerics;
using System.Text;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Cameras;
using FlickerVoid.EditorLegacy.Core.Creators;
using FlickerVoid.EditorLegacy.Core.Meshes.Doors;
using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EditorLegacy.Core.Tests.Scenes;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Runtime.Solids;
using FlickerVoid.EngineLegacy.Vehicles;
using FlickerVoid.EngineLegacy.Vehicles.Serialization;

namespace FlickerVoid.EditorLegacy.Core.Tests.Creators;

/// <summary>
/// Opens a street with two vans of one car file, Van at the origin and Van 2 ten metres along X, and a crate greybox, under a
/// camera looking at the origin in a 640x480 viewport; the creator's file history and saves are counted here.
/// </summary>
internal sealed class CreatorModeTestsBuilder : IDisposable
{
    public const int Width = 640;
    public const int Height = 480;
    public const string File = "Vans/Van.fvvehicle";

    private const string Street = """
        { "entities": [
          { "name": "Van", "components": { "transform": {}, "vehicle": { "file": "Vans/Van.fvvehicle" } } },
          { "name": "Van 2", "components": { "transform": { "position": [10, 0, 0] }, "vehicle": { "file": "Vans/Van.fvvehicle" } } },
          { "name": "Crate", "components": { "transform": { "position": [-4, 0, 0] }, "greybox": { "size": [1, 1, 1] } } }
        ] }
        """;

    private readonly EditorSceneTestsBuilder _scene = new();
    private VehicleFile _car = VehicleFile.Create(VehicleType.Car);

    public CreatorModeTestsBuilder()
    {
        string json = Serialize(_car);
        _scene.WithFile(File, json).WithScene("Street.fvscene", Street).Open("Street.fvscene");
        Camera.LookAt(Vector3.Zero, yaw: 0.6f, pitch: -0.4f, distance: 8);
    }

    public EditorScene Scene => _scene.Scene;

    public World World => Scene.Game.World;

    public CreationParts Parts => Scene.Game.Services.GetService<CreationParts>()!;

    public EditorCamera Camera { get; } = new();

    public UndoHistory FileHistory { get; } = new();

    public int Saves { get; private set; }

    public Entity Find(string name) => Scene.Find(name)!.Value;

    public CreatorMode EnterInPlace(string name)
    {
        Entity placed = Find(name);
        return CreatorMode.InPlace(Scene, Camera, placed, FileHistory, Save, FindMesh, ApplyMesh, IsMirrored, SetMirror);
    }

    public CreatorMode EnterPiece(string name)
    {
        Entity piece = Find(name);
        return CreatorMode.Piece(Scene, Camera, piece);
    }

    public CreatorMode EnterAlone()
    {
        Vehicle vehicle = new() { File = File };
        CreatorMode mode = CreatorMode.Alone(Scene, Camera, vehicle, FileHistory, Save, FindMesh, ApplyMesh, IsMirrored, SetMirror);
        mode.Doors = new CarDoors(this);
        return mode;
    }

    /// <summary>Writes the car file again with the wheel count, as the creator's panel would.</summary>
    public void WriteWheels(int count)
    {
        VehicleFile car = VehicleFile.Create(VehicleType.Car);
        car.SetWheelCount(count);
        string json = Serialize(car);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        Scene.Content.Write(File, bytes);
    }

    /// <summary>Writes a new car file with new meshes, as saving the file again does.</summary>
    public void ReplaceCar()
    {
        _car = VehicleFile.Create(VehicleType.Car);
        string json = Serialize(_car);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        Scene.Content.Write(File, bytes);
    }

    /// <summary>The mesh of the car's part, as the creator's panel would give it.</summary>
    public SolidMesh? FindMesh(string id)
    {
        foreach ((string partId, SolidPart part) in _car.GetParts())
        {
            if (partId == id)
            {
                return part.Mesh;
            }
        }

        return null;
    }

    /// <summary>The mesh edits the creator reports, one per call.</summary>
    public List<string> MeshEdits { get; } = [];

    /// <summary>Puts the mesh in the car's part and writes the file, as the creator's panel would.</summary>
    public void ApplyMesh(string id, SolidMesh mesh)
    {
        foreach ((string partId, SolidPart part) in _car.GetParts())
        {
            if (partId == id)
            {
                part.Mesh = mesh;
            }
        }

        MeshEdits.Add(id);
        string json = Serialize(_car);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        Scene.Content.Write(File, bytes);
    }

    /// <summary>The door tool's view of the car, writing the file after each change as the creator's panel would.</summary>
    public sealed class CarDoors(CreatorModeTestsBuilder builder) : IDoorHost
    {
        public bool IsAvailable => DoorFitter.IsAvailable;

        public bool IsWall(string partId) => builder.Find(partId, out SolidPart part) && part.Joint is null && part.Fit is null;

        public DoorFit? FindFit(string doorId) => builder.Find(doorId, out SolidPart part) ? part.Fit : null;

        public string? Place(DoorFit fit)
        {
            string? id = DoorFitter.Place(builder._car, fit);
            builder.Write();
            return id;
        }

        public bool Replace(string doorId, DoorFit fit)
        {
            builder.Find(doorId, out SolidPart part);
            part.Fit = fit;
            bool done = DoorFitter.Rebuild(builder._car);
            builder.Write();
            return done;
        }

        public bool Remove(string doorId)
        {
            bool done = DoorFitter.Remove(builder._car, doorId);
            builder.Write();
            return done;
        }
    }

    /// <summary>The car, for the door tests.</summary>
    public VehicleFile Car => _car;

    private bool Find(string id, out SolidPart found)
    {
        foreach ((string partId, SolidPart part) in _car.GetParts())
        {
            if (partId == id)
            {
                found = part;
                return true;
            }
        }

        found = null!;
        return false;
    }

    private void Write()
    {
        string json = Serialize(_car);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        Scene.Content.Write(File, bytes);
    }

    /// <summary>Whether the car's part has its mirror switch on.</summary>
    public bool IsMirrored(string id)
    {
        foreach ((string partId, SolidPart part) in _car.GetParts())
        {
            if (partId == id)
            {
                return part.Mirror;
            }
        }

        return false;
    }

    /// <summary>Sets the car's part's mirror switch and writes the file, as the creator's panel would.</summary>
    public void SetMirror(string id, bool on)
    {
        foreach ((string partId, SolidPart part) in _car.GetParts())
        {
            if (partId == id)
            {
                part.Mirror = on;
            }
        }

        string json = Serialize(_car);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        Scene.Content.Write(File, bytes);
    }

    public Vector2 PixelOf(Vector3 point) => Camera.Project(point, Width, Height);

    public void Dispose() => _scene.Dispose();

    private bool Save()
    {
        Saves++;
        return true;
    }

    private static string Serialize(VehicleFile vehicle) => JsonSerializer.Serialize(vehicle, VehiclesJsonContext.Default.VehicleFile);
}
