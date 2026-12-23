using System;

using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// The pipelines a pass draws masters' materials with, one a master by its number in the material table, made from the master's
/// compiled pixel shader the first time it is asked for, without culling when it is two-sided, with the vertex shader that sways when
/// it sways, and made again once the table's
/// version of the master moves on (its file or its shader changed).
/// </summary>
internal sealed class MasterPipelines : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly ResourceManager _resources;
    private readonly MaterialTable _materials;
    private readonly ShaderBytecode _vertexShader;
    private readonly ShaderBytecode _swayShader;
    private readonly PixelFormat[] _colorFormats;
    private readonly PixelFormat _depthFormat;
    private readonly DepthState _depth;
    private readonly string _name;
    private readonly bool _cutsOnly;
    private GpuPipeline?[] _pipelines = new GpuPipeline?[8];
    private int[] _versions = new int[8];

    public MasterPipelines(GraphicsDevice device, ResourceManager resources, MaterialTable materials, ShaderBytecode vertexShader, ShaderBytecode swayShader, PixelFormat[] colorFormats, PixelFormat depthFormat, DepthState depth, string name, bool cutsOnly = false)
    {
        _device = device;
        _resources = resources;
        _materials = materials;
        _vertexShader = vertexShader;
        _swayShader = swayShader;
        _colorFormats = colorFormats;
        _depthFormat = depthFormat;
        _depth = depth;
        _name = name;
        _cutsOnly = cutsOnly;
    }

    public GpuPipeline Get(int master)
    {
        if (master >= _pipelines.Length)
        {
            int size = Math.Max(_pipelines.Length * 2, master + 1);
            Array.Resize(ref _pipelines, size);
            Array.Resize(ref _versions, size);
        }

        int version = _materials.GetMasterVersion(master);
        GpuPipeline? made = _pipelines[master];
        if (made != null && _versions[master] == version)
        {
            return made;
        }

        // The device destroys a replaced pipeline once the GPU is done with it.
        if (made != null)
        {
            made.Dispose();
        }

        string masterPath = _materials.GetMasterPath(master);
        MasterFile file = _materials.GetMasterFile(master);
        string entryPoint = file.EntryPoint;
        if (_cutsOnly)
        {
            entryPoint = MasterFile.CutEntryPoint;
        }

        string shaderPath = MasterFile.GetShaderPath(masterPath, entryPoint);
        byte[] code = _resources.ReadBytes(shaderPath);
        ShaderBytecode pixelShader = new ShaderBytecode(code, entryPoint);
        ShaderBytecode vertexShader = _vertexShader;
        if (file.Sways)
        {
            vertexShader = _swayShader;
        }

        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, _colorFormats);
        description.DepthFormat = _depthFormat;
        description.Depth = _depth;
        if (file.DepthFirst && !_cutsOnly)
        {
            description.Depth = new DepthState(true, false, CompareFunction.Equal);
        }

        description.CullMode = CullMode.Back;
        if (file.TwoSided)
        {
            description.CullMode = CullMode.None;
        }

        description.Name = string.Concat(_name, " ", masterPath);
        GpuPipeline pipeline = _device.CreateGraphicsPipeline(description);
        _pipelines[master] = pipeline;
        _versions[master] = version;
        return pipeline;
    }

    public void Dispose()
    {
        for (int master = 0; master < _pipelines.Length; master++)
        {
            GpuPipeline? pipeline = _pipelines[master];
            if (pipeline != null)
            {
                pipeline.Dispose();
            }

            _pipelines[master] = null;
        }
    }
}
