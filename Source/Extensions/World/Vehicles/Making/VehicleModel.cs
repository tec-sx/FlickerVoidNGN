using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>
/// What every vehicle of one file shares: the meshes and materials of its parts, its hull's shape and where its mass sits. Made with
/// the first of them and gone with the last. Pattern: Flyweight.
/// </summary>
internal sealed class VehicleModel
{
    public readonly VehicleFile File;
    public readonly ModelPart[] Parts;
    public readonly ModelPart Wheel;

    /// <summary>Every lamp of every part.</summary>
    public readonly ModelLamp[] Lamps;
    public readonly VehicleSides Sides;

    /// <summary>The box round the hull, in the vehicle's space.</summary>
    public readonly Bounds Hull;
    public readonly ShapeHandle Shape;

    /// <summary>How far the file's centre of mass is from the shape's own.</summary>
    public readonly Vector3 CenterOffset;

    /// <summary>How the body pulls and stands, from the file.</summary>
    public readonly WheeledDescription Driving;

    /// <summary>From the front axle to the rear, left before right, and what each is called.</summary>
    public readonly WheelDescription[] Wheels;
    public readonly string[] WheelNames;

    /// <summary>The seat that drives, and the part that turns with the steering; -1 for none.</summary>
    public readonly int DrivingSeat;
    public readonly int SteeringPart = -1;

    /// <summary>Where it is reached and got into from: every helper, and each seat's places as <c>&lt;Seat&gt;.Stand</c>, <c>.Sit</c>, <c>.Handle</c>, <c>.Hand.Left</c> and <c>.Hand.Right</c>.</summary>
    public readonly ReachPoint Reach;
    public readonly ReachPlace[] Places;

    /// <summary>How many vehicles there are of it.</summary>
    public int Users;

    private readonly ShapeTable _shapes;
    private readonly Material?[] _materials;
    private readonly Material?[] _dented;
    private readonly Material?[] _lit;
    private readonly Material?[] _bright;

    /// <summary>The model of a file that has a hull; its meshes are made when a table for them is given.</summary>
    public VehicleModel(VehicleFile file, ShapeTable shapes, MeshTable? meshes, ResourceManager resources, VehicleLibrary library, PartMaker maker, int number)
    {
        File = file;
        _shapes = shapes;
        Shape = MakeHull(file, shapes);
        Hull = shapes.GetBounds(Shape);
        CenterOffset = file.CenterOfMass - shapes.GetCenterOfMass(Shape);
        Sides = new VehicleSides(in Hull);
        Driving = DescribeDrive(file.Drive);
        DrivingSeat = file.FindDrivingSeat();
        Wheels = DescribeWheels(file.Wheels, out WheelNames);
        _materials = new Material?[file.Materials.Length];
        _dented = new Material?[file.Materials.Length];
        _lit = new Material?[file.Materials.Length];
        _bright = new Material?[file.Materials.Length];
        if (meshes is not null)
        {
            LoadMaterials(resources, library);
        }

        string name = "Vehicle/" + number + "/";
        Parts = new ModelPart[file.Parts.Length];
        for (int i = 0; i < Parts.Length; i++)
        {
            VehiclePart part = file.Parts[i];
            Vector3? origin = null;
            if (part.Move.Type != VehicleMoveType.None)
            {
                origin = part.Move.Pivot;
            }

            if (part.Move.Type == VehicleMoveType.Steer && SteeringPart < 0)
            {
                SteeringPart = i;
            }

            Parts[i] = MakePart(maker, meshes, part.Pieces, origin, name + part.Id);
        }

        Lamps = GatherLamps(Parts);

        Wheel = MakePart(maker, meshes, file.Wheels.Pieces, Vector3.Zero, name + "wheel");
        Places = SeatPlaces.Make(file, Parts);
        Reach = SeatPlaces.GetReach(file, Parts, in Hull);
    }

    /// <summary>The material of a part's slot, as its side stands now and its lamp shines; null draws with the default one.</summary>
    public Material? GetMaterial(in LookSlot slot, bool isDented, LampGlowType glow)
    {
        if (slot.Material < 0)
        {
            return null;
        }

        Material? wanted = null;
        if (isDented)
        {
            wanted = _dented[slot.Material];
        }
        else if (glow == LampGlowType.Bright)
        {
            wanted = _bright[slot.Material];
        }

        if (wanted is null && !isDented && glow != LampGlowType.Dark)
        {
            wanted = _lit[slot.Material];
        }

        if (wanted is null)
        {
            wanted = _materials[slot.Material];
        }

        return wanted;
    }

    /// <summary>The shape the part falls as: the smallest convex one round it.</summary>
    public ShapeHandle GetLooseShape(int part)
    {
        ModelPart made = Parts[part];
        if (made.Loose.IsNone)
        {
            List<Vector3> points = new List<Vector3>();
            for (int i = 0; i < made.Solids.Length; i++)
            {
                points.AddRange(made.Solids[i].Points);
            }

            made.Loose = _shapes.AddHull(points.ToArray());
        }

        return made.Loose;
    }

    /// <summary>Lets go of the meshes and the shapes, once no vehicle is drawn with them; bodies keep a shape until they go.</summary>
    public void Release()
    {
        _shapes.Release(Shape);
        for (int i = 0; i < Parts.Length; i++)
        {
            Release(Parts[i]);
        }

        Release(Wheel);
    }

