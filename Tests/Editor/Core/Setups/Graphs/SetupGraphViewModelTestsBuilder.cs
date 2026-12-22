using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Setups.Graphs;
using Straylight.Editor.Core.Setups.Live;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Logic;

namespace Straylight.Editor.Core.Tests.Setups.Graphs;

/// <summary>
/// Builds the Pose graph view of a humanoid setup as board 11 draws it, counting the edits it reports: the FullBody and UpperBody
/// scopes blended by mask, the Detail scope added, the Move.Speed parameter into a stride warp, then feet, look and jiggle into the
/// output, and an impulse on its own. The skeleton has an UpperBody mask.
/// </summary>
internal sealed class SetupGraphViewModelTestsBuilder
{
    public PoseGraphFile Setup { get; } = CreateSetup();

    public int Edits { get; private set; }

    public SetupGraphViewModel Build()
    {
        SetupTypes types = SetupTestTypes.Create();
        ISetupAssets assets = Substitute.For<ISetupAssets>();
        assets.GetMasks("Skeletons/Humanoid.slskeleton").Returns(["UpperBody", "Legs"]);
        return new SetupGraphViewModel(Setup, types, () => Edits++, assets: assets);
    }

    /// <summary>A live frame in which every node but the detail ran and the impulse passed its pose on: the feet locked the left foot at 0.011 ms of the graph's 0.041.</summary>
    public static LiveFrame CreateFrame()
    {
        Dictionary<string, LiveNode> nodes = new(StringComparer.Ordinal)
        {
            ["FullBody"] = Ran(1, ""),
            ["UpperBody"] = Ran(2, ""),
            ["Detail"] = new LiveNode(false, false, 0, 0, 0, 0, "", [], []),
            ["Layer"] = Ran(4, "UpperBody · 1.00", "Base", "Layer", "Weight"),
            ["Additive"] = Ran(5, "0.60", "Base", "Add", "Weight"),
            ["Speed"] = new LiveNode(true, false, 1.84f, 0, 0, 0, "1.84", [], []),
            ["Stride"] = Ran(6, "× 1.09", "Pose", "Speed"),
            ["Feet"] = new LiveNode(true, false, 0, 10, 0.000011, 7, "left locked", ["Pose"], [new NodeReading("Left foot", "locked 0.31 s"), new NodeReading("Right foot", "free")]),
            ["Look"] = Ran(8, "yaw 24°", "Pose"),
            ["Jiggle"] = Ran(9, "Braid, Coat tail", "Pose"),
            ["Impulse"] = new LiveNode(true, true, 0, 0, 0.000001, 10, "", ["Pose"], []),
            ["Output"] = new LiveNode(true, false, 0, 89, 0.000041, 0, "", ["Pose"], []),
        };
        LivePose watched = new([System.Numerics.Vector3.Zero, System.Numerics.Vector3.UnitY], [-1, 0]);
        LiveGraph graph = new(9, 1, nodes, watched);
        LiveMachine machine = new("FullBody", "Move", "Locomotion_Lantern", 1.2f, false);
        return new LiveFrame(3, [machine], new Dictionary<string, float>(), [], null, graph);
    }

    private static LiveNode Ran(int order, string summary, params string[] reads) => new(true, false, 0, 89, 0.000002, order, summary, reads, []);

    private static PoseGraphFile CreateSetup()
    {
        PoseGraphFile setup = new() { Skeleton = "Skeletons/Humanoid.slskeleton", Scopes = ["FullBody", "UpperBody", "Detail"] };
        setup.Parameters["Move.Speed"] = new SetupParameter();
        setup.Parameters["IK.Feet"] = new SetupParameter { Default = 1 };
        setup.Machines["FullBody"] = new SetupMachine { Scope = "FullBody" };
        setup.Nodes.Add(new ScopeNode { Id = "FullBody", Scope = "FullBody", X = 0, Y = 0 });
        setup.Nodes.Add(new ScopeNode { Id = "UpperBody", Scope = "UpperBody", X = 0, Y = 140 });
        setup.Nodes.Add(new ScopeNode { Id = "Detail", Scope = "Detail", X = 250, Y = 250 });
        setup.Nodes.Add(new BlendByMaskNode { Id = "Layer", Mask = "UpperBody", Weight = 1, X = 250, Y = 40 });
        setup.Nodes.Add(new AdditiveNode { Id = "Additive", Weight = 0.6f, X = 500, Y = 80 });
        setup.Nodes.Add(new ParameterNode { Id = "Speed", Name = "Move.Speed", X = 500, Y = 290 });
        setup.Nodes.Add(new StrideWarpNode(SetupTestTypes.Trait) { Id = "Stride", X = 750, Y = 80 });
        setup.Nodes.Add(new FeetNode(SetupTestTypes.Trait) { Id = "Feet", FarthestLod = 1, X = 1000, Y = 80 });
        setup.Nodes.Add(new LookNode { Id = "Look", X = 1250, Y = 80 });
        setup.Nodes.Add(new JiggleNode { Id = "Jiggle", X = 750, Y = 480 });
        setup.Nodes.Add(new ImpulseNode { Id = "Impulse", X = 1000, Y = 480 });
        setup.Nodes.Add(new OutputNode { Id = "Output", X = 1250, Y = 480 });
        setup.Links.Add(Link("FullBody", "Layer", "Base"));
        setup.Links.Add(Link("UpperBody", "Layer", "Layer"));
        setup.Links.Add(Link("Layer", "Additive", "Base"));
        setup.Links.Add(Link("Detail", "Additive", "Add"));
        setup.Links.Add(Link("Additive", "Stride", "Pose"));
        setup.Links.Add(Link("Speed", "Stride", "Speed"));
        setup.Links.Add(Link("Stride", "Feet", "Pose"));
        setup.Links.Add(Link("Feet", "Look", "Pose"));
        setup.Links.Add(Link("Look", "Jiggle", "Pose"));
        setup.Links.Add(Link("Jiggle", "Impulse", "Pose"));
        setup.Links.Add(Link("Impulse", "Output", "Pose"));
        return setup;
    }

    private static GraphLink Link(string from, string to, string input) => new() { From = from, To = to, Input = input };
}
