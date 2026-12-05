namespace FlickerVoid.Editor.Core.Setups.Live;

/// <summary>
/// A live character in one frame, as the setup editor shows and records it: when (seconds since it went live), its machines, the
/// setup's parameters, the tags it holds, which of them the dock holds, and its pose.
/// </summary>
public sealed record LiveFrame(
    float Time,
    IReadOnlyList<LiveMachine> Machines,
    IReadOnlyDictionary<string, float> Parameters,
    IReadOnlyList<string> Tags,
    LivePose? Pose)
{
    public LiveMachine? Find(string machine) => Machines.FirstOrDefault(candidate => candidate.Name == machine);
}
