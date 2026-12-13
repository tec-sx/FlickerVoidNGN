using System.Numerics;

using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Solids;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>Makes the boxes and shaped solids greybox mesh names name (<see cref="GreyboxMesh"/>).</summary>
internal sealed class GreyboxMeshSource : IMeshSource
{
    public MadeMesh? Make(string mesh, IContentManager content)
    {
        if (GreyboxMesh.TryGetSolid(mesh, out SolidMesh? solid))
        {
            ModelData shaped = SolidModel.Create(solid);
            return new MadeMesh(shaped, null);
        }

        if (!GreyboxMesh.TryGetSize(mesh, out Vector3 size))
        {
            return null;
        }

        ModelData model = GreyboxMesh.Create(size);
        return new MadeMesh(model, null);
    }
}
