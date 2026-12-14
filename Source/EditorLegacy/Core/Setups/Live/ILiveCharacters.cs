namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>The level's characters as the setup editor plays and reads them live, and holds their parameters and tags.</summary>
public interface ILiveCharacters
{
    /// <summary>The level's characters playing the setup file.</summary>
    IReadOnlyList<LiveCharacter> Find(string setup);

    /// <summary>Plays the level's characters on by <paramref name="seconds"/>.</summary>
    void Play(float seconds);

    /// <summary>The character as it is now, stamped with <paramref name="time"/>; null when it plays nothing yet.</summary>
    LiveFrame? Read(LiveCharacter character, float time);

    void Mock(LiveCharacter character, string parameter, float value);

    void Unmock(LiveCharacter character, string parameter);

    /// <summary>Holds these tags on the character on top of the game's, in place of those held before.</summary>
    void MockTags(LiveCharacter character, IReadOnlyList<string> tags);

    void ClearMocks(LiveCharacter character);

    /// <summary>
    /// While <paramref name="nodes"/> is true, times the character's pose graph and reads each node's report into the frames
    /// <see cref="Read"/> gives, with the pose of the node <paramref name="watched"/> names, if any.
    /// </summary>
    void Inspect(LiveCharacter character, bool nodes, string? watched);

    /// <summary>
    /// The pose of a played file (a clip, a model's take or a blend space's first clip) <paramref name="time"/> seconds in, looping,
    /// on the skeleton file, or the clip's own when it names none; null when it can't be read.
    /// </summary>
    LivePose? Sample(string played, string skeleton, float time);
}
