using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>One level of detail: when it is used, the joints it drops or keeps, its weights, its parts' meshes and what of the pose graph it turns off.</summary>
public sealed class CharacterLod : IAnimationData
{
    /// <summary>The share of the screen's height below which the level is used, from 0 to 1.</summary>
    public float SwitchBelow = 0.35f;

    /// <summary>The skeleton's masks whose joints the level drops, such as <c>Fingers</c>.</summary>
    public List<string> Drop = new List<string>();

    /// <summary>Joints kept although a dropped mask holds them.</summary>
    public List<string> Keep = new List<string>();

    /// <summary>The most joints a vertex is moved by.</summary>
    public int MaxWeights = 4;

    /// <summary>Each part's mesh at this level, by the part's name; a part not named is simplified by the builder's default.</summary>
    public Dictionary<string, CharacterLodMesh> Meshes = new Dictionary<string, CharacterLodMesh>();

    /// <summary>The pose graph's features turned off at this level and farther, such as <c>Jiggle</c>, <c>Look</c> or <c>Feet</c>.</summary>
    public List<string> Off = new List<string>();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        SwitchBelow = reader.ReadFloat(data, "switchBelow", SwitchBelow);
        Drop = reader.ReadStringList(data, "drop", Drop);
        Keep = reader.ReadStringList(data, "keep", Keep);
        MaxWeights = reader.ReadInt(data, "maxWeights", MaxWeights);
        Meshes = reader.ReadObjectMap(data, "meshes", Meshes);
        Off = reader.ReadStringList(data, "off", Off);
    }
}
