using FlickerVoid.EditorLegacy.Core.Setups.Motions;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Motions;

internal sealed class SetupMotionMapViewModelTestsBuilder
{
    public const string Path = "Characters/Humanoid.fvanim";
    public const string Protagonist = "Characters/Protagonist.fvmotions";
    public const string Humanoid = "Characters/Humanoid.fvmotions";

    public SetupMotionMapViewModelTestsBuilder()
    {
        Maps.Files[Protagonist] = CreateProtagonist();
        Maps.Files[Humanoid] = CreateHumanoid();
    }

    public PoseGraphFile Setup { get; } = CreateSetup();

    public FakeMotionMaps Maps { get; } = new();

    public int SetupEdits { get; private set; }

    public List<string> Statuses { get; } = [];

    public IReadOnlyList<string> Files { get; set; } = ["Characters/Idle/Idle.fvclip", "Characters/Guard.fvmotions"];

    public MotionMapFile Top => Maps.Files[Protagonist];

    public MotionMapFile Base => Maps.Files[Humanoid];

    public SetupMotionMapViewModel Build()
    {
        return new SetupMotionMapViewModel(Path, Setup, () => SetupEdits++, Maps, _ => Files, Asks, Describe, Statuses.Add);
    }

    private static IReadOnlyList<string> Asks(string motion) => motion == "Idle" ? ["Residents.Rest"] : [];

    private static string Describe(string path) => path.EndsWith(".fvclip", StringComparison.Ordinal) ? "4.20 s, loop" : "";

    private static PoseGraphFile CreateSetup()
    {
        PoseGraphFile setup = new() { Scopes = ["FullBody"], PreviewMotions = [Protagonist, Humanoid] };
        SetupMachine machine = new() { Scope = "FullBody" };
        machine.States["Idle"] = new SetupState();
        machine.States["Move"] = new SetupState();
        machine.States["Use"] = new SetupState { Motion = "Use.Door" };
        setup.Machines["FullBody"] = machine;
        setup.Timelines["Use.Door"] = new TimelineFile();
        setup.Timelines["Use.Door_OneHand"] = new TimelineFile();
        return setup;
    }

    private static MotionMapFile CreateProtagonist()
    {
        MotionMapFile map = new();
        map.Motions["Idle"] = [Entry("Idle_Lantern_Wary", "Characters/Idle/Idle_Lantern_Wary.fvclip", "Carry.Lantern", "Mood.Wary")];
        map.Motions["Use.Door"] = [Timeline("Use.Door_OneHand", "Carry.Lantern")];
        return map;
    }

    private static MotionMapFile CreateHumanoid()
    {
        MotionMapFile map = new();
        map.Motions["Idle"] =
        [
            Entry("Idle_Lantern", "Characters/Idle/Idle_Lantern.fvclip", "Carry.Lantern"),
            Entry("Idle_Wary", "Characters/Idle/Idle_Wary.fvclip", "Mood.Wary"),
            Entry("Idle_Hurt", "Characters/Idle/Idle_Hurt.fvclip", "Injury.Leg"),
            Entry("Idle", "Characters/Idle/Idle.fvclip"),
        ];
        map.Motions["Move"] =
        [
            Entry("Locomotion_Lantern", "Characters/Locomotion/Locomotion_Lantern.fvblend", "Carry.Lantern"),
            Entry("Locomotion_Hurt", "Characters/Locomotion/Locomotion_Hurt.fvblend", "Injury.Leg"),
            Entry("Locomotion", "Characters/Locomotion/Locomotion.fvblend"),
        ];
        map.Motions["Use.Door"] = [Timeline("Use.Door")];
        return map;
    }

    private static MotionEntry Entry(string name, string plays, params string[] tags)
    {
        return new MotionEntry { Name = name, Plays = plays, Tags = [.. tags.Select(static tag => new Tag(tag))] };
    }

    private static MotionEntry Timeline(string name, params string[] tags)
    {
        return new MotionEntry { Name = name, Timeline = name, Tags = [.. tags.Select(static tag => new Tag(tag))] };
    }
}
