namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>Where a timeline's bound entity comes from.</summary>
public enum TimelineBindingSource
{
    /// <summary>The character it is played on, whose setup holds it.</summary>
    Player,

    /// <summary>What it is played toward, as the interactable used.</summary>
    Target,

    /// <summary>The scene's entity of the binding's name.</summary>
    Named,

    /// <summary>The entity whoever starts it gives under the binding's name.</summary>
    Given,
}
