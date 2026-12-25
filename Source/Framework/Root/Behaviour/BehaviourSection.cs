using Straylight.Framework.Saves;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// The state trees' share of a save: each agent with a file id, its tree, its values, and each live state with its time and its
/// tasks' status. Loading lays every agent back in its states, and their tasks hear it enter again.
/// </summary>
public sealed class BehaviourSection : SaveSection
{
    private readonly BehaviourManager _behaviour;

    public BehaviourSection(BehaviourManager behaviour)
    {
        _behaviour = behaviour;
    }

    public override string Name
    {
        get
        {
            return "behaviour";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        _behaviour.SaveState(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _behaviour.LoadState(ref reader);
    }

    public override void Reset()
    {
        _behaviour.ResetState();
    }
}
