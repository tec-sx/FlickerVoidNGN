namespace FlickerVoid.EditorLegacy.Persistence.Projects;

/// <summary>
/// A game the editor started to play a scene: <see cref="Shown"/> completes once it drew its first frame (or ended first), and
/// <see cref="Exited"/> once its process ended.
/// </summary>
public sealed class RunningGame(Task shown, Task exited)
{
    /// <summary>The line a game started with <c>--ready</c> writes once its first frame is drawn (the engine's <c>HostOptions.ReadyLine</c>).</summary>
    public const string ReadyLine = "FlickerVoid: ready";

    public Task Shown { get; } = shown;

    public Task Exited { get; } = exited;
}
