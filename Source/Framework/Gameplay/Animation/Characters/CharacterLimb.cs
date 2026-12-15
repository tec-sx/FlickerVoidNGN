using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>An IK handle: a chain of joints from a root to an end and how it is solved.</summary>
public sealed class CharacterLimb : IAnimationData
{
    public string Root = "";

    public string End = "";

    public IkSolver Solver = IkSolver.TwoBone;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Root = reader.ReadString(data, "root", Root);
        End = reader.ReadString(data, "end", End);
        Solver = reader.ReadEnum(data, "solver", Solver);
    }
}
