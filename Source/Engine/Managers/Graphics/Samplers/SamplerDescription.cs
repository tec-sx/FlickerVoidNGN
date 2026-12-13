namespace Straylight.Engine.Managers.Graphics.Samplers;

/// <summary>Filtering and addressing of a sampler.</summary>
public struct SamplerDescription
{
    public SamplerFilter Filter;
    public SamplerAddressMode AddressMode;

    /// <summary>Added to the mip level textures are sampled at; below 0 samples sharper levels, as frames drawn for an upscaler want.</summary>
    public float MipBias;

    public SamplerDescription(SamplerFilter filter, SamplerAddressMode addressMode)
    {
        Filter = filter;
        AddressMode = addressMode;
    }
}
