using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Commands;

public sealed class UploadTests : IDisposable
{
    private readonly GraphicsDeviceTestsBuilder _builder = new GraphicsDeviceTestsBuilder();
    private readonly GraphicsDevice _device;

    public UploadTests()
    {
        _device = _builder.Build();
        _device.WaitIdle();
    }

    public void Dispose()
    {
        _device.Dispose();
        _builder.Dispose();
    }

    [Fact]
    public void DataGivenToABufferIsSentWithTheNextListAndNothingWaits()
    {
        ulong before = _device.SubmittedValue;
        byte[] bytes = Bytes(5000, 1);

        using GpuBuffer buffer = _device.CreateBuffer(Source(bytes.Length), bytes);
        ulong made = _device.SubmittedValue;
        byte[] read = ReadBack(buffer, bytes.Length);

        made.Should().Be(before);
        _device.SubmittedValue.Should().Be(before + 1, "the copy into the buffer goes with the list that copies it out");
        read.Should().Equal(bytes);
    }

    [Fact]
    public void DataGivenWhileAListIsRecordedIsThereForWhatThatListDoesNext()
    {
        byte[] bytes = Bytes(256, 2);
        using CommandList commands = _device.CreateCommandList();
        using GpuBuffer readback = _device.CreateBuffer(new BufferDescription(256, BufferUsage.CopyDestination, MemoryLocation.Readback));

        commands.Begin();
        using GpuBuffer buffer = _device.CreateBuffer(Source(256), bytes);
        commands.Barrier(buffer, ResourceState.CopySource);
        commands.CopyBuffer(buffer, 0, readback, 0, 256);
        commands.End();
        _device.Submit(commands);
        _device.WaitIdle();

        byte[] read = new byte[256];
        readback.Read(read);
        read.Should().Equal(bytes);
    }

    [Fact]
    public void ReplacesPartOfABuffer()
    {
        byte[] bytes = Bytes(1000, 3);
        byte[] part = Bytes(100, 4);
        using GpuBuffer buffer = _device.CreateBuffer(Source(bytes.Length), bytes);
        ReadBack(buffer, bytes.Length);

        _device.Upload(buffer, 200, part);
        byte[] read = ReadBack(buffer, bytes.Length);

        part.CopyTo(bytes, 200);
        read.Should().Equal(bytes);
    }

    [Fact]
    public void ALoadLargerThanWhatMayWaitSendsItselfAndGivesItsPagesBack()
    {
        GpuMemoryStatistics before = Read();
        ulong submitted = _device.SubmittedValue;
        const int Size = 10 << 20;
        byte[] bytes = Bytes(Size, 5);
        GpuBuffer[] buffers = new GpuBuffer[20];

        long most = 0;
        for (int index = 0; index < buffers.Length; index++)
        {
            bytes[0] = (byte)index;
            buffers[index] = _device.CreateBuffer(Source(Size), bytes);
            GpuMemoryStatistics during = Read();
            most = Math.Max(most, during.UsedBytes - ((index + 1L) * Size));
        }

        ulong sent = _device.SubmittedValue - submitted;
        byte[] seventh = ReadBack(buffers[7], Size);
        byte[] last = ReadBack(buffers[19], Size);
        for (int index = 0; index < buffers.Length; index++)
        {
            buffers[index].Dispose();
        }

        _device.WaitIdle();
        GpuMemoryStatistics after = Read();

        sent.Should().Be(3, "six buffers of 10 MB are at most what may wait");
        most.Should().BeLessThan(before.UsedBytes + (3 * UploadQueue.MostWaiting));
        seventh[0].Should().Be(7);
        last[0].Should().Be(19);
        last.AsSpan(1).SequenceEqual(bytes.AsSpan(1)).Should().BeTrue();
        after.UsedBytes.Should().Be(before.UsedBytes);
    }

    [Fact]
    public void WhatAListStillRecordedUsesOutlivesListsSentBeforeIt()
    {
        byte[] bytes = Bytes(512, 6);
        using CommandList recorded = _device.CreateCommandList();
        using CommandList other = _device.CreateCommandList();
        using GpuBuffer readback = _device.CreateBuffer(new BufferDescription(512, BufferUsage.CopyDestination, MemoryLocation.Readback));
        GpuBuffer buffer = _device.CreateBuffer(Source(512), bytes);
        _device.WaitIdle();
        int objects = GraphicsDeviceTestsBuilder.CountObjects(_device);

        recorded.Begin();
        recorded.Barrier(buffer, ResourceState.CopySource);
        recorded.CopyBuffer(buffer, 0, readback, 0, 512);
        buffer.Dispose();
        other.Begin();
        other.End();
        _device.Submit(other);
        _device.WaitIdle();
        int whileRecorded = GraphicsDeviceTestsBuilder.CountObjects(_device);
        recorded.End();
        _device.Submit(recorded);
        _device.WaitIdle();

        byte[] read = new byte[512];
        readback.Read(read);
        whileRecorded.Should().Be(objects);
        GraphicsDeviceTestsBuilder.CountObjects(_device).Should().Be(objects - 1);
        read.Should().Equal(bytes);
    }

    [Fact]
    public void AListBegunAndNeverSentHoldsNothingBackOnceItIsGone()
    {
        GpuBuffer buffer = _device.CreateBuffer(Source(512));
        int objects = GraphicsDeviceTestsBuilder.CountObjects(_device);
        CommandList commands = _device.CreateCommandList();
        commands.Begin();
        commands.End();
        buffer.Dispose();

        commands.Dispose();
        _device.WaitIdle();

        GraphicsDeviceTestsBuilder.CountObjects(_device).Should().Be(objects - 1);
    }

    private static BufferDescription Source(long size)
    {
        return new BufferDescription(size, BufferUsage.ShaderRead | BufferUsage.CopySource | BufferUsage.CopyDestination);
    }

    private static byte[] Bytes(int count, int seed)
    {
        byte[] bytes = new byte[count];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    private byte[] ReadBack(GpuBuffer buffer, int size)
    {
        using CommandList commands = _device.CreateCommandList();
        using GpuBuffer readback = _device.CreateBuffer(new BufferDescription(size, BufferUsage.CopyDestination, MemoryLocation.Readback));
        commands.Begin();
        commands.Barrier(buffer, ResourceState.CopySource);
        commands.CopyBuffer(buffer, 0, readback, 0, size);
        commands.End();
        _device.Submit(commands);
        _device.WaitIdle();
        byte[] read = new byte[size];
        readback.Read(read);
        return read;
    }

    private GpuMemoryStatistics Read()
    {
        GpuMemoryStatistics statistics = new GpuMemoryStatistics();
        _device.GetMemory(ref statistics);
        return statistics;
    }
}
