namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>One level of detail: when it is used, the joints it drops or keeps, its weights, its parts' meshes and what of the pose graph it turns off.</summary>
public sealed class CharacterLod
{
    /// <summary>The share of the screen's height below which the level is used, from 0 to 1.</summary>
    public float SwitchBelow { get; set; } = 0.35f;

    /// <summary>The skeleton's masks whose joints the level drops, such as <c>Fingers</c>.</summary>
    public List<string> Drop { get; set; } = [];

    /// <summary>Joints kept although a dropped mask holds them.</summary>
    public List<string> Keep { get; set; } = [];

    /// <summary>The most joints a vertex is moved by.</summary>
    public int MaxWeights { get; set; } = 4;

    /// <summary>Each part's mesh at this level, by the part's name; a part not named is simplified by the builder's default.</summary>
    public Dictionary<string, CharacterLodMesh> Meshes { get; set; } = [];

    /// <summary>The pose graph's features turned off at this level and farther, such as <c>Jiggle</c>, <c>Look</c> or <c>Feet</c>.</summary>
    public List<string> Off { get; set; } = [];
}
