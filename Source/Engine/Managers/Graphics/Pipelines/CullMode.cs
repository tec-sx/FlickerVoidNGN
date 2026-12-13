namespace Straylight.Engine.Managers.Graphics.Pipelines;

/// <summary>Which triangles are skipped; front faces wind clockwise on screen.</summary>
public enum CullMode : byte
{
    None,
    Front,
    Back,
}

