using System;
using System.Collections.Generic;
using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Samplers;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>
/// Draws Dear ImGui's draw data over the main view, after its own passes and the interface: its textures (the font atlas) kept as
/// GPU textures, each frame's vertices and indices written to buffers of that frame's slot, grown when they run out. It records
/// nothing while the page is hidden.
/// </summary>
internal sealed unsafe class DebugPass : IRenderPass
{
    private const int VertexSize = 20;
    private const int IndexSize = 2;

    /// <summary>Frames a texture ImGui let go of waits before it is destroyed, so no frame in flight still reads it.</summary>
    private const int UnusedFrames = 3;

    private readonly GraphicsDevice _device;
    private readonly GpuPipeline _pipeline;
    private readonly GpuSampler _sampler;
    private readonly uint _linearOutput;
    private readonly List<GpuBuffer?> _vertices = new List<GpuBuffer?>();
    private readonly List<GpuBuffer?> _indices = new List<GpuBuffer?>();
    private readonly Dictionary<int, GpuTexture> _textures = new Dictionary<int, GpuTexture>();
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private readonly DebugInterface _page;

    public DebugPass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat outputFormat, DebugInterface page)
    {
        _device = device;
        _page = page;
        ShaderBytecode vertexShader = shaders.Load("Debug", "VertexMain");
        ShaderBytecode pixelShader = shaders.Load("Debug", "PixelMain");
        PixelFormat[] formats = new PixelFormat[] { outputFormat };
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.CullMode = CullMode.None;
        description.Blend = BlendMode.AlphaBlend;
        description.Name = "Debug";
        _pipeline = device.CreateGraphicsPipeline(description);
        SamplerDescription sampler = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Clamp);
        _sampler = device.CreateSampler(sampler);
        if (outputFormat.IsSrgb())
        {
            _linearOutput = 1;
        }
    }

    public string Name
    {
        get
        {
            return "Debug";
        }
    }

    /// <summary>The textures ImGui uploaded, its font atlas first.</summary>
    public int Textures
    {
        get
        {
            return _textures.Count;
        }
    }

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        if (!_page.HasDrawData)
        {
            return;
        }

        ImDrawDataPtr drawData = _page.DrawData;
        UpdateTextures(drawData);
        if (drawData.CmdListsCount == 0 || drawData.TotalVtxCount == 0)
        {
            return;
        }

        int slot = context.FrameSlot;
        GpuBuffer vertices = Upload(_vertices, slot, VertexSize, drawData.TotalVtxCount, BufferUsage.ShaderRead, "Debug vertices");
        GpuBuffer indices = Upload(_indices, slot, IndexSize, drawData.TotalIdxCount, BufferUsage.Index, "Debug indices");
        int vertexBase = 0;
        int indexBase = 0;
        for (int list = 0; list < drawData.CmdListsCount; list++)
        {
            ImDrawListPtr commandList = drawData.CmdLists[list];
            ReadOnlySpan<byte> listVertices = new ReadOnlySpan<byte>(commandList.VtxBuffer.Data, commandList.VtxBuffer.Size * VertexSize);
            ReadOnlySpan<byte> listIndices = new ReadOnlySpan<byte>(commandList.IdxBuffer.Data, commandList.IdxBuffer.Size * IndexSize);
            vertices.Write(listVertices, (long)vertexBase * VertexSize);
            indices.Write(listIndices, (long)indexBase * IndexSize);
            vertexBase += commandList.VtxBuffer.Size;
            indexBase += commandList.IdxBuffer.Size;
        }

        CommandList commands = context.Commands;
        GpuTexture output = context.ColorTarget;
        int width = output.Description.Width;
        int height = output.Description.Height;
        commands.Barrier(output, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(output, LoadAction.Load);
        commands.BeginRendering(_target);
        Viewport viewport = new Viewport(0, 0, width, height);
        commands.SetViewport(viewport);
        commands.SetPipeline(_pipeline);
        commands.SetIndexBuffer(indices, IndexFormat.UInt16);

        // Pixels run down from the top left; clip space runs up.
        DebugConstants constants = new DebugConstants();
        constants.Scale = new Vector2(2f / width, -2f / height);
        constants.Translate = new Vector2(-1, 1);
        constants.Vertices = vertices.BindlessIndex;
        constants.Sampler = _sampler.BindlessIndex;
        constants.LinearOutput = _linearOutput;
        vertexBase = 0;
        indexBase = 0;
        for (int list = 0; list < drawData.CmdListsCount; list++)
        {
            ImDrawListPtr commandList = drawData.CmdLists[list];
            for (int index = 0; index < commandList.CmdBuffer.Size; index++)
            {
                ImDrawCmd command = commandList.CmdBuffer[index];
                if (command.UserCallback != null || command.ElemCount == 0)
                {
                    continue;
                }

                int left = Math.Clamp((int)command.ClipRect.X, 0, width);
                int top = Math.Clamp((int)command.ClipRect.Y, 0, height);
                int right = Math.Clamp((int)command.ClipRect.Z, 0, width);
                int bottom = Math.Clamp((int)command.ClipRect.W, 0, height);
                GpuTexture? texture;
                int textureId = (int)command.GetTexID().Handle;
                if (right <= left || bottom <= top || !_textures.TryGetValue(textureId, out texture))
                {
                    continue;
                }

                constants.Texture = texture.BindlessIndex;
                commands.SetScissor(left, top, right - left, bottom - top);
                commands.PushConstants(constants);
                commands.DrawIndexed((int)command.ElemCount, 1, indexBase + (int)command.IdxOffset, vertexBase + (int)command.VtxOffset);
            }

            vertexBase += commandList.VtxBuffer.Size;
            indexBase += commandList.IdxBuffer.Size;
        }

        commands.EndRendering();
    }

    public void Dispose()
    {
        foreach (GpuTexture texture in _textures.Values)
        {
            texture.Dispose();
        }

        _textures.Clear();
        Release(_vertices);
        Release(_indices);
        _sampler.Dispose();
        _pipeline.Dispose();
    }

    private static void Release(List<GpuBuffer?> buffers)
    {
        for (int i = 0; i < buffers.Count; i++)
        {
            GpuBuffer? buffer = buffers[i];
            if (buffer is not null)
            {
                buffer.Dispose();
            }
        }

        buffers.Clear();
    }

    // ImGui asks for textures to be made, updated (the whole texture is uploaded again) and destroyed through its draw data.
    private void UpdateTextures(ImDrawDataPtr drawData)
    {
        for (int index = 0; index < drawData.Textures.Size; index++)
        {
            ImTextureDataPtr data = drawData.Textures[index];
            if (data.Status == ImTextureStatus.WantCreate || data.Status == ImTextureStatus.WantUpdates)
            {
                Upload(data);
            }
            else if (data.Status == ImTextureStatus.WantDestroy && data.UnusedFrames >= UnusedFrames)
            {
                Destroy(data);
            }
        }
    }

    private void Upload(ImTextureDataPtr data)
    {
        int id = (int)data.GetTexID().Handle;
        GpuTexture? old;
        if (id != 0 && _textures.TryGetValue(id, out old))
        {
            old.Dispose();
        }
        else
        {
            id = _textures.Count + 1;
            while (_textures.ContainsKey(id))
            {
                id++;
            }
        }

        TextureDescription description = new TextureDescription(data.Width, data.Height, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        description.Name = "Debug texture";
        ReadOnlySpan<byte> pixels = new ReadOnlySpan<byte>(data.GetPixels(), data.Width * data.Height * 4);
        _textures[id] = _device.CreateTexture(description, pixels);
        data.SetTexID(new ImTextureID((ulong)id));
        data.SetStatus(ImTextureStatus.Ok);
    }

    private void Destroy(ImTextureDataPtr data)
    {
        int id = (int)data.GetTexID().Handle;
        GpuTexture? texture;
        if (_textures.Remove(id, out texture))
        {
            texture.Dispose();
        }

        data.SetTexID(new ImTextureID(0));
        data.SetStatus(ImTextureStatus.Destroyed);
    }

    private GpuBuffer Upload(List<GpuBuffer?> buffers, int slot, int elementSize, int count, BufferUsage usage, string name)
    {
        while (buffers.Count <= slot)
        {
            buffers.Add(null);
        }

        long size = (long)count * elementSize;
        GpuBuffer? buffer = buffers[slot];
        if (buffer is not null && buffer.Description.Size >= size)
        {
            return buffer;
        }

        if (buffer is not null)
        {
            buffer.Dispose();
        }

        uint rounded = BitOperations.RoundUpToPowerOf2((uint)size);
        BufferDescription description = new BufferDescription(rounded, usage, MemoryLocation.Upload);
        description.Name = name + " " + slot;
        buffer = _device.CreateBuffer(description);
        buffers[slot] = buffer;
        return buffer;
    }
}
