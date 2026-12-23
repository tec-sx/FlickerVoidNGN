using System;
using System.Text;

using Silk.NET.Vulkan;

using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Vulkan;

namespace Straylight.Engine.Graphics.Pipelines;

/// <summary>A graphics pipeline built for dynamic rendering with dynamic viewport and scissor, or a compute pipeline, on the bindless pipeline layout.</summary>
public sealed unsafe class GpuPipeline : IDisposable
{
    internal readonly Pipeline Handle;
    internal readonly PipelineBindPoint BindPoint;

    private const int EntryPointBytes = 192;

    private readonly GraphicsDevice _device;
    private bool _disposed;

    internal GpuPipeline(GraphicsDevice device, GraphicsPipelineDescription description)
    {
        _device = device;
        Vk vk = device.Vk;
        ShaderModule vertexModule = CreateModule(description.VertexShader.Code);
        ShaderModule pixelModule = default;
        Span<byte> vertexEntry = stackalloc byte[EntryPointBytes];
        Span<byte> pixelEntry = stackalloc byte[EntryPointBytes];
        WriteEntryPoint(description.VertexShader.EntryPoint, vertexEntry);
        ShaderBytecode? pixelShader = description.PixelShader;
        if (pixelShader != null)
        {
            pixelModule = CreateModule(pixelShader.Code);
            WriteEntryPoint(pixelShader.EntryPoint, pixelEntry);
        }

        try
        {
            fixed (byte* vertexName = vertexEntry)
            fixed (byte* pixelName = pixelEntry)
            {
                PipelineShaderStageCreateInfo* stages = stackalloc PipelineShaderStageCreateInfo[2];
                stages[0] = CreateStage(ShaderStageFlags.VertexBit, vertexModule, vertexName);
                stages[1] = CreateStage(ShaderStageFlags.FragmentBit, pixelModule, pixelName);
                Handle = CreatePipeline(description, stages);
            }
        }
        finally
        {
            vk.DestroyShaderModule(device.Handle, vertexModule, null);
            vk.DestroyShaderModule(device.Handle, pixelModule, null);
        }

        device.SetName(ObjectType.Pipeline, Handle.Handle, description.Name);
        BindPoint = PipelineBindPoint.Graphics;
    }

    internal GpuPipeline(GraphicsDevice device, ComputePipelineDescription description)
    {
        _device = device;
        ShaderModule module = CreateModule(description.ComputeShader.Code);
        Span<byte> entry = stackalloc byte[EntryPointBytes];
        WriteEntryPoint(description.ComputeShader.EntryPoint, entry);
        try
        {
            fixed (byte* name = entry)
            {
                ComputePipelineCreateInfo info = new ComputePipelineCreateInfo
                {
                    SType = StructureType.ComputePipelineCreateInfo,
                    Stage = CreateStage(ShaderStageFlags.ComputeBit, module, name),
                    Layout = device.Bindless.PipelineLayout,
                };
                Pipeline pipeline;
                VulkanResult.Check(device.Vk.CreateComputePipelines(device.Handle, device.Pipelines.Handle, 1, &info, null, out pipeline));
                device.Pipelines.CountMade(description.ComputeShader.Code, default);
                Handle = pipeline;
            }
        }
        finally
        {
            device.Vk.DestroyShaderModule(device.Handle, module, null);
        }

        device.SetName(ObjectType.Pipeline, Handle.Handle, description.Name);
        BindPoint = PipelineBindPoint.Compute;
    }

