using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

using AwesomeAssertions;
using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;

namespace Straylight.Engine.Managers.Graphics.Tests.Pipelines;

public sealed class GpuPipelineCacheTests : IDisposable
{
    private readonly GpuPipelineCacheTestsBuilder _builder = new GpuPipelineCacheTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void WritesWhatTheDriverCompiledAsTheDeviceCloses()
    {
        GraphicsDevice device = _builder.Build();
        string path = device.Pipelines.FilePath!;
        int loaded = device.Pipelines.LoadedBytes;
        _builder.MakeSolidPipeline(device);

        bool before = File.Exists(path);
        device.Dispose();

        loaded.Should().Be(0, "there was no file yet");
        before.Should().BeFalse();
        File.Exists(path).Should().BeTrue();
        Path.GetDirectoryName(path).Should().Be(_builder.Folder);
        _builder.IsThisDriversCache(path).Should().BeTrue();
        Directory.GetFiles(_builder.Folder).Should().HaveCount(1, "nothing written beside the file stays");
    }

    [Fact]
    public void StartsTheNextRunFromTheFileAndWritesNothingWhenNothingIsNew()
    {
        GraphicsDevice first = _builder.Build();
        _builder.MakeSolidPipeline(first);
        first.Dispose();
        DateTime written = File.GetLastWriteTimeUtc(first.Pipelines.FilePath!);

        GraphicsDevice second = _builder.Build();
        _builder.MakeSolidPipeline(second);
        bool saved = second.Pipelines.Save();
        second.Dispose();

        second.Pipelines.LoadedBytes.Should().BeGreaterThan(PipelineCacheFile.HeaderSize);
        saved.Should().BeFalse("the driver compiled nothing it had not kept");
        second.Pipelines.Writes.Should().Be(0);
        File.GetLastWriteTimeUtc(second.Pipelines.FilePath!).Should().Be(written);
    }

    [Fact]
    public void WritesTheFileOnceNoPipelineWasMadeForTwoSeconds()
    {
        GraphicsDevice device = _builder.Build();
        _builder.MakeSolidPipeline(device);
        long made = Stopwatch.GetTimestamp();
        long second = Stopwatch.Frequency;

        device.Pipelines.SaveWhenSettled(made + second);
        int early = device.Pipelines.Writes;
        device.Pipelines.SaveWhenSettled(made + (3 * second));
        int settled = device.Pipelines.Writes;
        device.Pipelines.SaveWhenSettled(made + (10 * second));
        device.Dispose();

        early.Should().Be(0, "more pipelines may follow at once");
        settled.Should().Be(1);
        device.Pipelines.Writes.Should().Be(1, "nothing new was made since");
        device.Pipelines.HasNew.Should().BeFalse();
    }

    [Fact]
    public void WritesTheFileByItselfAsFramesAreSubmitted()
    {
        GraphicsDevice device = _builder.Build();
        device.Pipelines.Settle = 0.05;
        CommandList commands = device.CreateCommandList();
        _builder.MakeSolidPipeline(device);

        commands.Begin();
        commands.End();
        device.Submit(commands);
        int atOnce = device.Pipelines.Writes;
        Thread.Sleep(120);
        commands.Begin();
        commands.End();
        device.Submit(commands);
        int later = device.Pipelines.Writes;
        commands.Dispose();
        device.Dispose();

        atOnce.Should().Be(0, "the pipeline was made this very moment");
        later.Should().Be(1);
    }

    [Fact]
    public void WritesTheFileWhenAskedTo()
    {
        GraphicsDevice device = _builder.Build();
        _builder.MakeSolidPipeline(device);

        device.SavePipelineCache();
        int writes = device.Pipelines.Writes;
        bool there = File.Exists(device.Pipelines.FilePath!);
        device.Dispose();

        writes.Should().Be(1);
        there.Should().BeTrue();
        device.Pipelines.Writes.Should().Be(1, "closing writes nothing a second time");
    }

    [Fact]
    public void StartsEmptyFromAFileAnotherDriverWrote()
    {
        string path = _builder.GetFilePath();
        byte[] garbage = new byte[4096];
        Array.Fill(garbage, (byte)0x5A);
        Directory.CreateDirectory(_builder.Folder);
        File.WriteAllBytes(path, garbage);

        GraphicsDevice device = _builder.Build();
        int loaded = device.Pipelines.LoadedBytes;
        _builder.MakeSolidPipeline(device);
        device.Dispose();

        loaded.Should().Be(0);
        _builder.IsThisDriversCache(path).Should().BeTrue("the driver's own cache took the file's place");
    }

    [Fact]
    public void StartsEmptyFromAFileGrownTooLarge()
    {
        GraphicsDevice first = _builder.Build();
        _builder.MakeSolidPipeline(first);
        first.Dispose();
        string path = first.Pipelines.FilePath!;
        using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Write))
        {
            file.SetLength(PipelineCacheFile.MaxBytes + 1);
        }

        GraphicsDevice second = _builder.Build();
        int loaded = second.Pipelines.LoadedBytes;
        _builder.MakeSolidPipeline(second);
        second.Dispose();

        loaded.Should().Be(0);
        FileInfo after = new FileInfo(path);
        after.Length.Should().BeLessThan(PipelineCacheFile.MaxBytes, "the file was started anew");
    }

    [Fact]
    public void KeepsWhatAnotherProgramWroteMeanwhile()
    {
        GraphicsDevice one = _builder.Build();
        GraphicsDevice other = _builder.Build();
        _builder.MakeSolidPipeline(one);
        one.Dispose();
        long alone = new FileInfo(one.Pipelines.FilePath!).Length;
        _builder.MakeTexturedPipeline(other);
        other.Dispose();
        long both = new FileInfo(one.Pipelines.FilePath!).Length;

        GraphicsDevice third = _builder.Build();
        _builder.MakeSolidPipeline(third);
        _builder.MakeTexturedPipeline(third);
        bool saved = third.Pipelines.Save();
        third.Dispose();

        both.Should().BeGreaterThan(alone, "the second program's file holds the first one's pipelines too");
        saved.Should().BeFalse("a third run finds both programs' pipelines in the file");
    }

    [Fact]
    public void KeepsNoFileWithoutAFolder()
    {
        GraphicsDevice device = _builder.BuildWithoutFolder();
        _builder.MakeSolidPipeline(device);

        bool saved = device.Pipelines.Save();
        device.Dispose();

        device.Pipelines.FilePath.Should().BeNull();
        device.Pipelines.Made.Should().Be(1);
        saved.Should().BeFalse();
    }

    [Fact]
    public void SaysOnceThatTheFileCannotBeWrittenAndGoesOn()
    {
        GraphicsDevice device = _builder.BuildWithAFileInTheFoldersPlace();
        _builder.MakeSolidPipeline(device);

        bool first = device.Pipelines.Save();
        _builder.MakeTexturedPipeline(device);
        bool second = device.Pipelines.Save();
        device.Dispose();

        first.Should().BeFalse();
        second.Should().BeFalse();
        _builder.CountLogged(LogLevel.Warning, "could not be written").Should().Be(1);
    }
}
