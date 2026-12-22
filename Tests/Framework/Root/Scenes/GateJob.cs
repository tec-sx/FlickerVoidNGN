using Straylight.Engine.Managers.Threads;

namespace Straylight.Framework.Tests.Scenes;

/// <summary>Holds up a background thread until it is opened, so what is started after it waits.</summary>
internal sealed class GateJob : BackgroundJob, IDisposable
{
    private readonly ManualResetEventSlim _gate = new ManualResetEventSlim(false);

    public void Open()
    {
        _gate.Set();
    }

    public void Dispose()
    {
        _gate.Set();
        Wait();
        _gate.Dispose();
    }

    protected override void Execute()
    {
        _gate.Wait(TimeSpan.FromSeconds(30));
    }
}
