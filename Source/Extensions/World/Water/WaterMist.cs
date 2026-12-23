using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Water.Bodies;
using Straylight.Extensions.Water.Looks;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;

namespace Straylight.Extensions.Water;

/// <summary>The mist over a lake or a sea whose look has some: a volume of fog from the surface up, which the wind clears.</summary>
internal sealed class WaterMist
{
    private const float ClearedByWind = 0.7f;
    private const float Softness = 0.35f;
    private const float NoiseShare = 0.6f;
    private const float NoiseSize = 9;

    // A change of density under this is not worth a write.
    private const float LeastChange = 0.02f;

    private readonly Game _game;

    public WaterMist(Game game)
    {
        _game = game;
    }

    public void Update(WaterBody body)
    {
        WaterLook look = body.Look;
        if (_game.Graphics is null || body.Bed is null || body.Course is not null || look.MistDensity <= 0)
        {
            Clear(body);
            return;
        }

        FogTable fog = _game.Graphics.Fog;
        Vector3 size = body.Box.Max - body.Box.Min;
        size.Y = look.MistHeight;
        Vector3 place = (body.Box.Min + body.Box.Max) / 2;
        place.Y = body.Level;
        float density = look.MistDensity * (1 - (ClearedByWind * body.Share));
        if (!body.Mist.IsNone && _game.Transforms.GetWorldPosition(body.Mist) == place)
        {
            FogVolume shown = fog.Get(body.Mist);
            if (shown.Size == size && MathF.Abs(shown.Density - density) < LeastChange * look.MistDensity)
            {
                return;
            }
        }

        if (body.Mist.IsNone)
        {
            body.Mist = _game.Entities.Create();
            _game.Transforms.Add(body.Mist, Transform.Identity, Entity.None);
        }

        _game.Transforms.SetWorld(body.Mist, place, Quaternion.Identity);
        FogVolume volume = FogVolume.Default();
        volume.Size = size;
        volume.Density = density;
        volume.EdgeSoftness = Softness;
        volume.HeightFalloff = 1;
        volume.Noise = NoiseShare;
        volume.NoiseScale = NoiseSize;
        fog.Add(body.Mist, in volume);
    }

    public void Clear(WaterBody body)
    {
        if (!body.Mist.IsNone)
        {
            _game.Entities.Destroy(body.Mist);
            body.Mist = Entity.None;
        }
    }
}
