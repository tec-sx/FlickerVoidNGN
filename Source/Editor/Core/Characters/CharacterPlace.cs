using System.Numerics;

using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Characters;

/// <summary>Where the character stands, as a matrix: scaled first, then turned, then moved.</summary>
public static class CharacterPlace
{
    public static Matrix4x4 ToMatrix(in Transform place)
    {
        Matrix4x4 scale = Matrix4x4.CreateScale(place.Scale);
        Matrix4x4 rotation = Matrix4x4.CreateFromQuaternion(place.Rotation);
        Matrix4x4 translation = Matrix4x4.CreateTranslation(place.Position);
        return scale * rotation * translation;
    }
}
