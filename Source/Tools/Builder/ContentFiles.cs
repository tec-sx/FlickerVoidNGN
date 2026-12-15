namespace FlickerVoid.Tools.Builder;

/// <summary>The endings of the Straylight files the builder reads and writes.</summary>
public static class ContentFiles
{
    public const string Shader = ".slshader";
    public const string ShaderParameters = ".slparams";
    public const string Master = ".slmaster";
    public const string Model = ".slmodel";
    public const string Rig = ".slrig";
    public const string Clip = ".slclip";

    /// <summary>What a clip's build adds to its file's name: <c>Walk.slclip.bin</c>.</summary>
    public const string BuiltClipSuffix = ".bin";

    public const string CompressionPreset = ".slcompression";

    /// <summary>An image's settings beside it: <c>Paper.png.sltexture</c>.</summary>
    public const string TextureSettings = ".sltexture";

    /// <summary>A model's import settings beside it: <c>Fox.glb.slimport</c>.</summary>
    public const string ModelSettings = ".slimport";
}
