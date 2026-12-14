using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups;

/// <summary>
/// Builds the states canvas of a humanoid setup's FullBody machine, counting the edits it reports: Idle (the entry) and Move in a
/// Ground group, Use and Talk beside them; Idle to Move above a speed and back below one held a moment, Use and Talk from Ground
/// and back. A motion map gives Idle and Move variations by tag.
/// </summary>
internal sealed class SetupStatesViewModelTestsBuilder
{
    public PoseGraphFile Setup { get; } = CreateSetup();

    public MotionMapFile Motions { get; } = CreateMotions();

    public int Edits { get; private set; }

    /// <summary>The content's clips and blend spaces, which a state may play.</summary>
    public IReadOnlyList<string> Files { get; set; } = [];

    public SetupMachine Machine => Setup.Machines["FullBody"];

    public SetupStatesViewModel Build()
    {
        MotionStack stack = new([Motions]);
        return new SetupStatesViewModel(Setup, () => Edits++, () => stack, _ => Files);
    }

    private static PoseGraphFile CreateSetup()
    {
        PoseGraphFile setup = new() { Scopes = ["FullBody", "UpperBody"] };
        setup.Parameters["Move.Speed"] = new SetupParameter { Binding = new ParameterBinding { From = "Mover.Speed" } };
        setup.Parameters["Turn.Speed"] = new SetupParameter();
        SetupMachine machine = new() { Scope = "FullBody", Entry = "Idle" };
        machine.States["Idle"] = new SetupState { X = 0, Y = 0 };
        machine.States["Move"] = new SetupState { Motion = "Move", X = 400, Y = 0 };
        machine.States["Use"] = new SetupState { WhenBusy = WhenBusy.Queue, X = 900, Y = -200 };
        machine.States["Talk"] = new SetupState { X = 900, Y = 100 };
        machine.Groups["Ground"] = ["Idle", "Move"];
        machine.Transitions.Add(Transition("Idle", "Move", new ParameterCondition { Parameter = "Move.Speed", Value = 0.1f }));
        SetupTransition back = Transition("Move", "Idle", new ParameterCondition { Parameter = "Move.Speed", Compare = Compare.Less, Value = 0.05f });
        back.HeldFor = 0.2f;
        machine.Transitions.Add(back);
        machine.Transitions.Add(Transition("Ground", "Use", new AnimationTagCondition { Tag = new Tag("Action.Use") }));
        machine.Transitions.Add(Transition("Use", "Ground", new StateDoneCondition()));
        machine.Transitions.Add(Transition("Ground", "Talk", new AnimationTagCondition { Tag = new Tag("Conversation") }));
        machine.Transitions.Add(Transition("Talk", "Idle", new AnimationTagCondition { Tag = new Tag("Conversation"), Invert = true }));
        setup.Machines["FullBody"] = machine;
        setup.Machines["UpperBody"] = new SetupMachine { Scope = "UpperBody" };
        return setup;
    }

    private static SetupTransition Transition(string from, string to, Condition condition)
    {
        SetupTransition transition = new() { From = from, To = to };
        transition.Conditions.Add(condition);
        return transition;
    }

    private static MotionMapFile CreateMotions()
    {
        MotionMapFile map = new();
        map.Motions["Idle"] = [new MotionEntry { Name = "Idle", Plays = "Idle.fvclip" }, Entry("Idle_Lantern", "Idle_Lantern.fvclip", "Carry.Lantern")];
        map.Motions["Move"] =
        [
            new MotionEntry { Name = "Locomotion", Plays = "Locomotion.fvblend" },
            Entry("Locomotion_Lantern", "Locomotion_Lantern.fvblend", "Carry.Lantern"),
            Entry("Locomotion_Hurt", "Locomotion_Hurt.fvblend", "Injury.Leg"),
        ];
        return map;
    }

    private static MotionEntry Entry(string name, string plays, string tag)
    {
        MotionEntry entry = new() { Name = name, Plays = plays };
        entry.Tags.Add(new Tag(tag));
        return entry;
    }
}
