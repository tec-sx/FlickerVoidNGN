using System.Numerics;

namespace Straylight.Framework.UI.Screens;

/// <summary>What a screen in the world is made with.</summary>
public struct ScreenDescription
{
    /// <summary>The units and pixels a metre of a screen that says nothing of it.</summary>
    public const float UsualDensity = 200;

    /// <summary>The view's file, such as <c>Signs/Open.slview</c>.</summary>
    public string View;

    /// <summary>Its width and height in metres.</summary>
    public Vector2 Size;

    /// <summary>How many of the view's units, each a pixel of its picture, lie in a metre.</summary>
    public float Density;

    /// <summary>The material it is drawn as, its picture in place of the material's own; empty for a screen that shines.</summary>
    public string Material;

    /// <summary>
    /// How deep a box it is laid in as a decal, on what stands in it, in metres, half of them before the entity's middle; 0 for a flat
    /// card of its own.
    /// </summary>
    public float Laid;

    /// <summary>Whether the pointer reaches what is on it.</summary>
    public bool TakesPointer;

    public ScreenDescription(string view, Vector2 size)
    {
        View = view;
        Size = size;
        Density = UsualDensity;
        Material = string.Empty;
        Laid = 0;
        TakesPointer = false;
    }
}
