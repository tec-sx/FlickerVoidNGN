using System;
using System.Threading;

namespace Straylight.Engine.Managers.Threads;

/// <summary>
/// Work that takes its time off the main thread while frames go by, such as reading a file: <see cref="ThreadManager.Start"/> begins
/// it, whoever began it asks <see cref="IsDone"/> in the frames after and takes what it made, and once done it may be started again.
/// </summary>
public abstract class BackgroundJob
{
    private const int Idle = 0;
    private const int Queued = 1;
    private const int Running = 2;
    private const int Done = 3;

    private int _state;
    private Exception? _failure;

    /// <summary>Whether it ran to its end, or failed; what it wrote is the asker's to read from then on.</summary>
    public bool IsDone
    {
        get
        {
            return Volatile.Read(ref _state) == Done;
        }
    }

    /// <summary>Whether it was started and is not done yet, so may not be started again.</summary>
    public bool IsBusy
    {
        get
        {
            int state = Volatile.Read(ref _state);
            return state == Queued || state == Running;
        }
    }

    /// <summary>What <see cref="Execute"/> threw, once done; null when it went well.</summary>
    public Exception? Failure
    {
        get
        {
            return _failure;
        }
    }

    /// <summary>Returns once the job is done, doing it on the calling thread when no other took it yet.</summary>
    public void Wait()
    {
        if (Volatile.Read(ref _state) == Idle)
        {
            throw new InvalidOperationException("The job was never started.");
        }

        if (TryRun())
        {
            return;
        }

        lock (this)
        {
            while (!IsDone)
            {
                Monitor.Wait(this);
            }
        }
    }

    protected abstract void Execute();

    internal void Queue()
    {
        if (IsBusy)
        {
            throw new InvalidOperationException("The job was started and is not done.");
        }

        _failure = null;
        Volatile.Write(ref _state, Queued);
    }

    /// <summary>Runs the job unless another thread took it, as whoever waits for one does with a job still queued.</summary>
    internal bool TryRun()
    {
        if (Interlocked.CompareExchange(ref _state, Running, Queued) != Queued)
        {
            return false;
        }

        try
        {
            Execute();
        }
        catch (Exception exception)
        {
            _failure = exception;
        }

        lock (this)
        {
            Volatile.Write(ref _state, Done);
            Monitor.PulseAll(this);
        }

        return true;
    }
}
