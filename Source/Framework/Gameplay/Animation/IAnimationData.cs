using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>A part of an animation file that reads itself from its JSON, keeping its defaults for what the data leaves out.</summary>
public interface IAnimationData
{
    void Read(JsonElement data, AnimationReader reader);
}
