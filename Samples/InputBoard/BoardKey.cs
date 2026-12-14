using Straylight.Engine.Managers.Input;

namespace Straylight.Samples.InputBoard;

/// <summary>A key's place on the board, in key widths from the board's top left.</summary>
public readonly struct BoardKey
{
    public readonly Key Key;
    public readonly float X;
    public readonly float Y;
    public readonly float Width;

    public BoardKey(Key key, float x, float y, float width)
    {
        Key = key;
        X = x;
        Y = y;
        Width = width;
    }
}
