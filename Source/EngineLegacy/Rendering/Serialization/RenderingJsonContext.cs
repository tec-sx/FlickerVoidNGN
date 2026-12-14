using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Rendering.PostProcessing;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Rendering.Serialization;

/// <summary>Source-generated JSON for rendering components, with the same rules as the runtime's files.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    UseStringEnumConverter = true,
    Converters = [typeof(Vector3JsonConverter)])]
[JsonSerializable(typeof(Camera))]
[JsonSerializable(typeof(MainCamera))]
[JsonSerializable(typeof(MeshRenderer))]
[JsonSerializable(typeof(PointLight))]
[JsonSerializable(typeof(SpotLight))]
[JsonSerializable(typeof(IrradianceVolume))]
[JsonSerializable(typeof(LightingMood))]
[JsonSerializable(typeof(MoodOverride))]
[JsonSerializable(typeof(LightingEnvironment))]
[JsonSerializable(typeof(CameraLens))]
[JsonSerializable(typeof(TextureSettings))]
[JsonSerializable(typeof(ModelImportSettings))]
[JsonSerializable(typeof(SceneMood))]
[JsonSerializable(typeof(SceneEnvironment))]
[JsonSerializable(typeof(IndoorVolume))]
[JsonSerializable(typeof(FogVolume))]
[JsonSerializable(typeof(Uncut))]
[JsonSerializable(typeof(InstancedSkin))]
[JsonSerializable(typeof(Doorway))]
[JsonSerializable(typeof(Outline))]
[JsonSerializable(typeof(ShaderParameters))]
[JsonSerializable(typeof(MaterialFile))]
[JsonSerializable(typeof(MasterFile))]
[JsonSerializable(typeof(CanvasFile))]
[JsonSerializable(typeof(FlareFile))]
public sealed partial class RenderingJsonContext : JsonSerializerContext;

