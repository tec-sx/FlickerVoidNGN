using FlickerVoid.EditorLegacy.Core.Setups.Live;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Live;

/// <summary>Characters the tests play by hand: each Play moves time on, and Read gives the frame the test set for it.</summary>
internal sealed class FakeLiveCharacters : ILiveCharacters
{
    public List<LiveCharacter> Characters { get; } = [];

    public float Played { get; private set; }

    /// <summary>What each character's next read gives, before its time is stamped.</summary>
    public Dictionary<string, LiveFrame> Frames { get; } = [];

    public Dictionary<string, float> Mocked { get; } = [];

    public List<string> MockedTags { get; } = [];

    public int Cleared { get; private set; }

    /// <summary>Whether the pose graph's nodes are inspected, and the node whose pose is watched.</summary>
    public (bool Nodes, string? Watched) Inspected { get; private set; }

    /// <summary>Each file sampled for the preview, on which skeleton and when.</summary>
    public List<(string Played, string Skeleton, float Time)> Sampled { get; } = [];

    public IReadOnlyList<LiveCharacter> Find(string setup) => Characters;

    public void Play(float seconds) => Played += seconds;

    public LiveFrame? Read(LiveCharacter character, float time) => Frames.TryGetValue(character.Name, out LiveFrame? frame) ? frame with { Time = time } : null;

    public void Mock(LiveCharacter character, string parameter, float value) => Mocked[parameter] = value;

    public void Unmock(LiveCharacter character, string parameter) => Mocked.Remove(parameter);

    public void MockTags(LiveCharacter character, IReadOnlyList<string> tags)
    {
        MockedTags.Clear();
        MockedTags.AddRange(tags);
    }

    public void ClearMocks(LiveCharacter character)
    {
        Mocked.Clear();
        MockedTags.Clear();
        Cleared++;
    }

    public void Inspect(LiveCharacter character, bool nodes, string? watched) => Inspected = (nodes, watched);

    public LivePose? Sample(string played, string skeleton, float time)
    {
        Sampled.Add((played, skeleton, time));
        return new LivePose([System.Numerics.Vector3.Zero], [-1]);
    }
}
