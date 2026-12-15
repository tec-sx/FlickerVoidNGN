using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A moment of a timeline, sent as the lane's entity's animation event when it is passed, with the effects it applies then (the
/// player acting, the lane's entity acted on), as a door's toggle when the hand pushes it.
/// </summary>
public sealed class TimelineEvent : IAnimationData
{
    public string Name = "";

    public float Time;

    public List<Effect> Effects = new List<Effect>();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Name = reader.ReadString(data, "name", Name);
        Time = reader.ReadFloat(data, "time", Time);
        Effects = reader.ReadEffects(data, "effects", Effects);
    }
}
