using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Models;

/// <summary>A picture that something else draws anew each frame, such as a small scene, as large as the Stage that shows it.</summary>
public abstract class StagePicture
{
    /// <summary>Its texture; false while nothing was drawn yet.</summary>
    public abstract bool Find(out PaintPicture picture);

    /// <summary>It is on the screen now, so many of the target's pixels large; told again each frame it is.</summary>
    public abstract void Show(int width, int height);

    /// <summary>It is on the screen no longer.</summary>
    public abstract void Hide();

    /// <summary>The pointer was dragged over it, by so many of the views' units.</summary>
    public abstract void Drag(Vector2 way);
}
