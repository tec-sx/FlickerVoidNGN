using System;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Resources;

namespace Straylight.Engine.Graphics.Meshes;

/// <summary>Copies meshes back from the graphics card, in one command list for all of them.</summary>
internal static class MeshReader
{
    public static MeshCopy[] Read(GraphicsDevice device, MeshTable table, ReadOnlySpan<Mesh> meshes)
    {
        MeshCopy[] copies = new MeshCopy[meshes.Length];
        long size = 0;
        for (int index = 0; index < meshes.Length; index++)
        {
            ref readonly MeshPlace place = ref table.GetPlace(meshes[index].Handle);
            size += GetSize(in place);
        }

        BufferDescription description = new BufferDescription(Math.Max(size, sizeof(uint)), BufferUsage.CopyDestination, MemoryLocation.Readback);
        description.Name = "Mesh readback";
        using GpuBuffer readback = device.CreateBuffer(in description);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        long at = 0;
        for (int index = 0; index < meshes.Length; index++)
        {
            ref readonly MeshPlace place = ref table.GetPlace(meshes[index].Handle);
            Copy(commands, in place, readback, at);
            at += GetSize(in place);
        }

        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        at = 0;
        for (int index = 0; index < meshes.Length; index++)
        {
            MeshHandle mesh = meshes[index].Handle;
            ref readonly MeshPlace place = ref table.GetPlace(mesh);
            copies[index] = Read(table, mesh, in place, readback, at);
            at += GetSize(in place);
        }

        return copies;
    }

    private static long GetVerticesSize(in MeshPlace place)
    {
        return (long)place.VertexCount * (MeshTable.PositionSize + MeshTable.AttributesSize);
    }

    private static long GetSize(in MeshPlace place)
    {
        return GetVerticesSize(in place) + ((long)place.IndexCount * sizeof(uint));
    }

    // The positions and the attributes lie one behind the other. The buffer is left as it was, for the frames that draw from it.
    private static void Copy(CommandList commands, in MeshPlace place, GpuBuffer readback, long at)
    {
        GpuBuffer? buffer = place.Buffer;
        if (buffer == null)
        {
            return;
        }

        ResourceState before = buffer.State;
        commands.Barrier(buffer, ResourceState.CopySource);
        long vertices = GetVerticesSize(in place);
        if (vertices > 0)
        {
            commands.CopyBuffer(buffer, place.Vertices.Positions, readback, at, vertices);
        }

        if (place.IndexCount > 0)
        {
            commands.CopyBuffer(buffer, place.FirstIndex * (long)sizeof(uint), readback, at + vertices, (long)place.IndexCount * sizeof(uint));
        }

        commands.Barrier(buffer, before);
    }

    private static MeshCopy Read(MeshTable table, MeshHandle mesh, in MeshPlace place, GpuBuffer readback, long at)
    {
        Vector3[] positions = new Vector3[place.VertexCount];
        VertexAttributes[] attributes = new VertexAttributes[place.VertexCount];
        uint[] all = new uint[place.IndexCount];
        Span<byte> positionBytes = MemoryMarshal.AsBytes(positions.AsSpan());
        Span<byte> attributeBytes = MemoryMarshal.AsBytes(attributes.AsSpan());
        Span<byte> indexBytes = MemoryMarshal.AsBytes(all.AsSpan());
        readback.Read(positionBytes, at);
        at += positionBytes.Length;
        readback.Read(attributeBytes, at);
        at += attributeBytes.Length;
        readback.Read(indexBytes, at);

        ReadOnlySpan<MeshPart> parts = table.GetParts(mesh);
        ReadOnlySpan<int> level = ReadOnlySpan<int>.Empty;
        if (table.GetLevelCount(mesh) > 0)
        {
            level = table.GetLevelParts(mesh, 0);
        }

        int[] starts = new int[level.Length + 1];
        for (int index = 0; index < level.Length; index++)
        {
            starts[index + 1] = starts[index] + parts[level[index]].IndexCount;
        }

        uint[] indices = new uint[starts[level.Length]];
        for (int index = 0; index < level.Length; index++)
        {
            MeshPart part = parts[level[index]];
            Array.Copy(all, part.FirstIndex, indices, starts[index], part.IndexCount);
        }

        return new MeshCopy(positions, attributes, indices, level.ToArray(), starts, place.Version);
    }
}
