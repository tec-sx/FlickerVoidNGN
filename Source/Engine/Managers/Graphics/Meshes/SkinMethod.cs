namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>How a skinned part blends the transforms of the joints that move a vertex.</summary>
public enum SkinMethod : byte
{
    /// <summary>As dual quaternions, which keep volume at twisting joints such as wrists and shoulders.</summary>
    DualQuaternion,

    /// <summary>As matrices: cheaper, and closer to what most modelling tools preview.</summary>
    Linear,

    /// <summary>Per vertex, between the two, by the part's blend bytes.</summary>
    Mixed,
}
