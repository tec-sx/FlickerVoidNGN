using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// An opening as the maker cuts it: its wall, its middle along the wall, its width, its bottom and top above the floor, and its
/// corners' sizes in metres with their profiles, the fitting's size and corners laid over the plan's.
/// </summary>
public struct OpeningShape
{
    public int Id;
    public int Wall;
    public float Along;
    public float Width;
    public float Bottom;
    public float Top;
    public OpeningCorner TopLeft;
    public OpeningCorner TopRight;
    public OpeningCorner BottomRight;
    public OpeningCorner BottomLeft;

    public OpeningCorner GetCorner(int corner)
    {
        if (corner == 0)
        {
            return TopLeft;
        }

        if (corner == 1)
        {
            return TopRight;
        }

        if (corner == 2)
        {
            return BottomRight;
        }

        return BottomLeft;
    }

    public void SetCorner(int corner, OpeningCorner value)
    {
        if (corner == 0)
        {
            TopLeft = value;
        }
        else if (corner == 1)
        {
            TopRight = value;
        }
        else if (corner == 2)
        {
            BottomRight = value;
        }
        else
        {
            BottomLeft = value;
        }
    }
}
