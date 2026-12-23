using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Triggers;

namespace Straylight.Extensions.Vehicles.Wear;

/// <summary>
/// What knocks have done to the vehicles: each of the four sides goes from sound (1) to wrecked (0) by itself. A side dents, which
/// is drawn and no more, and then loses the parts that come off. Nothing burns, bursts or hurts anyone.
/// </summary>
public sealed class VehicleWear
{
    /// <summary>A side is drawn dented under this, and loses a part at every knock under <see cref="Loosens"/>.</summary>
    public const float Dents = 0.66f;
    public const float Loosens = 0.33f;

    // What weighs less than this share of the vehicle does nothing to it; a body of no given mass weighs as water does.
    private const float LightShare = 0.05f;
    private const float WaterDensity = 1000;

    // Parts lying about: at most so many, each this share of its vehicle's mass, thrown off so fast, gone once so far under the world.
    private const int MostLoose = 24;
    private const float LooseMassShare = 0.01f;
    private const float ThrownOff = 1.5f;
    private const float LeastSize = 0.02f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly List<LoosePart> _loose = new List<LoosePart>();

    internal VehicleWear(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
    }

    /// <summary>1 for a sound side to 0 for a wrecked one; of no side, that of the worst.</summary>
    public float GetCondition(Entity vehicle, VehicleSideType side)
    {
        float[] conditions = _vehicles.Get(vehicle).Condition;
        if (side != VehicleSideType.None)
        {
            return conditions[(int)side];
        }

        float worst = 1;
        for (int i = 1; i < conditions.Length; i++)
        {
            worst = MathF.Min(worst, conditions[i]);
        }

        return worst;
    }

    /// <summary>Makes a side, or every side when none is named, look so; no part comes off.</summary>
    public void SetCondition(Entity vehicle, VehicleSideType side, float condition)
    {
        Vehicle row = _vehicles.Get(vehicle);
        for (int i = 1; i < row.Condition.Length; i++)
        {
            if (side == VehicleSideType.None || i == (int)side)
            {
                Put(row, (VehicleSideType)i, Math.Clamp(condition, 0, 1));
            }
        }
    }

    /// <summary>Whether its engine is kept from pulling: by a wrecked front, as its file has it, until it is repaired, or by water while it stands too deep in it.</summary>
    public bool IsStalled(Entity vehicle)
    {
        return IsStalled(_vehicles.Get(vehicle));
    }

    /// <summary>Harms it as something that met it at the point of the world so fast would.</summary>
    public void Damage(Entity vehicle, Vector3 point, float speed)
    {
        Vehicle row = _vehicles.Get(vehicle);
        if (speed > row.File.Damage.DentSpeed)
        {
            Knock(row, Entity.None, point, speed);
        }
    }

    /// <summary>Takes a part off, one its file lets come off, and drops it; false for one that does not, or did already.</summary>
    public bool Detach(Entity vehicle, string part)
    {
        Vehicle row = _vehicles.Get(vehicle);
        int number = row.File.FindPart(part);
        if (number < 0 || !row.File.Parts[number].Detaches || row.Parts[number].IsNone)
        {
            return false;
        }

        Lose(row, number);
        return true;
    }

    /// <summary>Every side sound again and every part back on.</summary>
    public void Repair(Entity vehicle)
    {
        Vehicle row = _vehicles.Get(vehicle);
        DropLoose(row);
        for (int i = 0; i < row.Parts.Length; i++)
        {
            if (row.Parts[i].IsNone)
            {
                _vehicles.MakePart(row, i);
            }
        }

        _vehicles.Lamps.Refresh(row);

        SetCondition(vehicle, VehicleSideType.None, 1);
    }

    internal static bool IsStalled(Vehicle vehicle)
    {
        if (vehicle.IsFlooded)
        {
            return true;
        }

        return vehicle.File.Damage.BreaksDown && vehicle.Condition[(int)VehicleSideType.Front] <= 0;
    }

