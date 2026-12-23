using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Extensions.Vehicles.Towing;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>Finds what of a readable vehicle would drive badly, for the check of a game's content and the creator, which tells it beside its rows.</summary>
public static class VehicleCheck
{
    private const float Gravity = 9.81f;

    public static void Find(VehicleFile file, ResourceManager resources, List<VehicleFault> faults)
    {
        for (int i = 0; i < file.Materials.Length; i++)
        {
            CheckMaterial(resources, file.Materials[i].File, faults);
            CheckMaterial(resources, file.Materials[i].Dented, faults);
            CheckMaterial(resources, file.Materials[i].Lit, faults);
            CheckMaterial(resources, file.Materials[i].Bright, faults);
        }

        VehicleSounds sounds = file.Sounds;
        string[] heard = new string[]
        {
            sounds.Idle, sounds.Running, sounds.Tyres, sounds.Skid, sounds.Wind, sounds.Start, sounds.Stop, sounds.Horn, sounds.Door, sounds.Knock, sounds.Crash, sounds.Stroke,
        };
        for (int i = 0; i < heard.Length; i++)
        {
            if (heard[i].Length > 0 && !resources.Exists(heard[i]))
            {
                Add(faults, VehicleFaultType.Sound, "its sound " + heard[i] + " can't be found.");
            }
        }

        Bounds hull = VehicleModel.GetHullBounds(file);
        if (file.Boat is null && hull.Min.Y < 0.02f)
        {
            Add(faults, VehicleFaultType.Balance, "its hull reaches the ground, so it scrapes along.");
        }

        for (int i = 0; i < file.Seats.Length; i++)
        {
            Vector3 stand = file.Seats[i].Stand;
            if (stand.X > hull.Min.X && stand.X < hull.Max.X && stand.Z > hull.Min.Z && stand.Z < hull.Max.Z)
            {
                Add(faults, VehicleFaultType.Seat, "the place to stand of its seat " + file.Seats[i].Id + " is under its hull.");
            }
        }

        if (file.Boat is not null)
        {
            return;
        }

        CheckBalance(file, faults);
        if (!VehicleTowing.IsTrailer(file))
        {
            CheckPull(file, faults);
        }
    }

    private static void Add(List<VehicleFault> faults, VehicleFaultType type, string text)
    {
        VehicleFault fault = new VehicleFault(type, text);
        faults.Add(fault);
    }

    private static void CheckMaterial(ResourceManager resources, string path, List<VehicleFault> faults)
    {
        if (path.Length > 0 && !resources.Exists(path))
        {
            Add(faults, VehicleFaultType.Material, "its material " + path + " can't be found.");
        }
    }

    private static void CheckBalance(VehicleFile file, List<VehicleFault> faults)
    {
        VehicleAxle[] axles = file.Wheels.Axles;
        float front = float.MinValue;
        float rear = float.MaxValue;
        float narrowest = float.MaxValue;
        for (int i = 0; i < axles.Length; i++)
        {
            front = MathF.Max(front, axles[i].Z);
            rear = MathF.Min(rear, axles[i].Z);
            narrowest = MathF.Min(narrowest, axles[i].HalfTrack);
        }

        Vector3 middle = file.CenterOfMass;
        if (VehicleTowing.IsTrailer(file))
        {
            if (middle.Z <= (front + rear) / 2)
            {
                Add(faults, VehicleFaultType.Balance, "the middle of its mass is behind its wheels, so it lifts what tows it and sways.");
            }
        }
        else if (middle.Z >= front || middle.Z <= rear)
        {
            Add(faults, VehicleFaultType.Balance, "the middle of its mass is not between its axles, so it tips over.");
        }

        if (file.Drive.Lean == 0 && middle.Y * file.Drive.Grip > narrowest)
        {
            Add(faults, VehicleFaultType.Balance, "the middle of its mass is high for its track, so it may roll over in a hard turn.");
        }
    }

    // The pull from standing still, against what a slope of 20 percent asks and what the driven wheels hold on the road.
    private static void CheckPull(VehicleFile file, List<VehicleFault> faults)
    {
        VehicleDrive drive = file.Drive;
        VehicleAxle[] axles = file.Wheels.Axles;
        int driven = 0;
        for (int i = 0; i < axles.Length; i++)
        {
            if (axles[i].Driven)
            {
                driven++;
            }
        }

        if (driven == 0 || drive.Torque == 0)
        {
            Add(faults, VehicleFaultType.Pull, "no axle is driven, so it only rolls.");
            return;
        }

        float redline = drive.Redline * MathF.Tau / 60;
        float pull = drive.Torque * redline / (drive.TopSpeed * 1.1f);
        if (pull < file.Mass * Gravity * 0.22f)
        {
            Add(faults, VehicleFaultType.Pull, "it pulls too little to climb a slope of 20 percent.");
        }

        float held = file.Mass * Gravity * drive.Grip * driven / axles.Length;
        if (pull > 1.5f * held)
        {
            Add(faults, VehicleFaultType.Pull, "it pulls far more than its driven wheels hold, so they spin from rest.");
        }
    }
}
