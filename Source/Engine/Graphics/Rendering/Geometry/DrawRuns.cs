using System;
using System.Runtime.InteropServices;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Skinning;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// Draws of single meshes on their way to the GPU: gathered as rows of indirect draws, one run for each buffer their indices lie in, and
/// sent in one call a run, however many meshes it draws. A row's first instance is its draw's number, by which the vertex shader finds
/// its record, so nothing is bound or pushed between them. <see cref="SendGroup"/> is the one loop a pass draws the frame's solid
/// parts by: those single meshes, then the instanced skins and the batches.
/// </summary>
internal sealed class DrawRuns : IDisposable
{
    private readonly FrameBufferRing _arguments;
    private readonly RenderStatistics _statistics;
    private GpuBuffer?[] _indices = new GpuBuffer?[4];
    private DrawArguments[][] _rows = new DrawArguments[4][];
    private int[] _counts = new int[4];
    private int _runCount;
    private int _used;
    private GpuBuffer? _buffer;

    public DrawRuns(GraphicsDevice device, int framesInFlight, RenderStatistics statistics)
    {
        _statistics = statistics;
        _arguments = new FrameBufferRing(device, framesInFlight, BufferUsage.Indirect, "Draw arguments");
    }

    /// <summary>Starts a frame, whose rows go where those of the frame that many before have been read.</summary>
    public void Begin()
    {
        _arguments.Advance();
        _used = 0;
    }

    /// <summary>Gathers a draw, which has indices.</summary>
    public void Add(DrawList draws, int draw)
    {
        GpuBuffer? indices = draws.Indices[draw];
        int run = 0;
        while (run < _runCount && !ReferenceEquals(_indices[run], indices))
        {
            run++;
        }

        if (run == _runCount)
        {
            AddRun(indices);
        }

        DrawArguments[] rows = _rows[run];
        int count = _counts[run];
        if (count == rows.Length)
        {
            Array.Resize(ref rows, count * 2);
            _rows[run] = rows;
        }

        ref DrawArguments row = ref rows[count];
        row.IndexCount = (uint)draws.IndexCount[draw];
        row.InstanceCount = 1;
        row.FirstIndex = (uint)draws.FirstIndex[draw];
        row.VertexOffset = 0;
        row.FirstInstance = (uint)draw;
        _counts[run] = count + 1;
    }

    /// <summary>Draws what was gathered with the pipeline and constants set now, in the order gathered where all lies in one buffer.</summary>
    public void Send(CommandList commands)
    {
        for (int run = 0; run < _runCount; run++)
        {
            int count = _counts[run];
            ReadOnlySpan<DrawArguments> rows = new ReadOnlySpan<DrawArguments>(_rows[run], 0, count);
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(rows);
            GpuBuffer buffer = _arguments.Get(_used + bytes.Length);
            if (!ReferenceEquals(buffer, _buffer))
            {
                _buffer = buffer;
                _used = 0;
            }

            buffer.Write(bytes, _used);
            commands.SetIndexBuffer(_indices[run]!, IndexFormat.UInt32);
            commands.DrawIndexedIndirect(buffer, _used, count);
            _used += bytes.Length;
            _statistics.MeshCalls++;
            _counts[run] = 0;
            _indices[run] = null;
        }

        _runCount = 0;
    }

    /// <summary>Draws the draws sorted into the group (<see cref="DrawList.Group"/>) with the pipeline set now.</summary>
    public void SendGroup(RenderContext context, int group)
    {
        CommandList commands = context.Commands;
        DrawList draws = context.Draws;
        int[] groups = draws.Group;
        SceneConstants constants = new SceneConstants(context.FrameBuffer);
        commands.PushConstants(constants);
        for (int draw = 0; draw < context.SkinDrawStart; draw++)
        {
            if (groups[draw] == group)
            {
                Add(draws, draw);
            }
        }

        Send(commands);
        for (int draw = context.SkinDrawStart; draw < draws.Count; draw++)
        {
            if (groups[draw] != group)
            {
                continue;
            }

            constants.Draw = (uint)draw;
            commands.SetIndexBuffer(draws.Indices[draw]!, IndexFormat.UInt32);
            if (draw < context.BatchDrawStart)
            {
                // A part's instanced skins: the copies the camera sees, which lie first.
                SkinnedCopyDraw skinned = context.SkinnedCopies[draw - context.SkinDrawStart];
                constants.Copies = skinned.Copies.BindlessIndex;
                commands.PushConstants(constants);
                commands.DrawIndexed(draws.IndexCount[draw], skinned.InView, draws.FirstIndex[draw]);
                continue;
            }

            // The copies the view's cull kept, as many as it wrote into the part's arguments.
            BatchDraw batch = context.Batches[draws.Batch[draw]];
            constants.Copies = batch.Copies.BindlessIndex;
            constants.Visible = batch.Visible.BindlessIndex;
            commands.PushConstants(constants);
            long offset = BatchBuffers.ArgumentsOffset(draws.Part[draw]);
            commands.DrawIndexedIndirect(batch.Arguments, offset);
        }
    }

    public void Dispose()
    {
        _arguments.Dispose();
    }

    private void AddRun(GpuBuffer? indices)
    {
        if (_runCount == _indices.Length)
        {
            Array.Resize(ref _indices, _runCount * 2);
            Array.Resize(ref _rows, _runCount * 2);
            Array.Resize(ref _counts, _runCount * 2);
        }

        if (_rows[_runCount] == null)
        {
            _rows[_runCount] = new DrawArguments[64];
        }

        _indices[_runCount] = indices;
        _runCount++;
    }
}
