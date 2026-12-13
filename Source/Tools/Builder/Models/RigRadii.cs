using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Measures how far each joint of a rig reaches into its model's skin: the farthest vertex it weighs, from where it is bound, and
/// as far again as the vertex's morphs together can move it.
/// </summary>
internal static class RigRadii
{
    public static float[] Measure(Rig rig, ModelData model)
    {
        Vector3[] binds = new Vector3[rig.JointCount];
        for (int joint = 0; joint < binds.Length; joint++)
        {
            JointTransform bind = rig.InverseBinds[joint].Inverse();
            binds[joint] = bind.Translation;
        }

        float[] radii = new float[rig.JointCount];
        foreach (MeshPart part in model.Parts)
        {
            if (part.Skin is { } skin)
            {
                Reach(part, skin, binds, radii);
            }
        }

        return radii;
    }

    private static void Reach(MeshPart part, SkinData skin, Vector3[] binds, float[] radii)
    {
        for (int vertex = 0; vertex < part.Vertices.Length; vertex++)
        {
            Vector3 position = part.Vertices[vertex].Position;
            float moved = 0;
            if (part.Morphs is { } morphs)
            {
                foreach (MorphDelta delta in morphs.GetRun(vertex))
                {
                    moved += delta.Position.Length();
                }
            }

            for (int slot = 0; slot < skin.Influences; slot++)
            {
                int joint = skin.GetJoint(vertex, slot);
                float weight = skin.GetWeight(vertex, slot);
                if (weight <= 0 || joint < 0 || joint >= radii.Length)
                {
                    continue;
                }

                float distance = Vector3.Distance(position, binds[joint]) + moved;
                radii[joint] = MathF.Max(radii[joint], distance);
            }
        }
    }
}
