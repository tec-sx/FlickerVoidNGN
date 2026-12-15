using System;
using System.IO;
using System.Linq;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tests.Logic;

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
                { "type": "scope", "id": "body", "scope": "FullBody" },
                { "type": "output", "id": "output" }
              ],
              "links": [{ "from": "body", "to": "output", "input": "Pose" }],
              "parameters": {
                "Gait": { "default": 1, "binding": { "from": "Motion.Speed", "remap": { "from": [0, 4], "to": [0, 1] }, "smoothing": 0.2 } }
              },
              "machines": {
                "Locomotion": {
                  "scope": "FullBody",
                  "states": { "Idle": {}, "Move": { "blendIn": 0.3 }, "Wave": { "plays": "Wave.fvclip", "whenBusy": "queue" } },
                  "transitions": [
                    { "from": "Idle", "to": "Move", "conditions": [{ "type": "parameter", "parameter": "Gait", "compare": "greater", "value": 0.1 }], "heldFor": 0.1, "curve": "linear", "sync": "phase" },
                    { "to": "Wave", "conditions": [{ "type": "animationTag", "tag": "Gesture.Wave" }, { "type": "fact", "fact": "Hero.Awake" }], "priority": 2 },
                    { "from": "Wave", "to": "Idle", "conditions": [{ "type": "stateDone" }] }
                  ]
                }
              }
            }
            """;
        TagRegistry tags = new TagRegistry();
        tags.Declare("Gesture.Wave");
        tags.Declare("Hero.Awake");

        PoseGraphFile file = AnimationTestFiles.ReadGraph(Json, tags);

        file.Parameters["Gait"].Binding!.Remap!.Apply(2).Should().Be(0.5f);
        SetupMachine machine = file.Machines["Locomotion"];
        machine.States["Wave"].WhenBusy.Should().Be(WhenBusy.Queue);
        machine.Transitions[0].Conditions.Single().Should().BeOfType<ParameterCondition>().Which.Value.Should().Be(0.1f);
        machine.Transitions[0].Curve.Should().Be(FadeCurve.Linear);
        machine.Transitions[1].Conditions[0].Should().BeOfType<AnimationTagCondition>().Which.Tag.Should().Be(tags.Get("Gesture.Wave"));
        machine.Transitions[1].Conditions[1].Should().BeOfType<RuleCondition>().Which.Condition.Should().BeOfType<FactIs>();
        machine.Transitions[1].Priority.Should().Be(2);
        machine.Transitions[2].Conditions.Single().Should().BeOfType<StateDoneCondition>();
    }
}
