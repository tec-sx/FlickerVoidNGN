using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;

namespace FlickerVoid.EngineLegacy.Graphics.Tests;

/// <summary>A ring of command lists over a substitute device, which hands out a new substitute list for each one made.</summary>
internal sealed class CommandListRingTestsBuilder
{
    public CommandListRingTestsBuilder()
    {
        Device.CreateCommandList().Returns(_ => Substitute.For<ICommandList>());
    }

    public IGraphicsDevice Device { get; } = Substitute.For<IGraphicsDevice>();

    public CommandListRing Build(int count) => new(Device, count);
}
