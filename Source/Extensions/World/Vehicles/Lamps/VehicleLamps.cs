using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Extensions.Vehicles.Wear;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Lights;

namespace Straylight.Extensions.Vehicles.Lamps;

/// <summary>
/// The lamps of the vehicles: head and tail lamps go on by hand, the tail lamps brighten as the driver brakes, the indicators blink.
/// A lens glows on every vehicle in sight, and only the vehicles nearest the middle of the picture light the world with it. A lamp
/// on a dented side is broken and stays dark until the side is repaired.
/// </summary>
public sealed class VehicleLamps
{
    /// <summary>Vehicles whose lamps light the world at once.</summary>
    public const int MostLit = 8;

    // The indicators go on and off this many times a second.
    private const float Blinks = 1.4f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly List<Vehicle> _lit = new List<Vehicle>();
    private readonly float[] _nearest = new float[MostLit];
    private float _blinking;
    private bool _isOn;

    internal VehicleLamps(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
    }

    /// <summary>Whether its lamps are on: the head lamps ahead and the tail lamps behind.</summary>
    public bool IsOn(Entity vehicle)
    {
        return _vehicles.Get(vehicle).HeadOn;
    }

    public void SetOn(Entity vehicle, bool on)
    {
        Vehicle row = _vehicles.Get(vehicle);
        if (row.HeadOn != on)
        {
            row.HeadOn = on;
            row.IsUsed = true;
            Refresh(row);
        }
    }

    public IndicatorType GetIndicators(Entity vehicle)
    {
        return _vehicles.Get(vehicle).Indicators;
    }

    public void SetIndicators(Entity vehicle, IndicatorType indicators)
    {
        Vehicle row = _vehicles.Get(vehicle);
        if (row.Indicators != indicators)
        {
            row.Indicators = indicators;
            row.IsUsed = true;
            Refresh(row);
        }
    }

    internal void SetBraking(Vehicle vehicle, bool braking)
    {
        if (vehicle.IsBraking != braking)
        {
            vehicle.IsBraking = braking;
            Refresh(vehicle);
        }
    }

    /// <summary>How a lens shines now, were it whole.</summary>
    internal LampGlowType GetGlow(Vehicle vehicle, VehicleLampType lamp, bool isLeft)
    {
        switch (lamp)
        {
            case VehicleLampType.Head:
                if (vehicle.HeadOn)
                {
                    return LampGlowType.Lit;
                }

                return LampGlowType.Dark;
            case VehicleLampType.Tail:
                if (vehicle.IsBraking)
                {
                    return LampGlowType.Bright;
                }

                if (vehicle.HeadOn)
                {
                    return LampGlowType.Lit;
                }

                return LampGlowType.Dark;
            case VehicleLampType.Indicator:
                IndicatorType own = IndicatorType.Right;
                if (isLeft)
                {
                    own = IndicatorType.Left;
                }

                bool blinks = vehicle.Indicators == own || vehicle.Indicators == IndicatorType.Both;
                if (blinks && _isOn)
                {
                    return LampGlowType.Lit;
                }

                return LampGlowType.Dark;
            default:
                return LampGlowType.Dark;
        }
    }

    /// <summary>Has the lenses and the lights of the vehicle shine as they do now.</summary>
    internal void Refresh(Vehicle vehicle)
    {
        bool any = vehicle.HeadOn || vehicle.IsBraking || vehicle.Indicators != IndicatorType.None;
        if (any && !_lit.Contains(vehicle))
        {
            _lit.Add(vehicle);
        }
        else if (!any)
        {
            _lit.Remove(vehicle);
            vehicle.LightsWorld = false;
        }

        for (int i = 0; i < vehicle.Parts.Length && _game.Graphics is not null; i++)
        {
            LookSlot[] slots = vehicle.Model.Parts[i].Slots;
            for (int slot = 0; slot < slots.Length && !vehicle.Parts[i].IsNone; slot++)
            {
                if (slots[slot].Lamp != VehicleLampType.None)
                {
                    Paint(vehicle, i, slot);
                }
            }
        }

        Light(vehicle, _game.Lighting.Lights);
        if (!vehicle.Trailer.IsNone)
        {
            Vehicle trailer = _vehicles.Get(vehicle.Trailer);
            trailer.HeadOn = vehicle.HeadOn;
            trailer.IsBraking = vehicle.IsBraking;
            trailer.Indicators = vehicle.Indicators;
            Refresh(trailer);
        }
    }

    /// <summary>Paints a slot of a part as its side stands and its lamp shines now.</summary>
    internal void Paint(Vehicle vehicle, int part, int slot)
    {
        ref readonly LookSlot look = ref vehicle.Model.Parts[part].Slots[slot];
        Material? material = GetMaterial(vehicle, in look);
        if (material is not null)
        {
            _game.Graphics!.Meshes.SetMaterial(vehicle.Parts[part], slot, material);
        }
    }

