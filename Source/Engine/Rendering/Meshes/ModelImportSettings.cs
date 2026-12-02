using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using FlickerVoid.Engine.Runtime.Serialization;

namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// A <c>Name.glb.fvimport</c> file beside a model: how the content build imports it. A model without one keeps the normals its
/// file has, made flat where it has none, as glTF asks.
/// </summary>
public sealed record ModelImportSettings
{
    /// <summary>The extension a settings file adds to its model's name.</summary>
    public const string Extension = ".fvimport";

    [JsonPropertyName(JsonSchemas.SchemaProperty)]
    public string? Schema { get; set; }

    public ModelNormals Normals { get; set; } = ModelNormals.Import;

    /// <summary>With smooth normals, the sharpest angle two faces may meet at and still shade as one surface, in degrees.</summary>
    [Range(0, 180)]
    public float SmoothingAngle { get; set; } = 60;

    /// <summary>The settings file of a model.</summary>
    public static string GetPath(string modelPath) => modelPath + Extension;
}
