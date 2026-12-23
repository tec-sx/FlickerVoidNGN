using System;
using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Senses.Subjects;

/// <summary>
/// How light a place is: the lighting pass's own sum at one point, in luminance, over the rows the picture is drawn from (the mood's
/// ambient and its sun or moon, the indoor boxes, the lamps) with a ray for each shadow. 1 is a sunlit day. It knows no bounced or
/// glowing light, no cookie and no soft edge, and what shades must have a body.
/// </summary>
public sealed class LightSampler
{
    private const float SunReach = 60;
    private const float LeastSun = 0.01f;
    private const float LeastLamp = 0.02f;

    // How far short of a lamp its ray ends, beyond the bulb, so its own post and shade don't put it out.
    private const float LampGap = 0.3f;

    private static readonly LayerMask Solids = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving);

    private readonly PhysicsManager _physics;
    private readonly SensesSettings _settings;
    private readonly RayHit[] _hits = new RayHit[8];
    private RenderScene? _scene;
    private LightingMood? _mood;
    private Vector3 _towardSun;
    private float _sun;

    public LightSampler(PhysicsManager physics, SensesSettings settings)
    {
        _physics = physics;
        _settings = settings;
    }

    /// <summary>The rays cast since the game was made.</summary>
    public long Rays { get; private set; }

    /// <summary>Where the light comes from; with no mood, as in a game with no presentation, every place is as light as day.</summary>
    public void SetSource(RenderScene? scene, LightingMood? mood)
    {
        _scene = scene;
        _mood = mood;
        if (mood is null)
        {
            return;
        }

        DirectionalLight sun = DirectionalLight.Of(mood);
        _towardSun = Vector3.Normalize(-sun.Direction);
        _sun = (1 - mood.Ambient) * Luminance(sun.Light);
    }

    /// <summary>How light the point is to a look, from 0, too dark to be seen, to 1; what <paramref name="self"/> is of never shades it.</summary>
    public float Sample(Vector3 point, Entity self)
    {
        float light = SampleLinear(point, self);
        return Math.Clamp((light - _settings.DarkLight) / (_settings.FullLight - _settings.DarkLight), 0, 1);
    }

    public float SampleLinear(Vector3 point, Entity self)
    {
        if (_mood is null)
        {
            return 1;
        }

        float light = _mood.Ambient;
        if (_scene is not null)
        {
            light *= FindIndoor(_scene.Indoors, point);
        }

        if (_sun > LeastSun)
        {
            float reached = 1;
            if (IsShaded(point, _towardSun, SunReach, self))
            {
                reached = 1 - _mood.ShadowDarkness;
            }

            light += _sun * reached;
        }

        if (_scene is not null)
        {
            light += SamplePoints(_scene.PointLights, point, self);
            light += SampleSpots(_scene.SpotLights, point, self);
        }

        return light;
    }

    private static float FindIndoor(IndoorVolumes indoors, Vector3 point)
    {
        float least = 1;
        for (int i = 0; i < indoors.Count; i++)
        {
            Vector3 within = indoors.ToBox(i, point);
            bool inside = Vector3.Max(within, indoors.Min[i]) == within && Vector3.Min(within, indoors.Max[i]) == within;
            if (inside && indoors.Ambient[i] < least)
            {
                least = indoors.Ambient[i];
            }
        }

        return least;
    }

    private float SamplePoints(PointLights lights, Vector3 point, Entity self)
    {
        float sum = 0;
        for (int i = 0; i < lights.Count; i++)
        {
            Vector3 toward = new Vector3(lights.X[i], lights.Y[i], lights.Z[i]) - point;
            float distanceSquared = toward.LengthSquared();
            float range = lights.Range[i];
            if (distanceSquared >= range * range)
            {
                continue;
            }

            float term = Luminance(lights.Color[i]) * lights.Intensity[i] * Reach(distanceSquared, range);
            if (term > LeastLamp && lights.CastsShadows[i] && IsLampShaded(point, toward, distanceSquared, lights.SourceRadius[i], self))
            {
                continue;
            }

            sum += term;
        }

        return sum;
    }

    private float SampleSpots(SpotLights lights, Vector3 point, Entity self)
    {
        float sum = 0;
        for (int i = 0; i < lights.Count; i++)
        {
            Vector3 toward = new Vector3(lights.X[i], lights.Y[i], lights.Z[i]) - point;
            float distanceSquared = toward.LengthSquared();
            float range = lights.Range[i];
            if (distanceSquared >= range * range)
            {
                continue;
            }

            Vector3 shines = Vector3.Transform(-Vector3.UnitZ, lights.Rotation[i]);
            float distance = MathF.Sqrt(distanceSquared);
            float along = Vector3.Dot(-toward, shines) / MathF.Max(distance, 1e-4f);
            float outer = MathF.Cos(float.DegreesToRadians(lights.OuterConeAngle[i]));
            float inner = MathF.Cos(float.DegreesToRadians(lights.InnerConeAngle[i]));
            float cone = Math.Clamp((along - outer) / MathF.Max(inner - outer, 1e-4f), 0, 1);
            cone = cone * cone * (3 - (2 * cone));
            float term = Luminance(lights.Color[i]) * lights.Intensity[i] * Reach(distanceSquared, range) * cone;
            if (term > LeastLamp && lights.CastsShadows[i] && IsLampShaded(point, toward, distanceSquared, lights.SourceRadius[i], self))
            {
                continue;
            }

            sum += term;
        }

        return sum;
    }

    // As LightReach in Light.hlsl.
    private static float Reach(float distanceSquared, float range)
    {
        float ratio = distanceSquared / (range * range);
        float window = MathF.Max(1 - (ratio * ratio), 0);
        return window * window / (distanceSquared + 1);
    }

    private static float Luminance(Vector3 color)
    {
        return Vector3.Dot(color, new Vector3(0.2126f, 0.7152f, 0.0722f));
    }

    private bool IsLampShaded(Vector3 point, Vector3 toward, float distanceSquared, float sourceRadius, Entity self)
    {
        float distance = MathF.Sqrt(distanceSquared);
        float reach = distance - sourceRadius - LampGap;
        if (reach <= 0)
        {
            return false;
        }

        return IsShaded(point, toward / distance, reach, self);
    }

    // The subject's own body, which the point is inside of, shades nothing.
    private bool IsShaded(Vector3 point, Vector3 direction, float reach, Entity self)
    {
        Rays++;
        Ray ray = new Ray(point, direction);
        RayHit hit;
        if (!_physics.Raycast(in ray, reach, Solids, out hit))
        {
            return false;
        }

        if (hit.Entity != self || self.IsNone)
        {
            return true;
        }

        int hits = _physics.RaycastAll(in ray, reach, Solids, _hits);
        for (int i = 0; i < hits; i++)
        {
            if (_hits[i].Entity != self)
            {
                return true;
            }
        }

        return false;
    }
}
