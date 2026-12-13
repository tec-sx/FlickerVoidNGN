using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Logic;

public sealed class StateMachineTests
{
    private static readonly string[] Scopes = ["FullBody", "UpperBody"];

    [Fact]
    public void PlaysIntoTheScopeOfItsOwnNameWhenItNamesNone()
    {
        SetupMachine machine = StateMachineTestsBuilder.Machine("Idle");
        machine.Scope = "";

        StateMachine compiled = StateMachine.Compile("FullBody", machine, Scopes);

        compiled.Scope.Should().Be("FullBody");
        compiled.Entry.Should().Be(0);
    }

    [Fact]
    public void SpreadsGroupAndAnyStateTransitionsToTheirStatesButTheOneEntered()
    {
        SetupMachine machine = StateMachineTestsBuilder.Machine("Idle", "Walk", "Fall");
        machine.Groups["Ground"] = ["Idle", "Walk"];
        machine.Transitions.Add(new SetupTransition { From = "Ground", To = "Fall" });
        machine.Transitions.Add(new SetupTransition { To = "Idle" });

        StateMachine compiled = StateMachine.Compile("Locomotion", machine, Scopes);

        compiled.GetOutgoing(0).ToArray().Should().Equal(0);
        compiled.GetOutgoing(1).ToArray().Should().Equal(0, 1);
        compiled.GetOutgoing(2).ToArray().Should().Equal(1);
        compiled.MostOutgoing.Should().Be(2);
    }

    [Fact]
    public void GivesAStatesMotionItsNameWhenItNamesNone()
    {
        SetupMachine machine = StateMachineTestsBuilder.Machine("Idle", "Walk");
        machine.States["Walk"].Motion = "Move";

        StateMachine compiled = StateMachine.Compile("Locomotion", machine, Scopes);

        compiled.GetMotion(0).Should().Be("Idle");
        compiled.GetMotion(1).Should().Be("Move");
    }

    [Theory]
    [InlineData("scope", "isn't one of the setup's scopes")]
    [InlineData("states", "has no states")]
    [InlineData("entry", "starts in Swim")]
    [InlineData("group", "group Ground holds Swim")]
    [InlineData("to", "transition to Swim")]
    [InlineData("from", "from Swim, which is neither")]
    public void RefusesAMachineNamingWhatItDoesNotHave(string fault, string message)
    {
        SetupMachine machine = StateMachineTestsBuilder.WithFault(fault);

        Action compile = () => StateMachine.Compile("Locomotion", machine, Scopes);

        compile.Should().Throw<InvalidDataException>().WithMessage($"*{message}*");
    }

    [Fact]
    public void ReadsASetupsParametersAndMachinesWithTheirConditionsFromItsFile()
    {
        const string Json = """
            {
              "skeleton": "Body.fvskeleton",
              "scopes": ["FullBody"],
              "nodes": [
                { "$type": "scope", "id": "body", "scope": "FullBody" },
                { "$type": "output", "id": "output" }
              ],
              "links": [{ "from": "body", "to": "output", "input": "Pose" }],
              "parameters": {
                "Gait": { "default": 1, "binding": { "from": "Motion.Speed", "remap": { "from": [0, 4], "to": [0, 1] }, "smoothing": 0.2 } }
              },
              "machines": {
                "Locomotion": {
                  "scope": "FullBody",
                  "states": { "Idle": {}, "Move": { "blendIn": 0.3 }, "Wave": { "plays": "Wave.fvclip", "whenBusy": "Queue" } },
                  "transitions": [
                    { "from": "Idle", "to": "Move", "conditions": [{ "$type": "parameter", "parameter": "Gait", "compare": "Greater", "value": 0.1 }], "heldFor": 0.1, "curve": "Linear", "sync": "Phase" },
                    { "to": "Wave", "conditions": [{ "$type": "animationTag", "tag": "Gesture.Wave" }, { "$type": "fact", "fact": "Hero.Awake" }], "priority": 2 },
                    { "from": "Wave", "to": "Idle", "conditions": [{ "$type": "stateDone" }] }
                  ]
                }
              }
            }
            """;
        using Game game = new(NullLoggerFactory.Instance);
        game.AddAnimation();
        JsonObject json = JsonNode.Parse(Json)!.AsObject();

        PoseGraphFile file = PoseGraphFile.Read("Logic.fvanim", json, game.Data);

        file.Parameters["Gait"].Binding!.Remap!.Apply(2).Should().Be(0.5f);
        SetupMachine machine = file.Machines["Locomotion"];
        machine.States["Wave"].WhenBusy.Should().Be(WhenBusy.Queue);
        machine.Transitions[0].Conditions.Single().Should().BeOfType<ParameterCondition>().Which.Value.Should().Be(0.1f);
        machine.Transitions[0].Curve.Should().Be(FadeCurve.Linear);
        machine.Transitions[1].Conditions.Select(static condition => condition.GetType()).Should().Equal(typeof(AnimationTagCondition), typeof(FactCondition));
        machine.Transitions[2].Conditions.Single().Should().BeOfType<StateDoneCondition>();
        byte[] written = PoseGraphFile.Write(file, game.Data);
        JsonObject again = JsonNode.Parse(written)!.AsObject();
        PoseGraphFile.Read("Logic.fvanim", again, game.Data).Machines["Locomotion"].Transitions[1].Priority.Should().Be(2);
    }
}
