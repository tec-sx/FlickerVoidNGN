using FlickerVoid.Editor.Core.Timelines;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>What a shot does in the preview now: idle, queued with the bars it still waits, or playing (live).</summary>
public readonly record struct ShotPlay(RegionState State, double Wait)
{
    public static ShotPlay Idle { get; } = new(RegionState.Idle, 0);
}
