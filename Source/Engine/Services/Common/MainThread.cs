using System;
using System.Diagnostics;

namespace Straylight.Engine.Services.Common;

/// <summary>Remembers the thread that made it, the main thread, so a door kept for that thread can check who comes through.</summary>
public readonly struct MainThread
{
    private readonly int _thread;

    private MainThread(int thread)
    {
        _thread = thread;
    }

    /// <summary>The thread this is called on, taken as the main thread.</summary>
    public static MainThread Here()
    {
        return new MainThread(Environment.CurrentManagedThreadId);
    }

    public bool IsCurrent
    {
        get
        {
            return Environment.CurrentManagedThreadId == _thread;
        }
    }

    /// <summary>Throws when called off the main thread; development builds only, so a shipped game holds no such check.</summary>
    [Conditional("DEBUG")]
    public void Assert()
    {
        if (!IsCurrent)
        {
            throw new InvalidOperationException("This is called on the main thread only.");
        }
    }
}
