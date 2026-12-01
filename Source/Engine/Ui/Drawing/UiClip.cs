namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>What a placement's quads are cut to.</summary>
public enum UiClip : uint
{
    None = 0,
    Rectangle = 1,

    /// <summary>The ellipse inside the clip rectangle, such as a round minimap.</summary>
    Ellipse = 2,
}
