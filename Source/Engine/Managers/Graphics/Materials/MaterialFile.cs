using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>
/// A <c>Name.fvmat</c> file, a material instance: values for the parameters the scene shader and its master declare, by name. A
/// parameter it leaves out keeps its parent's value, or the declared default at the top of the chain.
/// </summary>
public sealed class MaterialFile
{
    public const string Extension = ".fvmat";

    /// <summary>The master (<c>.fvmaster</c>) or material this one is an instance of, whose values it keeps where it sets none.</summary>
    public string? Parent { get; set; }

    public Dictionary<string, JsonElement> Parameters { get; set; } = new Dictionary<string, JsonElement>();
}
