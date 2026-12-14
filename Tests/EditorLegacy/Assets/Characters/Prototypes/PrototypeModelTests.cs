using System.Numerics;

using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.Tools.Builder.Models;

using SharpGLTF.Schema2;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters.Prototypes;

public sealed class PrototypeModelTests
{
    [Fact]
    public void ImportsAsASkinnedModelWithItsTakes()
    {
        PrototypeBody body = new PrototypeTestsBuilder().Volant(legs: 4).Build();
        IReadOnlyList<PrototypeTake> takes = PrototypeGait.Make(body);

        byte[] glb = PrototypeModel.ToGlb(body, takes);
        ModelRoot model = ModelRoot.ParseGLB(glb);
        Rig rig = GltfImporter.ImportRig(model)!;

        rig.Names.Should().Equal(body.Names);
        rig.Takes.Select(static take => take.Name).Should().Equal(takes.Select(static take => take.Name));
        model.LogicalMeshes.Single().Name.Should().Be(PrototypeModel.MeshName);
        GltfImporter.Import(model).Should().NotBeNull();
    }

    [Fact]
    public void ItsMeshFacesOutward()
    {
        PrototypeBody body = new PrototypeTestsBuilder().Humanoid().Build();

        ModelRoot model = PrototypeModel.ToGltf(body, []);
        MeshPrimitive primitive = model.LogicalMeshes.Single().Primitives.Single();
        IList<Vector3> positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        IList<Vector3> normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
        int outward = 0;
        int triangles = 0;
        foreach ((int a, int b, int c) in primitive.GetTriangleIndices())
        {
            Vector3 face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            Vector3 normal = normals[a] + normals[b] + normals[c];
            if (face.LengthSquared() < 1e-14f)
            {
                continue;
            }

            triangles++;
            if (Vector3.Dot(face, normal) > 0)
            {
                outward++;
            }
        }

        outward.Should().Be(triangles);
    }
}
