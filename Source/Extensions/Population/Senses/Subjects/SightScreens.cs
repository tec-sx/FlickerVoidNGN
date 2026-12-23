using System;
using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Subjects;

/// <summary>
/// What a line of sight loses on its way without being stopped: the mood's fog, the pockets of fog it crosses, and the screens, boxes
/// on entities that let a share of a look through (a net curtain, a dirty pane, a bush).
/// </summary>
internal sealed class SightScreens
{
    private readonly EntityMap _map = new EntityMap(16);
    private readonly TransformManager _transforms;
    private readonly SensesSettings _settings;
    private Vector3[] _sizes = new Vector3[16];
    private float[] _passes = new float[16];
    private RenderScene? _scene;
    private LightingMood? _mood;

    public SightScreens(TransformManager transforms, SensesSettings settings)
    {
        _transforms = transforms;
        _settings = settings;
    }

    public void Add(Entity entity, Vector3 size, float passes)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _sizes.Length)
            {
                Array.Resize(ref _sizes, row * 2);
                Array.Resize(ref _passes, row * 2);
            }
        }

        _sizes[row] = size;
        _passes[row] = passes;
    }

    public bool Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return false;
        }

        _sizes[row] = _sizes[moved];
        _passes[row] = _passes[moved];
        return true;
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public void Get(Entity entity, out Vector3 size, out float passes)
    {
        int row = _map.GetRow(entity);
        size = _sizes[row];
        passes = _passes[row];
    }

    public void SetSource(RenderScene? scene, LightingMood? mood)
    {
        _scene = scene;
        _mood = mood;
    }

    /// <summary>The share of a look that comes through from one point to the other, 1 through clear air.</summary>
    public float GetThrough(Vector3 from, Vector3 to, float distance)
    {
        float fog = 0;
        if (_mood is not null && _mood.FogDensity > 0)
        {
            float above = MathF.Max(((from.Y + to.Y) / 2) - _mood.FogHeight, 0);
            fog = _mood.FogDensity * MathF.Exp(-above * _mood.FogHeightFalloff) * distance;
        }

        if (_scene is not null)
        {
            fog += CrossFog(_scene.FogVolumes, from, to, distance);
        }

        float through = 1;
        if (fog > 0)
        {
            through = MathF.Exp(-fog * _settings.FogSight);
        }

        ReadOnlySpan<Entity> screens = _map.Entities;
        for (int i = 0; i < screens.Length; i++)
        {
            Vector3 place;
            Quaternion rotation;
            if (_passes[i] < 1 && _transforms.TryGetWorld(screens[i], out place, out rotation) && BoxLine.Share(from, to, place, rotation, _sizes[i] / 2) > 0)
            {
                through *= _passes[i];
            }
        }

        return through;
    }

    // Each pocket at its full density over the length inside its box.
    private static float CrossFog(FogVolumes volumes, Vector3 from, Vector3 to, float distance)
    {
        float fog = 0;
        for (int i = 0; i < volumes.Count; i++)
        {
            ref readonly FogVolume volume = ref volumes.Volume[i];
            float share = BoxLine.Share(from, to, volumes.Position[i], volumes.Rotation[i], volume.Size / 2);
            fog += volume.Density * share * distance;
        }

        return fog;
    }
}
