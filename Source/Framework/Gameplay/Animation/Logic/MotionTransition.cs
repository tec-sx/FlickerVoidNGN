using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// What plays at the start of a motion when it follows another (Idle to Move: a start step), before the motion itself, for the
/// tags it is for; empty <see cref="From"/> or <see cref="To"/> matches any, so a sit down and a stand up are transitions too.
/// </summary>
public sealed class MotionTransition : IAnimationData
{
    public string From = "";

    public string To = "";

    public List<Tag> Tags = new List<Tag>();

    public string Plays = "";

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        From = reader.ReadString(data, "from", From);
        To = reader.ReadString(data, "to", To);
        Tags = reader.ReadTagList(data, "tags", Tags);
        Plays = reader.ReadString(data, "plays", Plays);
    }
}
