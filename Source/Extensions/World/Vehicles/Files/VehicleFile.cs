using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>
/// A <c>.slvehicle</c> as read: what a vehicle weighs, the parts it is seen as, the hull it is touched as, its wheels, its engine, its
/// seats and what a knock does to it. Everything is in the vehicle's own space: its nose toward +Z, its left at +X, the ground it
/// stands on at 0. One file makes any number of vehicles. Pattern: Flyweight.
/// </summary>
public sealed class VehicleFile
{
    public const string Extension = ".slvehicle";

    public const int MostParts = 48;
    public const int MostPieces = 128;
    public const int MostHullPieces = 8;
    public const int MostMaterials = 32;
    public const int MostSeats = 8;
    public const int MostHelpers = 32;

    public readonly string Path;

    /// <summary>In kilograms.</summary>
    public float Mass;

    public Vector3 CenterOfMass;

    /// <summary>What the pieces are painted with, named by them.</summary>
    public VehicleMaterial[] Materials = Array.Empty<VehicleMaterial>();

    /// <summary>What the world touches: the smallest convex shape round each piece, together one body. Never drawn.</summary>
    public VehiclePiece[] Hull = Array.Empty<VehiclePiece>();

    public VehiclePart[] Parts = Array.Empty<VehiclePart>();
    public VehicleWheels Wheels = new VehicleWheels();
    public VehicleDrive Drive = new VehicleDrive();

    /// <summary>How it floats and is pushed; null for one that stands on wheels.</summary>
    public VehicleBoat? Boat;
    public VehicleSeat[] Seats = Array.Empty<VehicleSeat>();
    public VehicleHelper[] Helpers = Array.Empty<VehicleHelper>();
    public VehicleDamage Damage;
    public VehicleSounds Sounds = new VehicleSounds();

    public VehicleFile(string path)
    {
        Path = path;
    }

    /// <summary>Reads a file's root, adding what is wrong with it to <paramref name="problems"/>; null for one that makes no vehicle.</summary>
    public static VehicleFile? Read(JsonElement root, string path, List<string> problems)
    {
        return VehicleFileReader.Read(root, path, problems);
    }

    /// <summary>Writes it as its file holds it.</summary>
    public void Write(Utf8JsonWriter writer)
    {
        VehicleFileWriter.Write(writer, this);
    }

    /// <summary>The part's number, or -1.</summary>
    public int FindPart(string id)
    {
        for (int i = 0; i < Parts.Length; i++)
        {
            if (string.Equals(Parts[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The seat's number, or -1.</summary>
    public int FindSeat(string id)
    {
        for (int i = 0; i < Seats.Length; i++)
        {
            if (string.Equals(Seats[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The seat that drives, or -1.</summary>
    public int FindDrivingSeat()
    {
        for (int i = 0; i < Seats.Length; i++)
        {
            if (Seats[i].Drives)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The helper's number, or -1.</summary>
    public int FindHelper(string name)
    {
        for (int i = 0; i < Helpers.Length; i++)
        {
            if (string.Equals(Helpers[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The material's number, or -1.</summary>
    public int FindMaterial(string name)
    {
        for (int i = 0; i < Materials.Length; i++)
        {
            if (string.Equals(Materials[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
