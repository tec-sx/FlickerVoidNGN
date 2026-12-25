using Microsoft.Extensions.Logging;
using Silk.NET.SDL;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;
using Straylight.Engine.Threads;

namespace Straylight.Engine.Tests;

public sealed class EngineCoreTests : IDisposable
{
    private readonly EngineCoreTestsBuilder _builder = new EngineCoreTestsBuilder();

    [Fact]
    public void MakesEveryServiceAndOnlyTheManagersAskedFor()
    {
        EngineCore engine = _builder.Build();

        engine.Log.Should().NotBeNull();
        engine.Configuration.Should().NotBeNull();
        engine.Time.Should().NotBeNull();
        engine.Memory.Should().NotBeNull();
        engine.Resources.Should().NotBeNull();
        engine.Threads.Should().NotBeNull();
        engine.Input.Should().BeNull("no input was asked for");
        engine.Graphics.Should().BeNull("no graphics were asked for");
        engine.Sound.Should().BeNull("no sound was asked for");
    }

    [Fact]
    public void StartsAllCoresButTwoAsWorkersUnlessToldHowMany()
    {
        EngineCore engine = _builder.WithWorkers(-1).Build();

        engine.Threads.WorkerCount.Should().Be(ThreadManager.DefaultWorkerCount(Environment.ProcessorCount));
    }

    [Fact]
    public void AppliesTheGamesSettingsAndThePlayersOverThem()
    {
        EngineCore engine = _builder.WithSettings("""{ "test.Speed": 2, "test.Name": "Game" }""", """{ "test.Speed": 3 }""").Build();
        ConfigVariable speed = ConfigVariable.CreateNumber("test.Speed", "How fast.", 1);
        ConfigVariable name = ConfigVariable.CreateText("test.Name", "What it is called.", "Default");

        engine.Configuration.Add(speed);
        engine.Configuration.Add(name);

        speed.Number.Should().Be(3, "the player's settings are laid over the game's");
        name.Text.Should().Be("Game");
    }

    [Fact]
    public void LaysWhatTheRunWasGivenOverBothFiles()
    {
        EngineCore engine = _builder.WithSettings("""{ "test.Speed": 2 }""", """{ "test.Speed": 3 }""").WithRunSettings("test.Speed=4", "test.Name=a=b").Build();
        ConfigVariable speed = ConfigVariable.CreateNumber("test.Speed", "How fast.", 1);
        ConfigVariable name = ConfigVariable.CreateText("test.Name", "What it is called.", "Default");

        engine.Configuration.Add(speed);
        engine.Configuration.Add(name);

        speed.Number.Should().Be(4);
        name.Text.Should().Be("a=b");
    }

    [Fact]
    public void AppliesTheFramesInputWhenTheFrameBegins()
    {
        EngineCore engine = _builder.WithInput().Build();
        InputManager input = engine.Input!;

        input.Events.Add(InputEvent.KeyDown(Key.A));
        input.IsDown(Key.A).Should().BeFalse("events wait for the frame to begin");
        engine.BeginFrame();
        bool pressed = input.WasPressed(Key.A);
        engine.EndFrame();
        engine.BeginFrame();

        pressed.Should().BeTrue();
        input.WasPressed(Key.A).Should().BeFalse("a press lasts one frame");
        input.IsDown(Key.A).Should().BeTrue();
        engine.EndFrame();
    }

    [Fact]
    public void MovesAManualClockOnlyAsTheTestMovesIt()
    {
        EngineCore engine = _builder.Build();

        engine.Time.Advance(TimeSpan.FromMilliseconds(16));
        engine.BeginFrame();
        engine.EndFrame();
        engine.BeginFrame();

        engine.Time.Total.Should().Be(TimeSpan.FromMilliseconds(16));
        engine.Time.Elapsed.Should().Be(TimeSpan.Zero);
        engine.Time.FrameCount.Should().Be(2);
        engine.EndFrame();
    }

    [Fact]
    public void TellsOfChangedFilesWhenTheFrameBegins()
    {
        EngineCore engine = _builder.Build();
        List<string> changed = new List<string>();
        engine.Resources.Changed += changed.Add;

        engine.Resources.NotifyChanged("Moods/Dusk.slmood");
        int before = changed.Count;
        engine.BeginFrame();

        before.Should().Be(0);
        changed.Should().Equal("Moods/Dusk.slmood");
        engine.EndFrame();
    }

    [Fact]
    public void TellsOfTheVoicesThatEndedWhenTheFrameEnds()
    {
        EngineCore engine = _builder.WithSound().Build();
        float[] samples = new float[100];
        SoundClip clip = engine.Sound!.CreateClip(samples, 1, AudioFormat.SampleRate);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        VoiceHandle handle = engine.Sound.Play(clip, in voice);
        float[] output = new float[AudioFormat.BlockFrames * 2];
        engine.BeginFrame();
        engine.Sound.Render(output);

        engine.EndFrame();

        engine.Sound.Finished.ToArray().Should().Equal(handle);
    }

    [Fact]
    public void AppliesTheAudioVolumesTheSettingsGive()
    {
        EngineCore engine = _builder.WithSound().WithSettings("{ \"audio.Music\": 0.25 }", null).Build();

        engine.Sound!.Settings.Music.Number.Should().Be(0.25f);
    }

    [Fact]
    public void AFrameAllocatesNothing()
    {
        EngineCore engine = _builder.WithInput().WithSound().Build();
        engine.BeginFrame();
        engine.EndFrame();

        long allocated = Allocations.Least(() =>
        {
            for (int frame = 0; frame < 100; frame++)
            {
                engine.Input!.Events.Add(InputEvent.KeyDown(Key.Space));
                engine.BeginFrame();
                engine.EndFrame();
            }
        });

        allocated.Should().Be(0);
    }

