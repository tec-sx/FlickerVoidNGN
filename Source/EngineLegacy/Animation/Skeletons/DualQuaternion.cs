using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Skeletons;

/// <summary>
/// A rotation and a translation as one pair of quaternions, which blend without the shrinking of blended matrices: the real
/// part turns, and the dual part is half the translation times the real part.
/// </summary>
public readonly record struct DualQuaternion(Quaternion Real, Quaternion Dual)
{
    public static DualQuaternion Identity { get; } = new(Quaternion.Identity, default);

    public static DualQuaternion Create(Quaternion rotation, Vector3 translation)
    {
        Quaternion moved = new(translation, 0);
        Quaternion dual = moved * rotation * 0.5f;
        return new DualQuaternion(rotation, dual);
    }

    /// <summary>Blends two transforms by weight, taking the second the short way round, then normalises.</summary>
    public static DualQuaternion Blend(in DualQuaternion first, float firstWeight, in DualQuaternion second, float secondWeight)
    {
        float weight = secondWeight;
        if (Quaternion.Dot(first.Real, second.Real) < 0)
        {
            weight = -weight;
        }

        Quaternion real = (first.Real * firstWeight) + (second.Real * weight);
        Quaternion dual = (first.Dual * firstWeight) + (second.Dual * weight);
        float inverseLength = 1 / real.Length();
        return new DualQuaternion(real * inverseLength, dual * inverseLength);
    }

    /// <summary>The translation, for a normalised dual quaternion.</summary>
    public Vector3 Translation
    {
        get
        {
            Quaternion conjugate = Quaternion.Conjugate(Real);
            Quaternion translation = Dual * conjugate * 2;
            return new Vector3(translation.X, translation.Y, translation.Z);
        }
    }

    public Vector3 Transform(Vector3 point)
    {
        Vector3 turned = Vector3.Transform(point, Real);
        return turned + Translation;
    }

    /// <summary>The rotation and translation as a matrix, as the linear skinning path reads them.</summary>
    public Matrix4x4 ToMatrix()
    {
        Matrix4x4 matrix = Matrix4x4.CreateFromQuaternion(Real);
        matrix.Translation = Translation;
        return matrix;
    }
}
