using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Scenes;
using SharpGLTF.Schema2;

namespace FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

/// <summary>
/// Writes a prototype body and its takes as a <c>.glb</c>: a joint node per joint at rest, one mesh of a rounded capsule around each
/// bone skinned to its joint, and an animation per take. The same file opens in Blender, so the body can be built upon there and
/// imported again.
/// </summary>
public static class PrototypeModel
{
    /// <summary>The name of the mesh, and of the part a character made from it names.</summary>
    public const string MeshName = "Body";

    private const int Sides = 12;

    private const int Rings = 4;

    public static byte[] ToGlb(PrototypeBody body, IReadOnlyList<PrototypeTake> takes)
    {
        ModelRoot model = ToGltf(body, takes);
        ArraySegment<byte> bytes = model.WriteGLB();
        return [.. bytes];
    }

    public static ModelRoot ToGltf(PrototypeBody body, IReadOnlyList<PrototypeTake> takes)
    {
        NodeBuilder[] joints = new NodeBuilder[body.JointCount];
        for (int joint = 0; joint < joints.Length; joint++)
        {
            string name = body.Names[joint];
            int parent = body.Parents[joint];
            NodeBuilder node;
            if (parent < 0)
            {
                node = new NodeBuilder(name);
            }
            else
            {
                node = joints[parent].CreateNode(name);
            }

            node.LocalTransform = new SharpGLTF.Transforms.AffineTransform(null, null, body.Rest[joint]);
            joints[joint] = node;
        }

        foreach (PrototypeTake take in takes)
        {
            AddTake(joints, take);
        }

        MaterialBuilder material = new("Prototype");
        Vector4 grey = new(0.72f, 0.7f, 0.66f, 1);
        material.WithBaseColor(grey);
        MeshBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> mesh = new(MeshName);
        PrimitiveBuilder<MaterialBuilder, VertexPositionNormal, VertexEmpty, VertexJoints4> primitive = mesh.UsePrimitive(material);
        for (int joint = 0; joint < body.JointCount; joint++)
        {
            float radius = body.Radii[joint];
            if (radius > 0)
            {
                (Vector3 start, Vector3 end) = FindBone(body, joint, radius);
                AddCapsule(primitive, start, end, radius, joint);
            }
        }

        if (body.Settings.Kind == PrototypeKind.Volant)
        {
            AddMembrane(body, primitive, "_l");
            AddMembrane(body, primitive, "_r");
        }

        SceneBuilder scene = new();
        scene.AddSkinnedMesh(mesh, Matrix4x4.Identity, joints);
        return scene.ToGltf2();
    }

    private static void AddTake(NodeBuilder[] joints, PrototypeTake take)
    {
        for (int frame = 0; frame < take.Frames.Count; frame++)
        {
            float time = frame / take.FrameRate;
            JointTransform[] pose = take.Frames[frame];
            for (int joint = 0; joint < joints.Length; joint++)
            {
                joints[joint].UseRotation(take.Name).SetPoint(time, pose[joint].Rotation);
                if (joints[joint].Parent is { Parent: null })
                {
                    // The hips: the only joint a take moves as well as turns.
                    joints[joint].UseTranslation(take.Name).SetPoint(time, pose[joint].Translation);
                }
            }
        }
    }

    // Where the flesh around a joint's bone runs: to its main child, or past a leaf along the way it points.
    private static (Vector3 Start, Vector3 End) FindBone(PrototypeBody body, int joint, float radius)
    {
        Vector3 start = body.GetModelRest(joint);
        int child = body.FindMainChild(joint);
        if (child >= 0)
        {
            return (start, body.GetModelRest(child));
        }

        string name = body.Names[joint];
        if (name == "head")
        {
            if (body.Settings.Kind == PrototypeKind.Humanoid)
            {
                return (start + new Vector3(0, radius * 0.6f, 0), start + new Vector3(0, radius * 1.6f, 0.15f * radius));
            }

            return (start, start + new Vector3(0, 0, radius * 2.2f));
        }

        int parent = body.Parents[joint];
        Vector3 parentRest = body.GetModelRest(parent);
        Vector3 along = Vector3.Normalize(start - parentRest);
        float length = radius * 1.5f;
        if (name.StartsWith("wing_tip", StringComparison.Ordinal))
        {
            length = body.Rest[joint].Length() * 0.8f;
        }

        return (start, start + (along * length));
    }

