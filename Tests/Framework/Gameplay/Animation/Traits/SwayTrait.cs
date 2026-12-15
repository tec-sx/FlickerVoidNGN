using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Framework.Gameplay.Animation.Tests.Traits;

/// <summary>
/// A trait for the tests, as an extension writes one: a joint that sways by an amount, read from the actor file's
/// <c>sway</c> block, found on the body, and each animator counting the frames it was prepared for; its node is <c>sway</c>.
/// </summary>
internal sealed class SwayTrait : ActorTrait
{
    public const string Block = "sway";

    /// <summary>The trait's own kind of actor file.</summary>
    public const string Files = ".slsway";

    public SwayTrait()
        : base("Sway", Files)
    {
    }

    /// <summary>How many rigs it has found its joint on.</summary>
    public int Built { get; private set; }

    public override object? Read(JsonElement data, AnimationReader reader)
    {
        if (!reader.Find(data, Block, JsonValueKind.Object, out JsonElement block))
        {
            return null;
        }

        SwayFile file = new();
        file.Joint = reader.ReadString(block, "joint", file.Joint);
        file.Amount = reader.ReadFloat(block, "amount", file.Amount);
        return file;
    }

    public override object? Build(object part, ActorRig rig)
    {
        SwayFile file = (SwayFile)part;
        int joint = rig.Body.Skeleton.Find(file.Joint);
        if (joint < 0)
        {
            rig.AddProblem("Sway: no joint " + file.Joint + ".");
            return null;
        }

        Built++;
        return new SwayRig(joint, file.Amount);
    }

    public override object? Create(object rig) => new SwayState();

    public override void Prepare(PoseGraphInstance instance, object rig, object? state)
    {
        SwayState sway = (SwayState)state!;
        sway.Prepares++;
        sway.PreparedLod = instance.Lod;
    }

    public GraphNode CreateNode() => new SwayNode(this);
}

internal sealed class SwayFile
{
    public string Joint = "";

    public float Amount = 1;
}

internal sealed record SwayRig(int Joint, float Amount);

internal sealed class SwayState
{
    public int Prepares;

    public int PreparedLod = -1;

    /// <summary>How many times its node posed it, and how many prepares the node saw the last time.</summary>
    public int Posed;

    public int Seen;
}
