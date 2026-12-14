namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>
/// How the lighting pass lights a master's surfaces; the shaders' <c>Shading</c> values follow this order. A model reads up to four
/// values of the material's (<see cref="MaterialLayout.GetModelValues"/>) beside the scene shader's controls.
/// </summary>
public enum ShadingModel
{
    /// <summary>Ramp, wrap, shadow tint, rim, highlight and glow over the paint.</summary>
    Painted,

    /// <summary>Paint over metal: the more metal, the less diffuse light and the more the highlight and reflection take the paint's colour (<c>metalness</c>).</summary>
    Metal,

    /// <summary>Paint that shines by itself, such as a neon tube or a screen: its colour times <c>glow</c>, plus the light it takes scaled by <c>lit</c>.</summary>
    Glow,

    /// <summary>Skin, wax or leaves: light wraps further round the terminator in the <c>scatter</c> colour, by <c>scatterWidth</c>.</summary>
    Skin,

    /// <summary>
    /// Glass, drawn after lighting over the lit scene and never into the G-buffer: what is behind it bent by <c>bend</c> and blurred by
    /// <c>frost</c>, tinted by its colour, with a reflection toward its edges; where its paint covers it, the paint is lit as paint is.
    /// </summary>
    Glass,
}
