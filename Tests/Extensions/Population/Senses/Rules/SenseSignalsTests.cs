using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Tests.Rules;

/// <summary>What the senses do to who has them: the signals a state tree gets, the places it searches and the head that turns.</summary>
public sealed class SenseSignalsTests : IDisposable
{
    private const string Guard = """
        {
          "turnSeconds": 1,
          "keys": [ "Guard.Goal", "Senses.Point", "Senses.Subject" ],
          "targetKey": "Senses.Subject",
          "states": [
            { "name": "Guard.Rest", "tasks": [ { "type": "wait", "seconds": 1000 } ],
              "transitions": [ { "signal": "Senses.Suspicious", "to": "Guard.Chase" }, { "signal": "Senses.Sure", "to": "Guard.Chase" } ] },
            { "name": "Guard.Chase", "tasks": [ { "type": "wait", "seconds": 1000 } ],
              "transitions": [ { "signal": "Senses.Lost", "to": "Guard.Search" }, { "signal": "Senses.Calm", "to": "Guard.Rest" } ] },
            { "name": "Guard.Search", "tasks": [ { "type": "pickSearchPoint", "around": "Senses.Point", "radius": 4, "most": 3, "into": "Guard.Goal" } ],
              "transitions": [ { "on": "succeeded", "to": "Guard.Give" }, { "on": "failed", "to": "Guard.Rest" } ] },
            { "name": "Guard.Give", "tasks": [ { "type": "wait", "seconds": 0.5 } ],
              "transitions": [ { "on": "succeeded", "to": "Guard.Search" } ] }
          ]
        }
        """;

    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AStateTreeIsSignalledAsItsTopSubjectRisesAndFindsWhoAndWhereOnItsBoard()
    {
        _builder.WithFile("Guard.slstates", Guard).Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        _builder.Think(keeper, "Guard.slstates");
        _builder.Run(0.5f);
        Entity player = _builder.Player(new Vector3(0, 0, 3));
        _builder.Frame();
        _builder.Game.Behaviour.IsIn(keeper, _builder.Tag("Guard.Rest")).Should().BeTrue();

        _builder.Run(3);

        BehaviourValue point = _builder.Game.Behaviour.GetValue(keeper, _builder.Tag("Senses.Point"));
        _builder.Game.Behaviour.IsIn(keeper, _builder.Tag("Guard.Chase")).Should().BeTrue();
        _builder.Game.Behaviour.GetTarget(keeper).Should().Be(player);
        point.AsPoint.Should().Be(new Vector3(0, 0, 3));
    }

    [Fact]
    public void ASearcherIsGivenThreeWalkablePlacesRoundTheLastOneAndThenGivesUp()
    {
        _builder.WithFile("Guard.slstates", Guard).Build();
        _builder.Floor(20);
        Entity keeper = _builder.Keeper(Vector3.Zero);
        _builder.Think(keeper, "Guard.slstates");
        Entity player = _builder.Player(new Vector3(0, 0, 4));
        _builder.Run(3);
        _builder.Game.Navigation.Paths.IsReady.Should().BeTrue();

        _builder.Put(player, new Vector3(0, 0, -30));
        List<Vector3> places = new List<Vector3>();
        Tag goal = _builder.Tag("Guard.Goal");
        for (int i = 0; i < 480; i++)
        {
            _builder.Frame();
            BehaviourValue given = _builder.Game.Behaviour.GetValue(keeper, goal);
            if (given.Kind == BehaviourValueKindType.Point && (places.Count == 0 || places[places.Count - 1] != given.AsPoint))
            {
                places.Add(given.AsPoint);
            }
        }

        places.Should().HaveCount(3).And.OnlyHaveUniqueItems();
        for (int i = 0; i < places.Count; i++)
        {
            Vector3.Distance(places[i], new Vector3(0, 0, 4)).Should().BeInRange(1.5f, 4.5f);
        }

        _builder.Game.Behaviour.IsIn(keeper, _builder.Tag("Guard.Rest")).Should().BeTrue("it gave all its places");
    }

    [Fact]
    public void TheHeadTurnsToWhatIsOnTheMindAndBackOnceItCalmed()
    {
        _builder.Build();
        SensesDescription senses = SensesDescription.Default();
        senses.CalmSeconds = 1;
        senses.HoldSeconds = 0;
        Entity keeper = _builder.Keeper(Vector3.Zero, SensesExtensionTestsBuilder.Eyes(), in senses);
        senses.Watch = false;
        Entity stiff = _builder.Keeper(new Vector3(0.5f, 0, 0), SensesExtensionTestsBuilder.Eyes(), in senses);
        AnimatorTable animators = _builder.Game.Animation.Animators;
        animators.Add(keeper, new AnimatorDescription());
        animators.Add(stiff, new AnimatorDescription());
        Entity player = _builder.Player(new Vector3(0, 0, 3));
        _builder.Run(1);
        animators.ClearTarget(keeper, AnimationTargets.Look).Should().BeTrue("it looks at the player");
        animators.ClearTarget(stiff, AnimationTargets.Look).Should().BeFalse("it does not watch");

        _builder.Run(0.1f);
        _builder.Put(player, new Vector3(0, 0, -30));
        _builder.Run(4);

        animators.ClearTarget(keeper, AnimationTargets.Look).Should().BeFalse("it calmed and lets its head go");
    }
}
