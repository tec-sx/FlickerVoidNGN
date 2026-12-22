namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>
/// How the pointer looks: the system's own shapes, numbered as SDL numbers them, none at all, or a picture, whose number
/// <see cref="Window.AddCursor"/> gives.
/// </summary>
public enum CursorShape
{
    Arrow,
    Text,
    Wait,
    Cross,
    WaitArrow,
    SizeNwse,
    SizeNesw,
    SizeWe,
    SizeNs,
    SizeAll,
    No,
    Hand,
    Hidden,
}
