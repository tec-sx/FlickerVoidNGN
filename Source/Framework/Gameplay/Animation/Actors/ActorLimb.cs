using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Animation.Actors;

/// <summary>An IK handle: a chain of joints from a root to an end and how it is solved.</summary>
public sealed class ActorLimb : IAnimationData
{
    public string Root = "";

    public string End = "";

    public IkSolver Solver = IkSolver.TwoBone;

    /// <summary>The way its middle bends, in the skeleton's space, for a limb that is straight at rest, as an elbow goes back; zero reads it from the rest pose, forward when that is straight.</summary>
    public Vector3 Bend;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Root = reader.ReadString(data, "root", Root);
        End = reader.ReadString(data, "end", End);
        Solver = reader.ReadEnum(data, "solver", Solver);
        Bend = reader.ReadVector3(data, "bend", Bend);
    }
}
