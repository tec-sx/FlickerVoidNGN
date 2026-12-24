using System;
using System.Globalization;
using Straylight.Engine.Input;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// A hand that does what it is told, one thing every half second (<c>--press 0x3,Enter,Tab,228:96</c>), for a run with nobody at the keys and
/// for pictures of the menus: a number clicks on the entity with that id, two click on that pixel, a key's name presses the key and any other word waits.
/// </summary>
internal sealed class PressingHand : Hand
{
    private const double First = 1;
    private const double Between = 0.5;

    private readonly string[] _presses;
    private int _next;
    private Key _held;
    private bool _clicked;
    private double _nextAt = First;

    public PressingHand(Game game, string presses)
        : base(game)
    {
        _presses = presses.Split(',');
    }

    public override void Update(in FrameTime time)
    {
        if (_held != Key.Unknown)
        {
            Add(InputEvent.KeyUp(_held));
            _held = Key.Unknown;
        }

        if (_clicked)
        {
            Add(InputEvent.ButtonUp(MouseButton.Left));
            _clicked = false;
        }

        double now = Game.Engine.Time.Total.TotalSeconds;
        if (_next == _presses.Length || now < _nextAt)
        {
            return;
        }

        _nextAt = now + Between;
        string press = _presses[_next];
        _next++;
        if (press.StartsWith("0x", StringComparison.Ordinal))
        {
            ulong id = Convert.ToUInt64(press, 16);
            Entity thing = Game.Names.Find(new EntityId(id));
            ClickOn(thing);
            _clicked = true;
            return;
        }

        int colon = press.IndexOf(':');
        if (colon > 0)
        {
            float x = float.Parse(press.AsSpan(0, colon), CultureInfo.InvariantCulture);
            float y = float.Parse(press.AsSpan(colon + 1), CultureInfo.InvariantCulture);
            Add(InputEvent.MouseMoved(x, y));
            Add(InputEvent.ButtonDown(MouseButton.Left));
            _clicked = true;
            return;
        }

        Key key;
        if (Enum.TryParse(press, out key))
        {
            Add(InputEvent.KeyDown(key));
            _held = key;
        }
    }
}
