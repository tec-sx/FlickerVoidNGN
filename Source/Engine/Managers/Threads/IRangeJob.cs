namespace Straylight.Engine.Managers.Threads;

/// <summary>
/// Work over a range of indices, each range touching only its own. A rule a job struct meets, never a way to call it: the Thread
/// Manager calls the struct's own method, so no call goes through the interface.
/// </summary>
public interface IRangeJob
{
    void Execute(int start, int end);
}
