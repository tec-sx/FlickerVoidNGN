using System.Runtime.CompilerServices;

[assembly: AssemblyFixture(typeof(Straylight.Editor.Tests.HeadlessEditorFixture))]

namespace Straylight.Editor.Tests;

/// <summary>Makes the theme's icons on the headless editor's own thread before any test runs: a view model that names one would else make them all on a thread that has no platform to draw with, and every later test would find them broken.</summary>
public sealed class HeadlessEditorFixture : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await HeadlessEditor.Session.Dispatch(MakeIcons, CancellationToken.None);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    private static void MakeIcons()
    {
        RuntimeHelpers.RunClassConstructor(typeof(LucideIcons).TypeHandle);
    }
}
