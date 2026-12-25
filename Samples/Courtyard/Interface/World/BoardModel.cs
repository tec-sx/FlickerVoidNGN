using Straylight.Framework.Elements.Models;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Lights;

namespace Straylight.Samples.Courtyard.Interface.World;

/// <summary>What the board in the yard shows (World/Board.slview): how often the bell rang, and the lantern, which its switch turns on and off.</summary>
public sealed partial class BoardModel : ViewModel
{
    private readonly LightTable _lights;
    private Entity _lantern;
    private int _rings;

    public BoardModel(LightTable lights)
    {
        _lights = lights;
    }

    /// <summary>The light the switch is for, another one once a load brings a new one.</summary>
    public Entity Lantern
    {
        get
        {
            return _lantern;
        }

        set
        {
            if (_lantern != value)
            {
                _lantern = value;
                Changed();
            }
        }
    }

    public int Rings
    {
        get
        {
            return _rings;
        }

        set
        {
            Set(ref _rings, value);
        }
    }

    public bool IsLit
    {
        get
        {
            return _lights.Has(_lantern) && _lights.IsOn(_lantern);
        }
    }

    public void Switch()
    {
        if (_lights.Has(_lantern))
        {
            _lights.SetOn(_lantern, !_lights.IsOn(_lantern));
            Changed();
        }
    }
}
