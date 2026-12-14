using System.Numerics;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class GpuTimerTests : IDisposable
{
    private static readonly Vector4 Red = new Vector4(1, 0, 0, 1);

    private readonly GpuTimerTestsBuilder _builder = new GpuTimerTestsBuilder();

    public void Dispose()

    {

        _builder.Dispose();

    }

    [Fact]
    public void HasNoTimingsBeforeItsFirstSubmission()
    {
        using GraphicsDevice device = _builder.Build();
        using CommandList commands = device.CreateCommandList();

        commands.Begin();

        commands.Timings.Length.Should().Be(0);
        commands.End();
    }

    [Fact]
    public void ReportsTheTimersOfItsLastSubmissionWhenItBeginsAgain()
    {
        using GraphicsDevice device = _builder.BuildWithTimestamps();
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using CommandList commands = device.CreateCommandList();

        _builder.SubmitTimed(device, commands, target, "Clear");
        commands.Begin();

        commands.Timings.Length.Should().Be(1);
        GpuTiming timing = commands.Timings[0];
        timing.Name.Should().Be("Clear");
        timing.Depth.Should().Be(0);
        timing.StartMilliseconds.Should().Be(0);
        timing.Milliseconds.Should().BeGreaterThanOrEqualTo(0);
        commands.End();
    }

    [Fact]
    public void NestsTimersInsideTheOneThatIsOpen()
    {
        using GraphicsDevice device = _builder.BuildWithTimestamps();
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.BeginTimer("Frame");
        commands.BeginTimer("Clear");
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Red);
        commands.EndRendering();
        commands.EndTimer();
        commands.EndTimer();
        commands.End();
        device.Submit(commands);
        commands.Begin();

        commands.Timings.Length.Should().Be(2);
        GpuTiming frame = commands.Timings[0];
        GpuTiming clear = commands.Timings[1];
        frame.Name.Should().Be("Frame");
        frame.Depth.Should().Be(0);
        clear.Name.Should().Be("Clear");
        clear.Depth.Should().Be(1);
        clear.StartMilliseconds.Should().BeGreaterThanOrEqualTo(frame.StartMilliseconds);
        (clear.StartMilliseconds + clear.Milliseconds).Should().BeLessThanOrEqualTo(frame.StartMilliseconds + frame.Milliseconds + 1e-6);
        commands.End();
    }

    [Fact]
    public void KeepsOnlyTheTimingsOfTheLastSubmission()
    {
        using GraphicsDevice device = _builder.BuildWithTimestamps();
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using CommandList commands = device.CreateCommandList();

        _builder.SubmitTimed(device, commands, target, "First");
        _builder.SubmitTimed(device, commands, target, "Second");
        commands.Begin();

        commands.Timings.Length.Should().Be(1);
        commands.Timings[0].Name.Should().Be("Second");
        commands.End();
    }

    [Fact]
    public void DropsTimersBeyondItsCapacity()
    {
        using GraphicsDevice device = _builder.BuildWithTimestamps();
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        for (int index = 0; index <= GraphicsLimits.TimersPerCommandList; index++)
        {
            commands.BeginTimer($"Timer {index}");
            commands.EndTimer();
        }

        commands.End();
        device.Submit(commands);
        commands.Begin();

        commands.Timings.Length.Should().Be(GraphicsLimits.TimersPerCommandList);
        commands.End();
    }

    [Fact]
    public void ThrowsWhenATimerEndsThatWasNotBegun()
    {
        using GraphicsDevice device = _builder.Build();
        using CommandList commands = device.CreateCommandList();
        commands.Begin();

        Action end = commands.EndTimer;

        end.Should().Throw<InvalidOperationException>();
        commands.End();
    }

    [Fact]
    public void ThrowsWhenRecordingEndsWithATimerOpen()
    {
        using GraphicsDevice device = _builder.Build();
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.BeginTimer("Open");

        Action end = commands.End;

        end.Should().Throw<InvalidOperationException>();
        commands.EndTimer();
        commands.End();
    }
}
