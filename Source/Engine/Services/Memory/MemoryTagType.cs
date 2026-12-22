namespace Straylight.Engine.Services.Memory;

/// <summary>Who holds a piece of native memory. A fixed list, so the counts are arrays and a tag costs one byte.</summary>
public enum MemoryTagType : byte
{
    Resources,
    Meshes,
    Textures,
    Sound,
    Other,
}
