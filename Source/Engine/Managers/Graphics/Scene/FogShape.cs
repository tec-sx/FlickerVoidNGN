namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>The shape of a fog volume's fog.</summary>
public enum FogShape : byte
{
    /// <summary>A box standing on its place.</summary>
    Box,

    /// <summary>A ball filling the same box, round in each of its three sizes.</summary>
    Ball,
}
