using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>The 1 m box the join tests work on (top face 2, +X side 0, the four sides 0, 1, 4 and 5) and the box cut across its top.</summary>
internal static class MeshJoinTestsBuilder
{
    public static SolidMesh Box()
    {
        return MeshTestsBuilder.Box();
    }

    public static HashSet<int> Set(params int[] faces)
    {
        return MeshDeleteTestsBuilder.Set(faces);
    }
}
