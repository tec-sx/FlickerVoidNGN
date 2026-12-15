namespace Straylight.Framework.Rules;

/// <summary>Compares two numbers as a <see cref="CompareType"/> says.</summary>
public static class Comparison
{
    public static bool Holds(CompareType compare, float have, float wanted)
    {
        switch (compare)
        {
            case CompareType.NotEqual:
                return have != wanted;
            case CompareType.Less:
                return have < wanted;
            case CompareType.LessOrEqual:
                return have <= wanted;
            case CompareType.Greater:
                return have > wanted;
            case CompareType.GreaterOrEqual:
                return have >= wanted;
            default:
                return have == wanted;
        }
    }
}
