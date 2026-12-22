using System.Collections.Generic;
using System.Threading;

namespace Straylight.Engine.Managers.Threads;

/// <summary>
/// The threads that run background jobs in the order they were started, apart from the workers, so a job of many frames holds up no
/// call that shares its ranges. With none, a job runs as it is started.
/// </summary>
internal sealed class BackgroundThreads
{
    private readonly Thread[] _threads;
    private readonly Queue<BackgroundJob> _queue = new Queue<BackgroundJob>(64);
    private readonly Lock _lock = new Lock();
    private readonly SemaphoreSlim _queued = new SemaphoreSlim(0);
    private volatile bool _stopping;

    public BackgroundThreads(int count)
    {
        _threads = new Thread[count];
        for (int index = 0; index < count; index++)
        {
            Thread thread = new Thread(Work);
            thread.IsBackground = true;
            thread.Name = "Background " + (index + 1);
            thread.Priority = ThreadPriority.BelowNormal;
            _threads[index] = thread;
            thread.Start();
        }
    }

    public int Count
    {
        get
        {
            return _threads.Length;
        }
    }

    public void Start(BackgroundJob job)
    {
        job.Queue();
        if (_threads.Length == 0)
        {
            job.TryRun();
            return;
        }

        lock (_lock)
        {
            _queue.Enqueue(job);
        }

        _queued.Release();
    }

    /// <summary>Ends the threads: jobs that run are finished, those still queued never begin.</summary>
    public void Stop()
    {
        _stopping = true;
        if (_threads.Length > 0)
        {
            _queued.Release(_threads.Length);
        }

        for (int index = 0; index < _threads.Length; index++)
        {
            _threads[index].Join();
        }

        _queued.Dispose();
    }

    private void Work()
    {
        while (true)
        {
            _queued.Wait();
            if (_stopping)
            {
                return;
            }

            BackgroundJob job;
            lock (_lock)
            {
                job = _queue.Dequeue();
            }

            job.TryRun();
        }
    }
}
