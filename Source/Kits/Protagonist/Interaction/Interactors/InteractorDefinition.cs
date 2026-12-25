using System;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction.Interactors;

/// <summary>
/// A kind of interactor (<c>"type": "interactor"</c>): its kind under <c>Interactor</c>, the tags it gives its entity, the actions it may
/// not do, how near it must be to do an offer, how far
/// above or below it a thing may be, how far and how wide in front it looks for the nearest thing, and its eyes' height.
/// </summary>
public sealed class InteractorDefinition : Definition
{
    public Tag Kind;
    public Tag[] GrantedTags = Array.Empty<Tag>();
    public Tag[] BlockedActions = Array.Empty<Tag>();
    public float Reach = 1.5f;
    public float HeightReach = 2;
    public float Range = 4;
    public float Angle = 60;
    public float EyeHeight = 1.6f;
}
