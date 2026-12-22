using System.Numerics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Framework.Tests.Behaviour;

public class BehaviourManagerTests
{
    [Fact]
    public void AnAgentEntersTheTreesFirstStateAtTheNextUpdate()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);

        behaviour.Add(resident, tree);
        Tag before = behaviour.GetState(resident);
        behaviour.Update(0.1f);

        behaviour.Has(resident).Should().BeTrue();
        before.IsNone.Should().BeTrue();
        behaviour.GetState(resident).Should().Be(builder.Tags.Get("Resident.Rest"));
        behaviour.Events.Length.Should().Be(1);
        behaviour.Events[0].Type.Should().Be(BehaviourEventType.Entered);
        behaviour.Events[0].Agent.Should().Be(resident);
    }

    [Fact]
    public void AStateWhoseTasksEndedMovesTheAgentOnAtTheNextUpdate()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        behaviour.Add(resident, tree);

        behaviour.Update(0.1f);
        behaviour.Update(1);
        behaviour.Update(1.5f);
        Tag afterTheWait = behaviour.GetState(resident);
        behaviour.Update(0.1f);

        afterTheWait.Should().Be(builder.Tags.Get("Resident.Rest"));
        behaviour.GetState(resident).Should().Be(builder.Tags.Get("Resident.Walk"));
        builder.Calls.Should().Equal("Enter 1", "Update 1");
    }

    [Fact]
    public void ATaskIsCalledOnceAFrameWithEveryAgentInItsState()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Tag seen = builder.Tags.Get("Signal.Seen");
        Entity[] residents = new Entity[100];
        for (int i = 0; i < residents.Length; i++)
        {
            residents[i] = builder.CreateAgent((ulong)i + 1);
            behaviour.Add(residents[i], tree);
        }

        behaviour.Update(0.1f);
        behaviour.Signal(residents, seen);
        behaviour.Update(0.1f);
        behaviour.Update(0.1f);

        builder.Calls.Should().Equal("Enter 100", "Update 100", "Update 100");
        behaviour.IsIn(residents[42], builder.Tags.Get("Resident.Watch")).Should().BeTrue();
        behaviour.GetState(residents[42]).Should().Be(builder.Tags.Get("Resident.Watch.Stare"));
    }

    [Fact]
    public void EnteringAStateWithChildrenEntersTheFirstWhoseConditionsHold()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        behaviour.Add(resident, tree);
        builder.Facts.Set(builder.Tags.Get("Status.Drunk"), FactValue.From(true));
        behaviour.Update(0.1f);

        behaviour.Signal(resident, builder.Tags.Get("Signal.Seen"));
        behaviour.Update(0.1f);

        behaviour.GetState(resident).Should().Be(builder.Tags.Get("Resident.Watch.Drunk"));
        behaviour.GetValue(resident, builder.Tags.Get("Resident.Home")).AsNumber.Should().Be(3);
    }

    [Fact]
    public void ASignalNoLiveStateListensForChangesNothing()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        behaviour.Add(resident, tree);
        behaviour.Update(0.1f);

        behaviour.Signal(resident, builder.Tags.Get("Signal.Heard"));
        behaviour.Signal(resident, builder.Tags.Get("Signal.Lost"));
        behaviour.Update(0.1f);

        behaviour.GetState(resident).Should().Be(builder.Tags.Get("Resident.Rest"));
        behaviour.Statistics.Transitions.Should().Be(0);
    }

    [Fact]
    public void LeavingAStateTellsItsTasksOnceForEveryAgentThatLeft()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity first = builder.CreateAgent(1);
        Entity second = builder.CreateAgent(2);
        behaviour.Add(first, tree);
        behaviour.Add(second, tree);
        behaviour.Update(0.1f);
        behaviour.Signal(new Entity[] { first, second }, builder.Tags.Get("Signal.Seen"));
        behaviour.Update(0.1f);
        builder.Calls.Clear();

        behaviour.Signal(new Entity[] { first, second }, builder.Tags.Get("Signal.Lost"));
        behaviour.Update(0.1f);

        builder.Calls.Should().Equal("Leave 2");
        behaviour.GetState(first).Should().Be(builder.Tags.Get("Resident.Rest"));
    }

    [Fact]
    public void AnAgentEnteringAndLeavingInOneFrameIsNeverSeenByTheTask()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        behaviour.Add(resident, tree);
        behaviour.Update(0.1f);

        behaviour.Signal(resident, builder.Tags.Get("Signal.Seen"));
        behaviour.Signal(resident, builder.Tags.Get("Signal.Lost"));
        behaviour.Update(0.1f);

        builder.Calls.Should().BeEmpty();
        behaviour.GetState(resident).Should().Be(builder.Tags.Get("Resident.Rest"));
    }

    [Fact]
    public void TurnsAreCappedByTheDecisionsAFrameMayTake()
    {
        string waiting = """
            {
              "turnSeconds": 0.5,
              "states": [
                { "name": "Door.Closed", "transitions": [ { "to": "Door.Open", "conditions": [ { "type": "fact", "fact": "Status.Drunk" } ] } ] },
                { "name": "Door.Open" }
              ]
            }
            """;
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder().WithFile("Trees/Door.slstates", waiting);
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Door.slstates");
        behaviour.DecisionsPerFrame = 3;
        Entity[] doors = new Entity[10];
        for (int i = 0; i < doors.Length; i++)
        {
            doors[i] = builder.CreateAgent((ulong)i + 1);
            behaviour.Add(doors[i], tree);
        }

        behaviour.Update(0.1f);
        builder.Facts.Set(builder.Tags.Get("Status.Drunk"), FactValue.From(true));
        behaviour.Update(1);
        int firstFrame = behaviour.Statistics.Decisions;
        behaviour.Update(0.01f);
        behaviour.Update(0.01f);
        behaviour.Update(0.01f);

        firstFrame.Should().Be(3);
        for (int i = 0; i < doors.Length; i++)
        {
            behaviour.GetState(doors[i]).Should().Be(builder.Tags.Get("Door.Open"));
        }
    }

    [Fact]
    public void AnAgentKeepsItsOwnValues()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        Entity fox = builder.CreateAgent(2);
        behaviour.Add(resident, tree);
        Tag target = builder.Tags.Get("Resident.Target");
        Tag home = builder.Tags.Get("Resident.Home");

        behaviour.SetValue(resident, target, BehaviourValue.From(fox));
        behaviour.SetValue(resident, home, BehaviourValue.From(new Vector3(1, 2, 3)));
        Action undeclared = () => behaviour.SetValue(resident, builder.Tags.Get("Status.Drunk"), BehaviourValue.From(1f));

        behaviour.GetValue(resident, target).AsEntity.Should().Be(fox);
        behaviour.GetTarget(resident).Should().Be(fox);
        behaviour.GetValue(resident, home).AsPoint.Should().Be(new Vector3(1, 2, 3));
        undeclared.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AnEndTransitionEndsTheTreeAndTheAgentLeavesTheTable()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        Entity other = builder.CreateAgent(2);
        behaviour.Add(resident, tree);
        behaviour.Add(other, tree);
        behaviour.Update(0.1f);
        behaviour.Signal(resident, builder.Tags.Get("Signal.Seen"));
        behaviour.Update(0.1f);

        behaviour.Signal(resident, builder.Tags.Get("Signal.Gone"));
        behaviour.Update(0.1f);

        behaviour.Has(resident).Should().BeFalse();
        behaviour.Has(other).Should().BeTrue();
        behaviour.GetState(other).Should().Be(builder.Tags.Get("Resident.Rest"));
        BehaviourEvent last = behaviour.Events[behaviour.Events.Length - 1];
        last.Type.Should().Be(BehaviourEventType.Ended);
        last.Agent.Should().Be(resident);
    }

    [Fact]
    public void DestroyedAgentsAreRemovedAtTheFramesEnd()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity first = builder.CreateAgent(1);
        Entity second = builder.CreateAgent(2);
        behaviour.Add(first, tree);
        behaviour.Add(second, tree);
        behaviour.Update(0.1f);

        builder.Entities.Destroy(first);
        behaviour.RemoveDestroyed(builder.Entities.Destroyed);
        behaviour.Update(0.1f);

        behaviour.Has(first).Should().BeFalse();
        behaviour.GetState(second).Should().Be(builder.Tags.Get("Resident.Rest"));
        behaviour.Statistics.Agents.Should().Be(1);
    }

    [Fact]
    public void ASaveKeepsEachAgentsStateTimeAndValues()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        Entity fox = builder.CreateAgent(2);
        behaviour.Add(resident, tree);
        behaviour.Update(0.1f);
        behaviour.Update(1.5f);
        behaviour.SetValue(resident, builder.Tags.Get("Resident.Target"), BehaviourValue.From(fox));
        BehaviourSection section = new BehaviourSection(behaviour);
        SaveWriter writer = new SaveWriter(builder.Tags);
        section.Write(writer);
        behaviour.Signal(resident, builder.Tags.Get("Signal.Seen"));
        behaviour.Update(0.1f);
        behaviour.SetValue(resident, builder.Tags.Get("Resident.Target"), BehaviourValue.From(resident));

        SaveReader reader = new SaveReader(writer.Written, builder.Tags);
        section.Read(ref reader, section.Version);
        Tag laidBack = behaviour.GetState(resident);
        behaviour.Update(0.6f);
        Tag afterTheWait = behaviour.GetState(resident);
        behaviour.Update(0.1f);

        laidBack.Should().Be(builder.Tags.Get("Resident.Rest"));
        behaviour.GetTarget(resident).Should().Be(fox);
        afterTheWait.Should().Be(builder.Tags.Get("Resident.Rest"));
        behaviour.GetState(resident).Should().Be(builder.Tags.Get("Resident.Walk"));
    }

    [Fact]
    public void AStateWhoseEndNoTransitionTakesStartsTheTreeAgain()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");
        Entity resident = builder.CreateAgent(1);
        behaviour.Add(resident, tree);
        builder.Facts.Set(builder.Tags.Get("Status.Drunk"), FactValue.From(true));
        behaviour.Update(0.1f);
        behaviour.Signal(resident, builder.Tags.Get("Signal.Seen"));
        behaviour.Update(0.1f);

        behaviour.Update(0.1f);

        behaviour.GetState(resident).Should().Be(builder.Tags.Get("Resident.Rest"));
        behaviour.Statistics.Transitions.Should().Be(1);
    }

    [Fact]
    public void ApplyEffectsAppliesToEachAgentAsItEnters()
    {
        string tree = """
            {
              "states": [
                { "name": "Guard.Alert", "tasks": [ { "type": "applyEffects", "effects": [ { "type": "setFact", "fact": "Status.Drunk", "value": true } ] } ] }
              ]
            }
            """;
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder().WithFile("Trees/Guard.slstates", tree);
        BehaviourManager behaviour = builder.Build();
        Entity guard = builder.CreateAgent(1);
        behaviour.Add(guard, behaviour.LoadTree("Trees/Guard.slstates"));

        behaviour.Update(0.1f);

        builder.Facts.Get(builder.Tags.Get("Status.Drunk")).AsBool.Should().BeTrue();
    }

    [Fact]
    public void ATreeNamingAStateItDoesNotHaveIsNotLoaded()
    {
        string tree = """
            { "states": [ { "name": "Guard.Idle", "transitions": [ { "to": "Guard.Dance" } ] } ] }
            """;
        string task = """
            { "states": [ { "name": "Guard.Idle", "tasks": [ { "type": "dance" } ] } ] }
            """;
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder().WithFile("Trees/Guard.slstates", tree).WithFile("Trees/Dancer.slstates", task);
        BehaviourManager behaviour = builder.Build();

        Action state = () => behaviour.LoadTree("Trees/Guard.slstates");
        Action kind = () => behaviour.LoadTree("Trees/Dancer.slstates");

        state.Should().Throw<ResourceException>().WithMessage("*Guard.Dance*");
        kind.Should().Throw<ResourceException>().WithMessage("*dance*");
    }

    [Fact]
    public void StatesAreLaidOutSoEverythingUnderAStateIsOneRun()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();

        StateTree tree = behaviour.LoadTree("Trees/Resident.slstates");

        tree.Count.Should().Be(5);
        int watch = tree.Find(builder.Tags.Get("Resident.Watch"));
        int stare = tree.Find(builder.Tags.Get("Resident.Watch.Stare"));
        tree.IsUnder(stare, watch).Should().BeTrue();
        tree.Ends[watch].Should().Be(5);
        tree.GetTransitions(watch).Length.Should().Be(2);
        tree.GetTasks(stare).Length.Should().Be(1);
        tree.HasTurns.Should().BeFalse();
        tree.Signals.Length.Should().Be(3);
    }

    [Fact]
    public void AStateEnteredBeforeASaveIsNotEnteredAgainByTheLoad()
    {
        string tree = """
            { "states": [ { "name": "Resident.Rest", "tasks": [
                { "type": "applyEffects", "effects": [ { "type": "addFact", "fact": "Purse.Gold", "amount": 10 } ] },
                { "type": "record" }, { "type": "wait", "seconds": 100 } ] } ] }
            """;
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder().WithFile("Trees/Gift.slstates", tree);
        Tag gold = builder.Tags.Declare("Purse.Gold");
        BehaviourManager behaviour = builder.Build();
        Entity resident = builder.CreateAgent(1);
        behaviour.Add(resident, behaviour.LoadTree("Trees/Gift.slstates"));
        behaviour.Update(0.1f);
        BehaviourSection section = new BehaviourSection(behaviour);

        for (int i = 0; i < 3; i++)
        {
            SaveWriter writer = new SaveWriter(builder.Tags);
            section.Write(writer);
            SaveReader reader = new SaveReader(writer.Written, builder.Tags);
            section.Read(ref reader, section.Version);
            behaviour.Update(0.1f);
        }

        builder.Facts.GetInt(gold).Should().Be(10);
        builder.Calls.Should().ContainSingle(call => call.StartsWith("Enter"));
        behaviour.Remove(resident);
        behaviour.Update(0.1f);
        builder.Calls.Should().Contain("Leave 1");
    }

    [Fact]
    public void AStateThatEndsAtOnceWithNoWayOnIsToldOnce()
    {
        string tree = """
            { "states": [ { "name": "Resident.Rest", "tasks": [ { "type": "applyEffects", "effects": [] } ] } ] }
            """;
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder().WithFile("Trees/Once.slstates", tree);
        BehaviourManager behaviour = builder.Build();
        behaviour.Add(builder.CreateAgent(1), behaviour.LoadTree("Trees/Once.slstates"));

        for (int i = 0; i < 10; i++)
        {
            behaviour.Update(0.1f);
        }

        builder.Resources.Lines.Should().ContainSingle(line => line.Contains("Trees/Once.slstates") && line.Contains("Resident.Rest"));
    }

    [Fact]
    public void AValueOfAnEntityThatRunsNoTreeIsNotSet()
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder();
        BehaviourManager behaviour = builder.Build();
        behaviour.LoadTree("Trees/Resident.slstates");

        bool set = behaviour.SetValue(builder.CreateAgent(1), builder.Tags.Get("Resident.Home"), BehaviourValue.From(3));

        set.Should().BeFalse();
    }

    [Fact]
    public void NoWrongValueInATreePassesUntold()
    {
        const string Sample = """
            { "turnSeconds": 0.5, "keys": [ "Guard.Post", "Guard.Mood" ], "targetKey": "Guard.Post",
              "states": [ { "name": "Guard.Idle", "conditions": [ { "type": "hasTag", "tag": "Status.Drunk", "on": "target" } ],
                "tasks": [ { "type": "setValue", "key": "Guard.Mood", "number": 2 } ],
                "transitions": [ { "to": "Guard.Walk", "on": "completed", "conditions": [ { "type": "hasTag", "tag": "Status.Drunk" } ] } ],
                "children": [ { "name": "Guard.Walk", "tasks": [ { "type": "wait", "seconds": 1 } ], "transitions": [ { "to": "root", "signal": "Bell.Rung" } ] } ] } ] }
            """;

        SweepResult result = Sweep.Run(Sample, ReadsWithAWord, TimeSpan.FromSeconds(5));

        result.Thrown.Should().BeEmpty(result.ToString());
        result.Hung.Should().BeEmpty(result.ToString());
        result.SilentWrongKinds.Should().BeEmpty(result.ToString());
    }

    private static bool ReadsWithAWord(SweepCase item)
    {
        using BehaviourManagerTestsBuilder builder = new BehaviourManagerTestsBuilder().WithFile("Trees/Case.slstates", item.Json);
        builder.Tags.Declare("Bell.Rung");
        builder.Tags.Declare("Status.Drunk");
        BehaviourManager behaviour = builder.Build();
        try
        {
            behaviour.LoadTree("Trees/Case.slstates");
            return false;
        }
        catch (ResourceException)
        {
            return true;
        }
    }
}
