using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// One way a character does a motion: what it plays (a clip, model take or blend space) and the tags it is for; the entry whose
/// tags the character holds and that holds the most of them plays.
/// </summary>
public sealed class MotionEntry : IAnimationData
{
    public string Name = "";

    public List<Tag> Tags = new List<Tag>();

    public string Plays = "";

    /// <summary>A timeline of the character's setup played in place of <see cref="Plays"/>, by name (<c>Use.Door</c>), Mannequin's fragment.</summary>
    public string Timeline = "";

    /// <summary>The seconds it blends in over when a change of tags picks it while its state plays; none takes the state's.</summary>
    public float? BlendIn;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Name = reader.ReadString(data, "name", Name);
        Tags = reader.ReadTagList(data, "tags", Tags);
        Plays = reader.ReadString(data, "plays", Plays);
        Timeline = reader.ReadString(data, "timeline", Timeline);
        BlendIn = reader.ReadOptionalFloat(data, "blendIn", BlendIn);
    }
}
