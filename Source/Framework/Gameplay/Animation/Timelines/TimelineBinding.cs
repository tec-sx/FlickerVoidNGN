using System.Text.Json;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>A name a timeline's lanes bind to, where its entity comes from when it is started, and what a target binding accepts.</summary>
public sealed class TimelineBinding : IAnimationData
{
    public string Name = "";

    public TimelineBindingSource Source = TimelineBindingSource.Named;

    /// <summary>The id (16 hex digits) of the loaded entity a <see cref="TimelineBindingSource.Named"/> binding plays on.</summary>
    public string Entity = "";

    /// <summary>
    /// The tag a <see cref="TimelineBindingSource.Target"/> binding's entity carries for the timeline to use it (<c>Interactable.Door</c>),
    /// a tag under it too; none takes anything.
    /// </summary>
    public Tag Accepts;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Name = reader.ReadString(data, "name", Name);
        Source = reader.ReadEnum(data, "source", Source);
        Entity = reader.ReadString(data, "entity", Entity);
        Accepts = reader.ReadTag(data, "accepts", Accepts);
    }
}
