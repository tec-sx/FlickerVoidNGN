namespace Straylight.Engine.Managers.Graphics.Pipelines;

/// <summary>Compiled SPIR-V shader code and the entry point to run.</summary>
public sealed class ShaderBytecode
{
    public readonly byte[] Code;
    public readonly string EntryPoint;

    public ShaderBytecode(byte[] code, string entryPoint = "main")
    {
        Code = code;
        EntryPoint = entryPoint;
    }
}
