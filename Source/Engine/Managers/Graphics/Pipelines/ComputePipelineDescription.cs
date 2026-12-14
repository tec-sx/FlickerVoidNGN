namespace Straylight.Engine.Managers.Graphics.Pipelines;

/// <summary>A compute shader; like draws, it reads and writes resources through push constants holding bindless indices.</summary>
public sealed class ComputePipelineDescription
{
    public ShaderBytecode ComputeShader;

    /// <summary>Shown in debuggers and validation messages.</summary>
    public string? Name;

    public ComputePipelineDescription(ShaderBytecode computeShader)
    {
        ComputeShader = computeShader;
    }
}
