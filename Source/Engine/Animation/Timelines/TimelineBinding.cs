namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>A name a timeline's lanes bind to and where its entity comes from when it is started.</summary>
public sealed class TimelineBinding
{
    public string Name { get; set; } = "";

    public TimelineBindingSource Source { get; set; } = TimelineBindingSource.Given;

    /// <summary>The scene's entity of this name, for a <see cref="TimelineBindingSource.Named"/> binding.</summary>
    public string Entity { get; set; } = "";
}
