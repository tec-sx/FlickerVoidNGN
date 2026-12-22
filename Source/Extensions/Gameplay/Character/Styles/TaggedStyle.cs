using System.Text.Json;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Gameplay.Character.Styles;

/// <summary>The locomotion style a character walks in while it holds the tag (<c>Status.Drunk</c>), whatever its own.</summary>
public sealed class TaggedStyle : IAnimationData
{
    public Tag Tag;

    public StyleChoice Style = new StyleChoice();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Tag = reader.ReadTag(data, "tag", Tag);
        Style = reader.ReadObject(data, "style", Style);
    }
}