    internal Material? GetMaterial(Vehicle vehicle, in LookSlot look)
    {
        LampGlowType glow = GetGlow(vehicle, look.Lamp, look.IsLeft);
        bool isDented = vehicle.Condition[(int)look.Side] < VehicleWear.Dents;
        return vehicle.Model.GetMaterial(in look, isDented, glow);
    }

    /// <summary>The vehicle goes, or is made anew: its lights go with its parts.</summary>
    internal void Forget(Vehicle vehicle)
    {
        _lit.Remove(vehicle);
        for (int i = 0; i < vehicle.Lights.Length; i++)
        {
            PutOut(vehicle, i);
        }
    }

    /// <summary>Blinks, and picks those that light the world: the nearest to the middle of the picture.</summary>
    internal void Update(float seconds)
    {
        _blinking = (_blinking + seconds * Blinks) % 1;
        bool isOn = _blinking < 0.5f;
        bool turned = isOn != _isOn;
        _isOn = isOn;
        float reach = FindReach();
        for (int i = 0; i < _lit.Count; i++)
        {
            Vehicle vehicle = _lit[i];
            bool lights = vehicle.Distance <= reach;
            if (lights != vehicle.LightsWorld || (turned && vehicle.Indicators != IndicatorType.None))
            {
                vehicle.LightsWorld = lights;
                Refresh(vehicle);
            }
        }
    }

    // How far the last vehicle that lights the world is.
    private float FindReach()
    {
        if (_game.Graphics is null || _lit.Count <= MostLit)
        {
            for (int i = 0; i < _lit.Count; i++)
            {
                _lit[i].Distance = 0;
            }

            return float.MaxValue;
        }

        CameraSetup camera = _game.Graphics.MainView.Camera;
        Array.Fill(_nearest, float.MaxValue);
        for (int i = 0; i < _lit.Count; i++)
        {
            Vehicle vehicle = _lit[i];
            Vector3 place = _game.Transforms.GetWorldPosition(vehicle.Entity);
            Vector3 seen = Vector3.Transform(place, camera.View);
            if (camera.Projection.Kind == ProjectionKind.Orthographic)
            {
                seen.Z = 0;
            }

            vehicle.Distance = seen.LengthSquared();
            float distance = vehicle.Distance;
            for (int near = 0; near < _nearest.Length; near++)
            {
                if (distance < _nearest[near])
                {
                    float farther = _nearest[near];
                    _nearest[near] = distance;
                    distance = farther;
                }
            }
        }

        return _nearest[MostLit - 1];
    }

    // One light a lamp that shines, on its part, so it turns with a fork and is gone with a lost bumper.
    private void Light(Vehicle vehicle, LightTable lights)
    {
        ModelLamp[] lamps = vehicle.Model.Lamps;
        for (int i = 0; i < lamps.Length; i++)
        {
            ref readonly ModelLamp lamp = ref lamps[i];
            LampGlowType glow = GetGlow(vehicle, lamp.Type, lamp.IsLeft);
            bool isBroken = vehicle.Condition[(int)lamp.Side] < VehicleWear.Dents;
            if (!vehicle.LightsWorld || isBroken || glow == LampGlowType.Dark || vehicle.Parts[lamp.Part].IsNone)
            {
                PutOut(vehicle, i);
                continue;
            }

            if (vehicle.Lights[i].IsNone)
            {
                vehicle.Lights[i] = MakeLight(in lamp, vehicle.Parts[lamp.Part]);
            }

            Entity entity = vehicle.Lights[i];
            if (lamp.Type == VehicleLampType.Head)
            {
                SpotLight beam = LampLights.GetBeam(vehicle.IsDriven);
                lights.AddSpot(entity, in beam);
            }
            else
            {
                PointLight light = LampLights.GetGlow(lamp.Type, glow);
                lights.AddPoint(entity, in light);
            }
        }
    }

    private Entity MakeLight(in ModelLamp lamp, Entity part)
    {
        Entity entity = _game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = lamp.Position;
        if (!lamp.ShinesBack)
        {
            place.Rotation = LampLights.Ahead;
        }

        _game.Transforms.Add(entity, in place, part);
        return entity;
    }

    private void PutOut(Vehicle vehicle, int lamp)
    {
        Entity light = vehicle.Lights[lamp];
        if (light.IsNone)
        {
            return;
        }

        vehicle.Lights[lamp] = Entity.None;
        if (_game.Entities.IsAlive(light))
        {
            _game.Lighting.Lights.Remove(light);
            _game.Entities.Destroy(light);
        }
    }
}
