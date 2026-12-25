using System.Reflection;
using System.Text.Json;

using Straylight.Engine.Graphics.Materials;
using Straylight.Tools.Builder.Caching;
using Straylight.Tools.Builder.Formats;
using Straylight.Tools.Builder.Importing;
using Straylight.Tools.ShaderCompiler;

namespace Straylight.Tools.Builder.Shaders;

/// <summary>
/// Builds <c>Name.slmaster</c> master materials: copies the file, which the renderer reads for the master's parameters, and
/// compiles the geometry pass of <c>Name.hlsl</c>'s <c>SurfaceOf</c> (<see cref="MasterCode"/>) into
/// <c>Name.GeometryMain.spv</c>, or a glass's transparent pass into <c>Name.TransparentMain.spv</c>, its includes found beside it and
/// then among the engine's rendering shaders; then once more with <c>LAID</c> defined into <c>NameLaid.GeometryMain.spv</c>, for draws
/// that have more to them than a flat painting: a relief seen as depth, or something laid over them.
/// </summary>
public sealed class MasterImporter(IShaderCompiler compiler, string engineShaders) : IAssetImporter
{
    public string Name => "Master";

    public int Version => 8;

    public IReadOnlyList<string> Extensions { get; } = [ContentFiles.Master];

    /// <summary>The engine's rendering shaders the builder was built beside, which masters include.</summary>
    public static string EngineShaders
    {
        get
        {
            IEnumerable<AssemblyMetadataAttribute> metadata = typeof(MasterImporter).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>();
            AssemblyMetadataAttribute shaders = metadata.First(static attribute => attribute.Key == "EngineShaders");
            return Path.GetFullPath(shaders.Value!);
        }
    }

    public void Import(AssetImportContext context)
    {
        byte[] json = File.ReadAllBytes(context.SourceFullPath);
        MasterFile master = JsonSerializer.Deserialize(json, FormatsJsonContext.Default.MasterFile)
            ?? throw new InvalidDataException($"{context.SourcePath} is empty.");
        string hlslPath = context.SourceFullPath[..^ContentFiles.Master.Length] + ".hlsl";
        if (!File.Exists(hlslPath))
        {
            throw new InvalidDataException($"{context.SourcePath} has no {Path.GetFileName(hlslPath)} beside it.");
        }

        string[] includeDirectories = [engineShaders];
        ShaderIncludes.Record(context, hlslPath, includeDirectories);
        string sceneSurface = Path.Combine(engineShaders, "SceneSurface.hlsl");
        string entryPoint = master.EntryPoint;
        string passFile = MasterCode.GeometryFile;
        if (entryPoint == MasterFile.TransparentEntryPoint)
        {
            passFile = MasterCode.TransparentFile;
        }

        string pass = Path.Combine(engineShaders, passFile);
        ShaderIncludes.Record(context, sceneSurface, includeDirectories);
        ShaderIncludes.Record(context, pass, includeDirectories);
        int offset = GetSceneParametersSize(context);
        string hlslFile = Path.GetFileName(hlslPath);
        string code = MasterCode.Generate(hlslFile, master.Parameters, offset, passFile);
        // Named beside the master's HLSL, so its quoted includes are found there first.
        string generatedPath = context.SourceFullPath + ".hlsl";
        ShaderSource plain = new ShaderSource(code, entryPoint, ShaderStage.Pixel) { Name = generatedPath, IncludeDirectories = includeDirectories };
        Compile(context, plain, MasterFile.GetShaderPath(context.SourcePath, entryPoint, false));
        ShaderSource laid = plain with { Defines = ["LAID"] };
        Compile(context, laid, MasterFile.GetShaderPath(context.SourcePath, entryPoint, true));
        string copyPath = context.GetOutputPath(context.SourcePath);
        File.WriteAllBytes(copyPath, json);
    }

    private void Compile(AssetImportContext context, ShaderSource source, string shaderPath)
    {
        ShaderCompileResult result = compiler.Compile(source);
        if (!result.Succeeded)
        {
            throw new InvalidDataException($"The master's {source.EntryPoint} failed to compile:\n{result.Messages}");
        }

        string outputPath = context.GetOutputPath(shaderPath);
        File.WriteAllBytes(outputPath, result.Bytecode);
    }

    /// <summary>Where a master's parameters start in a material's buffer: after the scene shader's and the shading model's.</summary>
    private int GetSceneParametersSize(AssetImportContext context)
    {
        string scenePath = Path.Combine(engineShaders, "Scene" + ContentFiles.Shader);
        context.AddEngineDependency(scenePath);
        string json = File.ReadAllText(scenePath);
        ShaderAssetData scene = JsonSerializer.Deserialize(json, BuilderJsonContext.Default.ShaderAssetData)
            ?? throw new InvalidDataException($"{scenePath} is empty.");
        List<ShaderParameter> parameters = scene.Parameters ?? [];
        return (MaterialLayout.CountValues(parameters) + MaterialLayout.ModelValues) * sizeof(float);
    }
}
