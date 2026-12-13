namespace FlickerVoid.EngineLegacy.Animation.Scripting;

/// <summary>The timelines a shot plays on characters as it goes live or reaches a marker of its keys, as a cutscene directs them.</summary>
public struct ShotTimelines
{
    public ShotTimelines()
    {
    }

    public List<ShotTimelinePlay> Plays { get; set; } = [];
}