    [Fact]
    public void FlushesTheLogWhenAFrameThatWroteALineEnds()
    {
        EngineCore engine = _builder.Build();
        Straylight.Engine.Services.Logging.LogCategory game = engine.Log.Category("Game");
        engine.BeginFrame();
        engine.EndFrame();
        int start = _builder.Flushes;

        engine.BeginFrame();
        engine.EndFrame();
        int quiet = _builder.Flushes - start;
        engine.BeginFrame();
        game.Write(LogLevel.Information, "A line.");
        engine.EndFrame();

        quiet.Should().Be(0);
        (_builder.Flushes - start).Should().Be(1);
    }

    [Fact]
    public void RecordsWhatEndsTheProgramUnlessToldNotTo()
    {
        EngineOptions options = new EngineOptions();

        options.Log.RecordCrashes.Should().BeTrue();
    }

    [Fact]
    public void AFailureWhileTakingDownAFailedStartDoesNotHideWhyItFailed()
    {
        _builder.WithOnlySource(new BrokenSource());

        Action start = () => _builder.Build();

        start.Should().Throw<InvalidOperationException>().WithMessage("The source cannot be read.");
        List<string> errors = _builder.GetMessages(LogLevel.Error);
        errors.Should().HaveCount(2);
        errors[0].Should().Be("The engine could not start.");
        errors[1].Should().Be("Taking down the parts made before that failed as well.");
    }

    [Fact]
    public void BeginsNoFrameOnceTheGraphicsDeviceIsLost()
    {
        EngineCore engine = _builder.WithOffScreenGraphics().ExpectErrors().Build();
        bool before = engine.BeginFrame();
        engine.EndFrame();
        engine.Graphics!.Device.WaitIdle();
        System.Reflection.MethodInfo markLost = typeof(Straylight.Engine.Graphics.Devices.GraphicsDevice)
            .GetMethod("MarkLost", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        markLost.Invoke(engine.Graphics.Device, new object[] { "VK_ERROR_DEVICE_LOST", "a test" });
        bool after = engine.BeginFrame();
        bool again = engine.BeginFrame();

        before.Should().BeTrue();
        after.Should().BeFalse();
        again.Should().BeFalse();
        List<string> errors = _builder.GetMessages(LogLevel.Critical);
        errors.Should().ContainSingle().Which.Should().Be("The graphics device is lost, so the engine begins no more frames.");
    }

    [Fact]
    public void BeginsNoFrameOnceExitWasAsked()
    {
        EngineCore engine = _builder.Build();
        bool first = engine.BeginFrame();
        engine.EndFrame();

        engine.RequestExit();

        first.Should().BeTrue();
        engine.BeginFrame().Should().BeFalse();
    }

    [Fact]
    public void OpensTheWindowAtTheSizeTheSettingsAskFor()
    {
        EngineCore engine = _builder.WithWindow(64, 32).WithSettings("""{ "window.Size": "96x40" }""", null).Build();
        Straylight.Engine.Graphics.Windowing.Window window = engine.Graphics!.Window!;

        engine.BeginFrame();
        CommandList? commands = engine.Graphics.BeginFrame(out GpuTexture? target);
        TextureDescription backBuffer = target!.Description;
        commands!.Barrier(target, ResourceState.RenderTarget);
        engine.Graphics.EndFrame();
        engine.EndFrame();

        window.Size.Should().Be(new WindowSize(96, 40));
        backBuffer.Width.Should().Be(96);
        backBuffer.Height.Should().Be(40);
    }

    [Fact]
    public void ReadsWhatTheWindowHeardBeforeInputAppliesIt()
    {
        EngineCore engine = _builder.WithWindow(64, 32).WithInput().Build();
        engine.BeginFrame();
        engine.EndFrame();

        EngineCoreTestsBuilder.PushKeyDown(Scancode.ScancodeW);
        engine.BeginFrame();

        engine.Input!.WasPressed(Key.W).Should().BeTrue("the window's events reach Input in the frame they were read");
        engine.EndFrame();
    }

    [Fact]
    public void BeginsNoFrameOnceTheWindowIsClosing()
    {
        EngineCore engine = _builder.WithWindow(64, 32).Build();

        engine.Graphics!.Window!.Close();

        engine.BeginFrame().Should().BeFalse();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    /// <summary>A source that fails when asked for a file and again when it is disposed.</summary>
    private sealed class BrokenSource : IFileSource, IDisposable
    {
        public string Name => "Broken";

        public bool CanWrite => false;

        public bool Exists(string path)
        {
            throw new InvalidOperationException("The source cannot be read.");
        }

        public Stream OpenRead(string path)
        {
            throw new InvalidOperationException("The source cannot be read.");
        }

        public void List(string folder, string pattern, List<string> paths)
        {
        }

        public Stream OpenWrite(string path)
        {
            throw new NotSupportedException();
        }

        public void CloseWrite(Stream file, bool whole)
        {
            throw new NotSupportedException();
        }

        public void CreateFolder(string path)
        {
        }

        public void Delete(string path)
        {
        }

        public void Move(string path, string newPath)
        {
        }

        public string? GetFullPath(string path)
        {
            return null;
        }

        public void CollectChanges(List<string> changed)
        {
        }

        public void Dispose()
        {
            throw new IOException("The source cannot be closed.");
        }
    }
}
