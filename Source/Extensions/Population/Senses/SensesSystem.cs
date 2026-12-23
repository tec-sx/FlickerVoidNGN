using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Hearing;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework;
using Straylight.Framework.Events;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses;

/// <summary>
/// The senses' parts and their pass, once a frame after the Framework's own look and before the animation, so a head turned now is
/// drawn turned now: marks end, steps are made, then each sense adds to what people have in mind, which settles last. It counts the
/// game's seconds and stands still while anything holds it, so no one grows warier while the player reads.
/// </summary>
internal sealed class SensesSystem : GameSystem
{
    public readonly LightSampler Light;
    public readonly SightScreens Screens;
    public readonly MarkList Marks;
    public readonly SubjectTable Subjects;
    public readonly SoundGraph Sounds;
    public readonly StepTable Steps;
    public readonly AwarenessTable Awareness;
    public readonly SightSense Sight;
    public readonly HearingSense Hearing;

    /// <summary>Who holds the senses, by tag.</summary>
    public readonly List<Tag> Holds = new List<Tag>();

    /// <summary>The ways through buildings; null in a game without the Architect.</summary>
    public BuildingWays? Ways;

    private readonly Game _game;
    private readonly LogCategory _log;
    private readonly SmellSense _smell;
    private readonly Telling _telling;
    private readonly EventList<StepEvent> _steps;
    private bool _isLit;

    public SensesSystem(Game game, SensesSettings settings)
        : base("Senses")
    {
        _game = game;
        _log = game.Engine.Log.Category("Senses");
        EventList<AwarenessEvent> events = game.Events.Declare<AwarenessEvent>(this);
        EventList<WitnessEvent> witnessed = game.Events.Declare<WitnessEvent>(this);
        _steps = game.Events.Declare<StepEvent>(this);
        Light = new LightSampler(game.Physics, settings);
        Screens = new SightScreens(game.Transforms, settings);
        Marks = new MarkList(game.EntityTags, settings);
        Subjects = new SubjectTable(game, settings, Light, Marks);
        Marks.Subjects = Subjects;
        Sounds = new SoundGraph(game, settings);
        Steps = new StepTable(game, settings, Subjects, _steps);
        Awareness = new AwarenessTable(game, Subjects, Marks, events, witnessed);
        Sight = new SightSense(game, settings, Awareness, Subjects, Screens);
        Hearing = new HearingSense(game, settings, Awareness, Sounds);
        _smell = new SmellSense(game, settings, Awareness, Sounds);
        _telling = new Telling(game, settings, Awareness, Sounds);
    }

    public override void Update(in FrameTime time)
    {
        _game.Events.Clear(this);
        float seconds = time.Seconds;
        if (Holds.Count > 0 || seconds <= 0)
        {
            return;
        }

        LightingMood? mood = null;
        if (_game.Direction is not null)
        {
            mood = _game.Direction.Mood.Current;
            if (!_isLit)
            {
                // The game's first picture lays the mood after this: until then a night would be as light as day.
                _isLit = true;
                return;
            }
        }

        LookAround(mood);
        Marks.Update(seconds);
        Steps.Update(seconds);
        Awareness.Begin();
        Subjects.Update(seconds, mood);
        Sight.Update(seconds);
        Hearing.Update(seconds);
        _smell.Update(seconds);
        _telling.Update(seconds);
        Awareness.Settle(seconds);
        if (_game.Lines.On)
        {
            SensesLines.Draw(_game, Awareness);
        }
    }
    /// <summary>Takes the light, the fog, the rain and the doors as they are now, for whoever asks of a place next.</summary>
    public void LookAround(LightingMood? mood)
    {
        RenderScene scene = _game.Lighting.GetScene(RenderLayers.World);
        Light.SetSource(scene, mood);
        Screens.SetSource(scene, mood);
        if (Ways is not null && Ways.Update() && Ways.LeftOut > 0 && _log.IsOn(LogLevel.Warning))
        {
            _log.Write(LogLevel.Warning, Ways.LeftOut + " openings of buildings are more than the " + SoundGraph.MostPortals + " ways sound may have, so sound goes through walls there.");
        }

        Sounds.Begin(mood);
        Subjects.SetMood(mood);
    }
}