    /// <summary>After the bodies have moved: what met a vehicle hard enough harms it where it did.</summary>
    internal void TakeKnocks()
    {
        PhysicsManager physics = _game.Physics;
        ReadOnlySpan<ContactEvent> contacts = physics.Contacts;
        for (int i = 0; i < contacts.Length; i++)
        {
            ref readonly ContactEvent contact = ref contacts[i];
            if (contact.Began)
            {
                TakeKnock(contact.A, contact.B, in contact);
                TakeKnock(contact.B, contact.A, in contact);
            }
        }

        for (int i = _loose.Count - 1; i >= 0; i--)
        {
            Vector3 place = _game.Transforms.GetWorldPosition(_loose[i].Entity);
            if (place.Y < _loose[i].Vehicle.ParkedPosition.Y - VehicleTable.FallDepth)
            {
                DropLoose(i);
            }
        }
    }

    /// <summary>The parts of the vehicle that lie about are gone, as when it is taken away.</summary>
    internal void DropLoose(Vehicle vehicle)
    {
        for (int i = _loose.Count - 1; i >= 0; i--)
        {
            if (_loose[i].Vehicle == vehicle)
            {
                DropLoose(i);
            }
        }
    }

    /// <summary>A part lying about that someone else destroyed.</summary>
    internal void Forget(Entity part)
    {
        for (int i = _loose.Count - 1; i >= 0; i--)
        {
            if (_loose[i].Entity == part)
            {
                _loose.RemoveAt(i);
            }
        }
    }

    private void DropLoose(int number)
    {
        Entity part = _loose[number].Entity;
        _loose.RemoveAt(number);
        _vehicles.DestroyPart(part);
    }

    private void TakeKnock(Entity entity, Entity other, in ContactEvent contact)
    {
        Vehicle? vehicle = _vehicles.Find(entity);
        if (vehicle is null || contact.Speed <= vehicle.File.Damage.DentSpeed || IsLight(other, vehicle.File.Mass))
        {
            return;
        }

        Knock(vehicle, other, contact.Point, contact.Speed);
    }

    // People, and what a vehicle sweeps aside.
    private bool IsLight(Entity other, float mass)
    {
        PhysicsManager physics = _game.Physics;
        if (!physics.HasBody(other))
        {
            return false;
        }

        if (physics.GetLayer(other) == PhysicsLayerType.Character)
        {
            return true;
        }

        if (physics.GetKind(other) != BodyKindType.Dynamic)
        {
            return false;
        }

        BodyDescription description = physics.GetDescription(other);
        float weight = description.Mass;
        if (weight == 0)
        {
            Bounds box = physics.Shapes.GetBounds(description.Shape);
            Vector3 half = box.Extents;
            weight = 8 * half.X * half.Y * half.Z * WaterDensity;
        }

        return weight < mass * LightShare;
    }

    private void Knock(Vehicle vehicle, Entity other, Vector3 point, float speed)
    {
        Matrix4x4 world = _game.Transforms.GetWorld(vehicle.Entity);
        Matrix4x4 back;
        Matrix4x4.Invert(world, out back);
        Vector3 local = Vector3.Transform(point, back);
        VehicleSideType side = vehicle.Model.Sides.FindSide(local);
        VehicleDamage damage = vehicle.File.Damage;
        float loss = 1;
        if (damage.WreckSpeed > damage.DentSpeed)
        {
            loss = (speed - damage.DentSpeed) / (damage.WreckSpeed - damage.DentSpeed);
        }

        VehicleEvent crashed = new VehicleEvent(vehicle.Entity, VehicleEventType.Crashed, other, (int)side, speed);
        _vehicles.Tell(in crashed);
        float before = vehicle.Condition[(int)side];
        float left = MathF.Max(before - loss, 0);
        Put(vehicle, side, left);
        if (before >= Dents && left < Dents)
        {
            VehicleEvent dented = new VehicleEvent(vehicle.Entity, VehicleEventType.Dented, other, (int)side, speed);
            _vehicles.Tell(in dented);
        }

        if (left >= Loosens)
        {
            return;
        }

        int part = FindLoosest(vehicle, side, local);
        while (part >= 0)
        {
            Lose(vehicle, part);
            if (left > 0)
            {
                return;
            }

            part = FindLoosest(vehicle, side, local);
        }
    }

