using Straylight.Framework;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Atmosphere;

/// <summary>
/// The environment's frame, after the frame's end and before the mood is built: the clock told to the facts <c>Time.Hour</c> (the whole
/// hour) and <c>Time.Day</c> as they change, and the hour's light laid where the game has presentation. It runs while paused and while
/// editing, so the editor shows the hour's light.
/// </summary>
internal sealed class AtmosphereSystem : GameSystem
{
    private readonly WorldClock _clock;
    private readonly FactDatabase _facts;
    private readonly DayLight? _light;
    private readonly Tag _hourFact;
    private readonly Tag _dayFact;

    public AtmosphereSystem(Game game, DayLight? light)
        : base("Atmosphere")
    {
        _clock = game.Clock;
        _facts = game.Facts;
        _light = light;
        _hourFact = game.Tags.Declare("Time.Hour");
        _dayFact = game.Tags.Declare("Time.Day");
        RunsWhilePaused = true;
        RunsWhileEditing = true;
    }

    public override void Update(in FrameTime time)
    {
        FactValue hour = FactValue.From((int)_clock.Hour);
        FactValue day = FactValue.From(_clock.Day);
        _facts.Set(_hourFact, hour);
        _facts.Set(_dayFact, day);
        if (_light is not null)
        {
            _light.Update();
        }
    }
}
