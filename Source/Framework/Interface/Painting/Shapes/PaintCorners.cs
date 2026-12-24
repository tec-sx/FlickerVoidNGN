namespace Straylight.Framework.Painting.Shapes;

/// <summary>How far each corner of a box is taken in: more than zero rounds it with that radius, less than zero cuts it straight.</summary>
public struct PaintCorners
{
    public float TopLeft;
    public float TopRight;
    public float BottomRight;
    public float BottomLeft;

    public PaintCorners(float all)
    {
        TopLeft = all;
        TopRight = all;
        BottomRight = all;
        BottomLeft = all;
    }

    public PaintCorners(float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        TopLeft = topLeft;
        TopRight = topRight;
        BottomRight = bottomRight;
        BottomLeft = bottomLeft;
    }

    public readonly bool IsZero
    {
        get
        {
            return TopLeft == 0 && TopRight == 0 && BottomRight == 0 && BottomLeft == 0;
        }
    }
}
