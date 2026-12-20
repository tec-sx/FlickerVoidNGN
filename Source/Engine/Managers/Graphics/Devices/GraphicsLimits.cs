namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>Limits every supported GPU meets, so code that stays within them runs on all of them.</summary>
public static class GraphicsLimits
{
    /// <summary>Bytes of push constants a draw gets; the minimum Vulkan guarantees.</summary>
    public const int PushConstantSize = 128;

    /// <summary>The widest and tallest 2D texture; what every desktop GPU since 2012 draws, so no file may ask for more.</summary>
    public const int MaxTextureSize = 16384;

    /// <summary>Row pitch alignment of buffer-texture copies; Vulkan doesn't need it, but it keeps copies on the alignment drivers prefer.</summary>
    public const int TextureRowPitchAlignment = 256;

    /// <summary>Bindless slots for textures and buffers, which share one index range.</summary>
    public const int BindlessResourceCapacity = 65536;

    /// <summary>Bindless slots for samplers.</summary>
    public const int BindlessSamplerCapacity = 256;

    /// <summary>Bindless slots for top-level acceleration structures, on devices with ray queries.</summary>
    public const int BindlessAccelerationStructureCapacity = 256;

    /// <summary>GPU timers a command list records between Begin and End; those past it are dropped.</summary>
    public const int TimersPerCommandList = 128;
}