    // A wing's skin: from the leading edge along its bones back to a trailing edge behind the elbow and wrist and in to the body's side,
    // both faces, each corner moved by the joint it sits on, so the membrane stretches and folds with the wing.
    private static void AddMembrane(PrototypeBody body, PrimitiveBuilder<MaterialBuilder, VertexPositionNormal, VertexEmpty, VertexJoints4> primitive, string side)
    {
        int shoulder = body.Find("wing_01" + side);
        int elbow = body.Find("wing_02" + side);
        int wrist = body.Find("wing_03" + side);
        int tip = body.Find("wing_tip" + side);
        int hips = body.Find("spine_01");
        float halfSpan = body.Settings.WingSpan / 2;
        Vector3 shoulderPlace = body.GetModelRest(shoulder);
        Vector3 elbowPlace = body.GetModelRest(elbow);
        Vector3 wristPlace = body.GetModelRest(wrist);
        Vector3 hipsPlace = body.GetModelRest(hips) with { X = shoulderPlace.X };
        Vector3 elbowBack = elbowPlace - new Vector3(0, 0, 0.3f * halfSpan);
        Vector3 wristBack = wristPlace - new Vector3(0, 0, 0.18f * halfSpan);
        Vector3 tipPlace = body.GetModelRest(tip) + (Vector3.Normalize(body.Rest[tip]) * body.Rest[tip].Length() * 0.8f);
        (Vector3 Place, int Joint)[] leading = [(shoulderPlace, shoulder), (elbowPlace, elbow), (wristPlace, wrist), (tipPlace, tip)];
        (Vector3 Place, int Joint)[] trailing = [(hipsPlace, hips), (elbowBack, elbow), (wristBack, wrist), (tipPlace, tip)];
        for (int index = 0; index + 1 < leading.Length; index++)
        {
            AddTwoSided(primitive, leading[index], leading[index + 1], trailing[index + 1]);
            AddTwoSided(primitive, leading[index], trailing[index + 1], trailing[index]);
        }
    }

    private static void AddTwoSided(PrimitiveBuilder<MaterialBuilder, VertexPositionNormal, VertexEmpty, VertexJoints4> primitive, (Vector3 Place, int Joint) a, (Vector3 Place, int Joint) b, (Vector3 Place, int Joint) c)
    {
        Vector3 face = Vector3.Cross(b.Place - a.Place, c.Place - a.Place);
        if (face.LengthSquared() < 1e-12f)
        {
            return;
        }

        Vector3 normal = Vector3.Normalize(face);
        VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> frontA = Corner(a, normal);
        VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> frontB = Corner(b, normal);
        VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> frontC = Corner(c, normal);
        primitive.AddTriangle(frontA, frontB, frontC);
        VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> backA = Corner(a, -normal);
        VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> backB = Corner(b, -normal);
        VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> backC = Corner(c, -normal);
        primitive.AddTriangle(backA, backC, backB);
    }

    private static VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4> Corner((Vector3 Place, int Joint) corner, Vector3 normal)
    {
        VertexPositionNormal geometry = new(corner.Place, normal);
        VertexJoints4 skin = new(corner.Joint);
        return new VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4>(geometry, default, skin);
    }

    // A capsule from start to end: rings of a half sphere at each end joined by a cylinder, every vertex moved by the joint alone.
    private static void AddCapsule(PrimitiveBuilder<MaterialBuilder, VertexPositionNormal, VertexEmpty, VertexJoints4> primitive, Vector3 start, Vector3 end, float radius, int joint)
    {
        Vector3 axis = end - start;
        if (axis.LengthSquared() < 1e-8f)
        {
            axis = Vector3.UnitY * 1e-4f;
        }

        Vector3 along = Vector3.Normalize(axis);
        Vector3 helper = Vector3.UnitX;
        if (MathF.Abs(Vector3.Dot(helper, along)) > 0.9f)
        {
            helper = Vector3.UnitZ;
        }

        Vector3 across = Vector3.Cross(along, helper);
        Vector3 side = Vector3.Normalize(across);
        Vector3 up = Vector3.Cross(side, along);
        VertexJoints4 skin = new(joint);
        List<VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4>[]> rings = [];
        for (int ring = 0; ring <= (Rings * 2) + 1; ring++)
        {
            float latitude;
            Vector3 centre;
            if (ring <= Rings)
            {
                latitude = (-MathF.PI / 2) + (MathF.PI / 2 * ring / Rings);
                centre = start;
            }
            else
            {
                latitude = MathF.PI / 2 * (ring - Rings - 1) / Rings;
                centre = end;
            }

            VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4>[] vertices = new VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4>[Sides];
            for (int index = 0; index < Sides; index++)
            {
                float longitude = MathF.Tau * index / Sides;
                Vector3 round = (side * MathF.Cos(longitude)) + (up * MathF.Sin(longitude));
                Vector3 normal = (round * MathF.Cos(latitude)) + (along * MathF.Sin(latitude));
                normal = Vector3.Normalize(normal);
                Vector3 place = centre + (normal * radius);
                VertexPositionNormal geometry = new(place, normal);
                vertices[index] = new VertexBuilder<VertexPositionNormal, VertexEmpty, VertexJoints4>(geometry, default, skin);
            }

            rings.Add(vertices);
        }

        for (int ring = 0; ring + 1 < rings.Count; ring++)
        {
            for (int index = 0; index < Sides; index++)
            {
                int next = (index + 1) % Sides;
                primitive.AddQuadrangle(rings[ring][index], rings[ring + 1][index], rings[ring + 1][next], rings[ring][next]);
            }
        }
    }
}