    private static ModelLamp[] GatherLamps(ModelPart[] parts)
    {
        List<ModelLamp> lamps = new List<ModelLamp>();
        for (int i = 0; i < parts.Length; i++)
        {
            for (int lamp = 0; lamp < parts[i].Lamps.Length; lamp++)
            {
                ModelLamp found = parts[i].Lamps[lamp];
                found.Part = i;
                lamps.Add(found);
            }
        }

        return lamps.ToArray();
    }

    private void Release(ModelPart part)
    {
        if (part.Mesh is not null)
        {
            part.Mesh.Dispose();
        }

        if (!part.Loose.IsNone)
        {
            _shapes.Release(part.Loose);
        }
    }

    private ModelPart MakePart(PartMaker maker, MeshTable? meshes, VehiclePiece[] pieces, Vector3? origin, string name)
    {
        ModelPart part = maker.Make(File, pieces, origin, in Sides);
        if (meshes is not null && part.Solids.Length > 0)
        {
            MeshData data = maker.MakeMesh(part);
            part.Mesh = meshes.Add(name, in data);
        }

        return part;
    }

    private static WheeledDescription DescribeDrive(VehicleDrive drive)
    {
        WheeledDescription description = WheeledDescription.Default;
        description.Torque = drive.Torque;
        description.IdleRpm = drive.Idle;
        description.RedlineRpm = drive.Redline;
        description.TopSpeed = drive.TopSpeed;
        description.Grip = drive.Grip;
        description.SlideGrip = drive.SlideGrip;
        description.AntiRoll = drive.AntiRoll;
        description.LeanAngle = float.DegreesToRadians(drive.Lean);
        description.TorqueCurve = drive.Curve;
        return description;
    }

    private static WheelDescription[] DescribeWheels(VehicleWheels wheels, out string[] names)
    {
        WheelDescription[] described = new WheelDescription[wheels.Count];
        names = new string[described.Length];
        int wheel = 0;
        for (int i = 0; i < wheels.Axles.Length; i++)
        {
            VehicleAxle axle = wheels.Axles[i];
            WheelDescription description = new WheelDescription();
            description.Position = new Vector3(axle.HalfTrack, wheels.Radius, axle.Z);
            description.Radius = wheels.Radius;
            description.Width = wheels.Width;
            description.Travel = axle.Travel;
            description.Frequency = axle.Frequency;
            description.Damping = axle.Damping;
            description.SteerAngle = float.DegreesToRadians(axle.Steer);
            description.BrakeTorque = axle.Brake;
            description.HandBrakeTorque = axle.HandBrake;
            description.Caster = float.DegreesToRadians(axle.Caster);
            description.Inertia = wheels.Inertia;
            description.Driven = axle.Driven;
            string name = "wheel." + (i + 1);
            described[wheel] = description;
            names[wheel] = name;
            wheel++;
            if (axle.WheelCount == 2)
            {
                names[wheel - 1] = name + "L";
                description.Position.X = -axle.HalfTrack;
                described[wheel] = description;
                names[wheel] = name + "R";
                wheel++;
            }
        }

        return described;
    }

    /// <summary>The box round a file's hull, without making anything of it.</summary>
    public static Bounds GetHullBounds(VehicleFile file)
    {
        Bounds bounds = Bounds.Empty;
        for (int i = 0; i < file.Hull.Length; i++)
        {
            Solid solid = PieceMaker.Make(in file.Hull[i]);
            bounds = bounds.Include(solid.GetBounds());
            if (file.Hull[i].Mirror)
            {
                Solid twin = PieceMaker.MakeTwin(solid);
                bounds = bounds.Include(twin.GetBounds());
            }
        }

        return bounds;
    }

    private static ShapeHandle MakeHull(VehicleFile file, ShapeTable shapes)
    {
        List<ShapeHandle> hulls = new List<ShapeHandle>();
        for (int i = 0; i < file.Hull.Length; i++)
        {
            Solid solid = PieceMaker.Make(in file.Hull[i]);
            hulls.Add(shapes.AddHull(solid.Points));
            if (file.Hull[i].Mirror)
            {
                Solid twin = PieceMaker.MakeTwin(solid);
                hulls.Add(shapes.AddHull(twin.Points));
            }
        }

        Transform[] places = new Transform[hulls.Count];
        Array.Fill(places, Transform.Identity);
        ShapeHandle shape = shapes.AddCompound(hulls.ToArray(), places);
        for (int i = 0; i < hulls.Count; i++)
        {
            shapes.Release(hulls[i]);
        }

        return shape;
    }

    private void LoadMaterials(ResourceManager resources, VehicleLibrary library)
    {
        for (int i = 0; i < _materials.Length; i++)
        {
            VehicleMaterial material = File.Materials[i];
            _materials[i] = Load(resources, library, material.File);
            _dented[i] = Load(resources, library, material.Dented);
            _lit[i] = Load(resources, library, material.Lit);
            _bright[i] = Load(resources, library, material.Bright);
        }
    }

    private Material? Load(ResourceManager resources, VehicleLibrary library, string path)
    {
        if (path.Length == 0)
        {
            return null;
        }

        Material? material;
        string? problem;
        if (!resources.TryLoad<Material>(path, out material, out problem))
        {
            library.Warn(File.Path + ": its material " + path + " can't be read (" + problem + "), so it draws with the default.");
            return null;
        }

        return material;
    }
}
