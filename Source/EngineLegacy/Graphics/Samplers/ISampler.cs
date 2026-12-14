using FlickerVoid.EngineLegacy.Graphics.Resources;

namespace FlickerVoid.EngineLegacy.Graphics.Samplers;

/// <summary>A sampler shaders reach through its bindless index.</summary>
public interface ISampler : IGraphicsResource
{
    SamplerDescription Description { get; }
}

