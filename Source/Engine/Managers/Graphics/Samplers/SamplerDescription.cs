namespace Straylight.Engine.Managers.Graphics.Samplers;

/// <summary>Filtering and addressing of a sampler.</summary>
public struct SamplerDescription
{
    public SamplerFilter Filter;
    public SamplerAddressMode AddressMode;

    /// <summary>Added to the mip level textures are sampled at; below 0 samples sharper levels, as frames drawn for an upscaler want.</summary>
    public float MipBias;

    /// <summary>
    /// The most texels blended along the view's slant (anisotropic filtering), so a surface seen at a slant stays sharp along the
    /// view; 1 or less filters plainly, and the GPU's own limit holds it (<see cref="Devices.GraphicsDevice.MaxAnisotropy"/>).
    /// </summary>
    public float Anisotropy;

    public SamplerDescription(SamplerFilter filter, SamplerAddressMode addressMode)
    {
        Filter = filter;
        AddressMode = addressMode;
    }
}
