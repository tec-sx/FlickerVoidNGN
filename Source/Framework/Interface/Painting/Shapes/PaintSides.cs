namespace Straylight.Framework.Painting.Shapes;

/// <summary>A length for each side of a box.</summary>
public struct PaintSides
{
    public float Left;
    public float Top;
    public float Right;
    public float Bottom;

    public PaintSides(float all)
    {
        Left = all;
        Top = all;
        Right = all;
        Bottom = all;
    }

    public PaintSides(float left, float top, float right, float bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    public readonly bool IsZero
    {
        get
        {
            return Left == 0 && Top == 0 && Right == 0 && Bottom == 0;
        }
    }
}