    private void Put(Vehicle vehicle, VehicleSideType side, float condition)
    {
        bool wasDented = vehicle.Condition[(int)side] < Dents;
        bool isDented = condition < Dents;
        vehicle.Condition[(int)side] = condition;
        vehicle.IsUsed = true;
        if (wasDented == isDented || _game.Graphics is null)
        {
            return;
        }

        for (int i = 0; i < vehicle.Parts.Length; i++)
        {
            LookSlot[] slots = vehicle.Model.Parts[i].Slots;
            for (int slot = 0; slot < slots.Length && !vehicle.Parts[i].IsNone; slot++)
            {
                if (slots[slot].Side == side)
                {
                    _vehicles.Lamps.Paint(vehicle, i, slot);
                }
            }
        }

        _vehicles.Lamps.Refresh(vehicle);
    }

    // The part of the side that comes off next: the nearest to the point; -1 when none is left.
    private static int FindLoosest(Vehicle vehicle, VehicleSideType side, Vector3 point)
    {
        int nearest = -1;
        float least = float.MaxValue;
        for (int i = 0; i < vehicle.Parts.Length; i++)
        {
            ModelPart made = vehicle.Model.Parts[i];
            if (made.Side != side || !vehicle.File.Parts[i].Detaches || vehicle.Parts[i].IsNone)
            {
                continue;
            }

            float distance = Vector3.DistanceSquared(made.Bounds.Center, point);
            if (distance < least)
            {
                least = distance;
                nearest = i;
            }
        }

        return nearest;
    }

    private void Lose(Vehicle vehicle, int part)
    {
        if (_loose.Count == MostLoose)
        {
            DropLoose(0);
        }

        Entity entity = vehicle.Parts[part];
        Vector3 position = _game.Transforms.GetWorldPosition(entity);
        Quaternion rotation = _game.Transforms.GetWorldRotation(entity);
        TakeOff(vehicle, part, position, rotation);

        ModelPart made = vehicle.Model.Parts[part];
        PhysicsManager physics = _game.Physics;
        Matrix4x4 world = _game.Transforms.GetWorld(vehicle.Entity);
        Vector3 off = made.Bounds.Center - vehicle.Model.Hull.Center;
        off.Y = MathF.Abs(off.Y);
        Vector3 away = Vector3.TransformNormal(Vector3.Normalize(off + new Vector3(0, LeastSize, 0)), world);
        physics.SetVelocity(entity, physics.GetPointVelocity(vehicle.Entity, position) + away * ThrownOff);
        physics.SetAngularVelocity(entity, physics.GetAngularVelocity(vehicle.Entity) + Vector3.Cross(Vector3.UnitY, away) * ThrownOff);
        VehicleEvent lost = new VehicleEvent(vehicle.Entity, VehicleEventType.PartLost, entity, part, 0);
        _vehicles.Tell(in lost);
    }

    /// <summary>The part of the vehicle lying about that came off it, or none when it is gone.</summary>
    internal Entity FindLoose(Vehicle vehicle, int part)
    {
        for (int i = 0; i < _loose.Count; i++)
        {
            if (_loose[i].Vehicle == vehicle && _loose[i].Part == part)
            {
                return _loose[i].Entity;
            }
        }

        return Entity.None;
    }

    /// <summary>Takes a part off and leaves it there with a body of its own, at rest.</summary>
    internal void TakeOff(Vehicle vehicle, int part, Vector3 position, Quaternion rotation)
    {
        Entity entity = vehicle.Parts[part];
        _vehicles.TakeOff(vehicle, part);
        _vehicles.Lamps.Refresh(vehicle);
        _game.Transforms.SetParent(entity, Entity.None);
        _game.Transforms.SetWorld(entity, position, rotation);

        BodyDescription body = BodyDescription.Of(BodyKindType.Dynamic, vehicle.Model.GetLooseShape(part));
        body.Mass = vehicle.File.Mass * LooseMassShare;
        body.Layer = PhysicsLayerType.Debris;
        body.IsOwned = true;
        _game.Physics.AddBody(entity, in body);

        LoosePart loose = new LoosePart();
        loose.Vehicle = vehicle;
        loose.Entity = entity;
        loose.Part = part;
        _loose.Add(loose);
    }
}
