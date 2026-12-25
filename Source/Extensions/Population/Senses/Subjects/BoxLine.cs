using System;
using System.Numerics;

namespace Straylight.Extensions.Senses.Subjects;

/// <summary>Where a line crosses a turned box.</summary>
internal static class BoxLine
{
    /// <summary>The share of the line that is inside the box, 0 when it passes beside it.</summary>
    public static float Share(Vector3 from, Vector3 to, Vector3 middle, Quaternion rotation, Vector3 halfSize)
    {
        Quaternion back = Quaternion.Conjugate(rotation);
        Vector3 start = Vector3.Transform(from - middle, back);
        Vector3 end = Vector3.Transform(to - middle, back);
        Vector3 along = end - start;
        float enters = 0;
        float leaves = 1;
        for (int axis = 0; axis < 3; axis++)
        {
            float half = halfSize[axis];
            if (MathF.Abs(along[axis]) < 1e-6f)
            {
                if (MathF.Abs(start[axis]) > half)
                {
                    return 0;
                }

                continue;
            }

            float first = (-half - start[axis]) / along[axis];
            float second = (half - start[axis]) / along[axis];
            float least = MathF.Min(first, second);
            float most = MathF.Max(first, second);
            enters = MathF.Max(enters, least);
            leaves = MathF.Min(leaves, most);
        }

        return MathF.Max(leaves - enters, 0);
    }
}
