using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>
/// A joint's place in its parent: scaled first, then turned, then moved. Scale is exact when it is uniform; a non-uniform
/// scale under a turned child is approximated, as in most engines.
/// </summary>
public readonly struct JointTransform
{
    public readonly Quaternion Rotation;

    public readonly Vector3 Translation;

    public readonly Vector3 Scale;

    public JointTransform(Quaternion rotation, Vector3 translation, Vector3 scale)
    {
        Rotation = rotation;
        Translation = translation;
        Scale = scale;
    }

    public static readonly JointTransform Identity = new JointTransform(Quaternion.Identity, Vector3.Zero, Vector3.One);

    /// <summary>The child placed in the parent's space: <c>child.ToMatrix() * parent.ToMatrix()</c>.</summary>
    public static JointTransform Combine(in JointTransform parent, in JointTransform child)
    {
        Quaternion rotation = parent.Rotation * child.Rotation;
        Vector3 scaled = parent.Scale * child.Translation;
        Vector3 translation = Vector3.Transform(scaled, parent.Rotation) + parent.Translation;
        Vector3 scale = parent.Scale * child.Scale;
        return new JointTransform(rotation, translation, scale);
    }

    /// <summary>Reads a matrix made of a scale, a rotation and a translation; a matrix it can't split gives the translation alone.</summary>
    public static JointTransform FromMatrix(Matrix4x4 matrix)
    {
        Vector3 scale;
        Quaternion rotation;
        Vector3 translation;
        if (Matrix4x4.Decompose(matrix, out scale, out rotation, out translation))
        {
            Quaternion normalized = Quaternion.Normalize(rotation);
            return new JointTransform(normalized, translation, scale);
        }

        return new JointTransform(Identity.Rotation, matrix.Translation, Identity.Scale);
    }

    /// <summary>The transform that undoes this one.</summary>
    public JointTransform Inverse()
    {
        Quaternion rotation = Quaternion.Conjugate(Rotation);
        Vector3 flat = Vector3.Equals(Scale, Vector3.Zero);
        Vector3 divided = Vector3.One / Scale;
        Vector3 scale = Vector3.ConditionalSelect(flat, Vector3.Zero, divided);
        Vector3 scaled = scale * -Translation;
        Vector3 translation = Vector3.Transform(scaled, rotation);
        return new JointTransform(rotation, translation, scale);
    }

    /// <summary>Moves a point from the joint's space into its parent's.</summary>
    public Vector3 TransformPoint(Vector3 point)
    {
        Vector3 scaled = Scale * point;
        return Vector3.Transform(scaled, Rotation) + Translation;
    }

    public Matrix4x4 ToMatrix()
    {
        Matrix4x4 scale = Matrix4x4.CreateScale(Scale);
        Matrix4x4 rotation = Matrix4x4.CreateFromQuaternion(Rotation);
        Matrix4x4 translation = Matrix4x4.CreateTranslation(Translation);
        return scale * rotation * translation;
    }
}
