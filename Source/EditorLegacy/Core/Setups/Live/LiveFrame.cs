namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>
/// A live character in one frame, as the setup editor shows and records it: when (seconds since it went live), its machines, the
/// setup's parameters, the tags it holds, which of them the dock holds, its pose, and its pose graph's nodes while they are inspected.
/// </summary>
public sealed record LiveFrame(
    float Time,
    IReadOnlyList<LiveMachine> Machines,
    IReadOnlyDictionary<string, float> Parameters,
    IReadOnlyList<string> Tags,
    LivePose? Pose,
    LiveGraph? Graph = null)
{
    public LiveMachine? Find(string machine) => Machines.FirstOrDefault(candidate => candidate.Name == machine);
}
