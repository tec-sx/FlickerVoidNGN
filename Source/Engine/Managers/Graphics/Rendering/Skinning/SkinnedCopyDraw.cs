using System.Numerics;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Rendering.Skinning;

/// <summary>
/// What one draw of a part's instanced skins draws this frame: the frame's skinned copies, where the part's start and how many it
/// has, the first <see cref="InView"/> of them those the camera sees, which shadows draw with the rest; and what the copies share:
/// the most joints a vertex blends, the outline's colour and the meshes' flags.
/// </summary>
internal struct SkinnedCopyDraw
{
    public GpuBuffer Copies;
    public int First;
    public int Count;
    public int InView;
    public int MaxWeights;
    public Vector4 Outline;
    public MeshFlags Flags;
}