    /// <summary>Lets go of the pipeline once the GPU has finished what was submitted before.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.ReleaseLater(ReleaseKind.Pipeline, Handle.Handle);
    }

    /// <summary>Writes the entry point's name as UTF-8 ending with a zero, as Vulkan reads it.</summary>
    private static void WriteEntryPoint(string name, Span<byte> bytes)
    {
        if (name.Length >= EntryPointBytes / 3)
        {
            throw new ArgumentException("A shader's entry point name is at most " + (EntryPointBytes / 3 - 1) + " characters.", nameof(name));
        }

        int length = Encoding.UTF8.GetBytes(name, bytes);
        bytes[length] = 0;
    }

    private static PipelineShaderStageCreateInfo CreateStage(ShaderStageFlags stage, ShaderModule module, byte* entryPoint)
    {
        return new PipelineShaderStageCreateInfo
        {
            SType = StructureType.PipelineShaderStageCreateInfo,
            Stage = stage,
            Module = module,
            PName = entryPoint,
        };
    }

    private ShaderModule CreateModule(byte[] code)
    {
        fixed (byte* bytes = code)
        {
            ShaderModuleCreateInfo info = new ShaderModuleCreateInfo
            {
                SType = StructureType.ShaderModuleCreateInfo,
                CodeSize = (nuint)code.Length,
                PCode = (uint*)bytes,
            };
            ShaderModule module;
            VulkanResult.Check(_device.Vk.CreateShaderModule(_device.Handle, &info, null, out module));
            return module;
        }
    }

    private Pipeline CreatePipeline(GraphicsPipelineDescription description, PipelineShaderStageCreateInfo* stages)
    {
        int colorCount = description.ColorFormats.Length;
        Format* colorFormats = stackalloc Format[colorCount];
        PipelineColorBlendAttachmentState* blends = stackalloc PipelineColorBlendAttachmentState[colorCount];
        PipelineColorBlendAttachmentState blend = description.Blend.ToVulkan();
        for (int index = 0; index < colorCount; index++)
        {
            colorFormats[index] = description.ColorFormats[index].ToVulkan();
            blends[index] = blend;
        }

        Format depthFormat = description.DepthFormat.ToVulkan();
        Format stencilFormat = Format.Undefined;
        if (description.DepthFormat.HasStencil())
        {
            stencilFormat = depthFormat;
        }

        PipelineRenderingCreateInfo rendering = new PipelineRenderingCreateInfo
        {
            SType = StructureType.PipelineRenderingCreateInfo,
            ColorAttachmentCount = (uint)colorCount,
            PColorAttachmentFormats = colorFormats,
            DepthAttachmentFormat = depthFormat,
            StencilAttachmentFormat = stencilFormat,
        };

        // Vertices come from bindless buffers, so there is no vertex input.
        PipelineVertexInputStateCreateInfo vertexInput = new PipelineVertexInputStateCreateInfo { SType = StructureType.PipelineVertexInputStateCreateInfo };
        PipelineInputAssemblyStateCreateInfo inputAssembly = new PipelineInputAssemblyStateCreateInfo
        {
            SType = StructureType.PipelineInputAssemblyStateCreateInfo,
            Topology = description.Topology.ToVulkan(),
        };
        PipelineViewportStateCreateInfo viewport = new PipelineViewportStateCreateInfo
        {
            SType = StructureType.PipelineViewportStateCreateInfo,
            ViewportCount = 1,
            ScissorCount = 1,
        };

        // The viewport is flipped (CommandList.SetViewport), so clip space is y-up and front faces wind clockwise on screen.
        PipelineRasterizationStateCreateInfo rasterization = new PipelineRasterizationStateCreateInfo
        {
            SType = StructureType.PipelineRasterizationStateCreateInfo,
            PolygonMode = PolygonMode.Fill,
            CullMode = description.CullMode.ToVulkan(),
            FrontFace = FrontFace.Clockwise,
            LineWidth = 1,
        };
        PipelineMultisampleStateCreateInfo multisample = new PipelineMultisampleStateCreateInfo
        {
            SType = StructureType.PipelineMultisampleStateCreateInfo,
            RasterizationSamples = SampleCountFlags.Count1Bit,
        };
        if (description.Samples == 4)
        {
            multisample.RasterizationSamples = SampleCountFlags.Count4Bit;
        }

        PipelineDepthStencilStateCreateInfo depth = new PipelineDepthStencilStateCreateInfo
        {
            SType = StructureType.PipelineDepthStencilStateCreateInfo,
            DepthTestEnable = description.Depth.Test,
            DepthWriteEnable = description.Depth.Write,
            DepthCompareOp = description.Depth.Compare.ToVulkan(),
        };
        PipelineColorBlendStateCreateInfo colorBlend = new PipelineColorBlendStateCreateInfo
        {
            SType = StructureType.PipelineColorBlendStateCreateInfo,
            AttachmentCount = (uint)colorCount,
            PAttachments = blends,
        };
        DynamicState* dynamicStates = stackalloc DynamicState[] { DynamicState.Viewport, DynamicState.Scissor };
        PipelineDynamicStateCreateInfo dynamic = new PipelineDynamicStateCreateInfo
        {
            SType = StructureType.PipelineDynamicStateCreateInfo,
            DynamicStateCount = 2,
            PDynamicStates = dynamicStates,
        };

        uint stageCount = 1;
        ReadOnlySpan<byte> pixelCode = default;
        if (description.PixelShader != null)
        {
            stageCount = 2;
            pixelCode = description.PixelShader.Code;
        }

        GraphicsPipelineCreateInfo info = new GraphicsPipelineCreateInfo
        {
            SType = StructureType.GraphicsPipelineCreateInfo,
            PNext = &rendering,
            StageCount = stageCount,
            PStages = stages,
            PVertexInputState = &vertexInput,
            PInputAssemblyState = &inputAssembly,
            PViewportState = &viewport,
            PRasterizationState = &rasterization,
            PMultisampleState = &multisample,
            PDepthStencilState = &depth,
            PColorBlendState = &colorBlend,
            PDynamicState = &dynamic,
            Layout = _device.Bindless.PipelineLayout,
        };
        Pipeline pipeline;
        VulkanResult.Check(_device.Vk.CreateGraphicsPipelines(_device.Handle, _device.Pipelines.Handle, 1, &info, null, out pipeline));
        _device.Pipelines.CountMade(description.VertexShader.Code, pixelCode);
        return pipeline;
    }
}

