using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;


using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>
/// A <c>Name.glb.slimport</c> file beside a model: how the content build imports it (its normals, its size, the skeleton a
/// character on it is posed on and the takes left out) and where the editor's import writes its takes' clip files. A model
/// without one keeps the normals its file has, made flat where it has none, as glTF asks.
/// </summary>
public sealed record ModelImportSettings
{
    /// <summary>The extension a settings file adds to its model's name.</summary>
    public const string Extension = ContentFiles.ModelSettings;

    [JsonPropertyName("$schema")]
    public string? Schema { get; set; }

    public ModelNormals Normals { get; set; } = ModelNormals.Import;

    /// <summary>With smooth normals, the sharpest angle two faces may meet at and still shade as one surface, in degrees.</summary>
    [Range(0, 180)]
    public float SmoothingAngle { get; set; } = 60;

    /// <summary>How much larger the build makes the model, its rig and its takes than its file has them: 0.01 for a model made in centimetres.</summary>
    [Range(0.0001, 10000)]
    public float Scale { get; set; } = 1;

    /// <summary>The skeleton (<c>.slskeleton</c>) a character on the model is posed on, unless its animator or setup names one; empty for its own joints.</summary>
    public string Skeleton { get; set; } = "";

    /// <summary>The takes the build leaves out of the model's rig, by name.</summary>
    public List<string> SkippedTakes { get; set; } = [];

    /// <summary>The folder the editor's import writes a clip file into for each take it keeps; empty for none.</summary>
    public string Clips { get; set; } = "";

    /// <summary>
    /// The share of each part's triangles each simplified level of detail keeps, level 1 first, made by the builder; a part with
    /// levels of its own (<c>_LOD</c> nodes) keeps those.
    /// </summary>
    public List<float> Lods { get; set; } = [];

    /// <summary>The settings file of a model.</summary>
    public static string GetPath(string modelPath) => modelPath + Extension;
}
