using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Character.Stances;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Tests.Timelines;
using static Straylight.Framework.Gameplay.Animation.Tests.Timelines.TimelineTestsBuilder;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Gameplay.Character.Tests.Stances;

/// <summary>
/// The Animation tests' timelines (<see cref="TimelineTestsBuilder"/>: the Hero reaching with its left arm toward the Door) with
/// the Character extension loaded as the animation is made, finding no ground; the finder is asked as the timeline player asks it.
/// </summary>
internal sealed class StanceFinderTestsBuilder : IDisposable
{
    private readonly TimelineTestsBuilder _timelines = new();

    public StanceFinderTestsBuilder()
    {
        _timelines.WithReach().WithExtension(Load);
    }

    public CharacterExtension Extension { get; } = new();

    public StanceFinder Stances => Extension.Stances ?? throw new InvalidOperationException("Build first.");

    public TimelineTestsBuilder Timelines => _timelines;

    public TimelinePlayer Player => _timelines.Timelines;

    public Entity Hero => _timelines.Hero;

    public Entity Door => _timelines.Door;

    public StanceFinderTestsBuilder WithScale(float scale)
    {
        _timelines.WithScale(scale);
        return this;
    }

    public StanceFinderTestsBuilder WithReachPoint(ReachPoint point)
    {
        _timelines.WithReachPoint(point);
        return this;
    }

    /// <summary>Builds the Hero's setup with the timeline as <see cref="TimelineTestsBuilder.Name"/>.</summary>
    public void Build(string timeline)
    {
        _timelines.WithTimeline(Name, timeline).Build();
    }

    /// <summary>The place of the name on the Door, as the timeline player asks the finder for it while the Hero plays the timeline.</summary>
    public bool TryFind(string place, out AnimationTarget found)
    {
        Timeline timeline = Player.FindTimeline(Hero, Name) ?? throw new InvalidOperationException("The Hero has no timeline " + Name + ".");
        PlaceAsk ask = new(Door, place, Hero, timeline);
        return Stances.TryFind(in ask, out found);
    }

    /// <summary>A timeline of the lanes whose player stands before the Door's Reach with its left arm.</summary>
    public static string Reaching(params string[] lanes)
    {
        string stance = "\"stance\": { \"at\": " + Place("Door", TimelinePlace.Reach) + ", \"limb\": " + Quote(Limb) + " }";
        return TimelineOf("", stance, lanes);
    }

    /// <summary>The Hero's left arm reaching for the Door's Reach for a second.</summary>
    public static string Reach()
    {
        return Clip("reach", 0, 1, "\"limb\": " + Quote(Limb) + ", \"target\": " + Place("Door", TimelinePlace.Reach));
    }

    /// <summary>The timeline's JSON read with the stance block registered, which must read without problems.</summary>
    public static TimelineFile ReadWithStance(string json)
    {
        TagRegistry tags = new();
        AnimationTypes types = new();
        types.RegisterTimelineBlock(TimelineStance.Name, TimelineStance.Create);
        AnimationReader reader = new("Test", tags, new RuleTypes(tags), types);
        using JsonDocument document = JsonDocument.Parse(json);
        TimelineFile file = new();
        file.Read(document.RootElement, reader);
        reader.Problems.Should().BeEmpty();
        return file;
    }

    public static ReachPoint Point(Vector3 point, Vector3 face, bool twoSided, float span = 0)
    {
        ReachPoint reach = new();
        reach.Point = point;
        reach.Face = face;
        reach.TwoSided = twoSided;
        reach.Span = span;
        return reach;
    }

    public void Dispose()
    {
        _timelines.Dispose();
    }

    private void Load(AnimationManager animation)
    {
        Extension.Load(animation, null, _timelines.Manager.Transforms, _timelines.Manager.Entities);
    }
}
