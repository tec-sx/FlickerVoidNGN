using System;
using System.Collections.Generic;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Props.Files;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props.Parts;

/// <summary>The lights and sounds that props carry: each an entity on the part it rides, shining or heard while its prop is on; a flame's light trembles.</summary>
internal sealed class PropLights
{
    private readonly Game _game;
    private readonly PropTable _props;
    private readonly List<Entity> _trembling = new List<Entity>();
    private float _time;

    public PropLights(Game game, PropTable props)
    {
        _game = game;
        _props = props;
    }

    public void Make(in PropRow row, PropRig rig)
    {
        PropHelper[] helpers = row.Model.File.Helpers;
        rig.Helpers = new Entity[helpers.Length];
        for (int i = 0; i < helpers.Length; i++)
        {
            ref readonly PropHelper helper = ref helpers[i];
            if (helper.Type == PropHelperType.Light && _game.Graphics is not null)
            {
                rig.Helpers[i] = _props.MakeHelper(in row, i);
                AddLight(rig.Helpers[i], in helper);
            }
            else if (helper.Type == PropHelperType.Sound && _game.Audio is not null && helper.Sound.Length > 0)
            {
                rig.Helpers[i] = _props.MakeHelper(in row, i);
                _game.Audio.Emitters.Add(rig.Helpers[i], helper.Sound, helper.While == PropWhileType.Always);
            }
        }

        Show(in row);
    }

    /// <summary>Its lights and sounds as the prop is now.</summary>
    public void Show(in PropRow row)
    {
        if (row.Rig is null)
        {
            return;
        }

        bool isOn = row.Has(PropFlags.On);
        bool trembles = false;
        PropHelper[] helpers = row.Model.File.Helpers;
        for (int i = 0; i < helpers.Length; i++)
        {
            Entity entity = row.Rig.Helpers[i];
            if (entity.IsNone)
            {
                continue;
            }

            if (helpers[i].Type == PropHelperType.Light)
            {
                _game.Graphics!.Lights.SetOn(entity, isOn);
                trembles |= isOn && helpers[i].Flicker > 0;
            }
            else if (helpers[i].While == PropWhileType.On)
            {
                if (isOn)
                {
                    _game.Audio!.Emitters.Start(entity);
                }
                else
                {
                    _game.Audio!.Emitters.Stop(entity, 0.2f);
                }
            }
        }

        bool did = _trembling.Contains(row.Entity);
        if (trembles && !did)
        {
            _trembling.Add(row.Entity);
        }
        else if (!trembles && did)
        {
            _trembling.Remove(row.Entity);
        }
    }

    public void Forget(Entity prop)
    {
        _trembling.Remove(prop);
    }

    public void Update(float seconds)
    {
        _time += seconds;
        for (int i = 0; i < _trembling.Count; i++)
        {
            ref PropRow row = ref _props.Get(_trembling[i]);
            PropHelper[] helpers = row.Model.File.Helpers;
            for (int helper = 0; helper < helpers.Length; helper++)
            {
                if (helpers[helper].Flicker > 0 && !row.Rig!.Helpers[helper].IsNone)
                {
                    float share = 1 - (helpers[helper].Flicker * GetTremble(_time, (int)(row.Entity.Value % 97) + helper));
                    _game.Graphics!.Lights.SetColor(row.Rig.Helpers[helper], helpers[helper].Color, helpers[helper].Intensity * share);
                }
            }
        }
    }

    /// <summary>A flame's unrest, 0 to 1: mostly near 0 with quick dips, another for each number.</summary>
    public static float GetTremble(float time, int number)
    {
        float slow = MathF.Sin((time * 7.3f) + (number * 2.1f));
        float quick = MathF.Sin((time * 17.9f) + (number * 4.7f));
        float sum = 0.5f + (0.3f * slow) + (0.2f * quick);
        return sum * sum;
    }

    private void AddLight(Entity entity, in PropHelper helper)
    {
        if (helper.Cone > 0)
        {
            SpotLight spot = SpotLight.Default();
            spot.Color = helper.Color;
            spot.Intensity = helper.Intensity;
            spot.Range = helper.Range;
            spot.OuterConeAngle = helper.Cone;
            spot.InnerConeAngle = helper.Cone * 0.7f;
            spot.CastsShadows = helper.Shadows;
            _game.Graphics!.Lights.AddSpot(entity, in spot);
            return;
        }

        PointLight point = PointLight.Default();
        point.Color = helper.Color;
        point.Intensity = helper.Intensity;
        point.Range = helper.Range;
        point.CastsShadows = helper.Shadows;
        _game.Graphics!.Lights.AddPoint(entity, in point);
    }
}
