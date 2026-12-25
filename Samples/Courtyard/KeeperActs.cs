using System;
using System.Numerics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Animation.Clips;
using Straylight.Framework.Animation.Skeletons;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The keepers' parts in the acts, keyed by hand: a few poses a clip, eased from one to the next. They bring the weight, the back and the
/// elbows; where the hands and the eyes go is the acts' reach and look lanes.
/// </summary>
internal static class KeeperActs
{
    public const string Give = "Clips/Give.slclip";
    public const string Take = "Clips/Take.slclip";
    public const string Lift = "Clips/Lift.slclip";
    public const string Lower = "Clips/Lower.slclip";

    // Not a joint: how far down the hips are, from 0 to 1.
    private const string Haunches = "haunches";

    /// <summary>One joint's turn from rest at a time, in degrees: nodding forward (x), to its left (y) and leaning to its right (z).</summary>
    private readonly struct Key
    {
        public readonly string Joint;
        public readonly float Time;
        public readonly Vector3 Degrees;

        public Key(string joint, float time, float x, float y, float z)
        {
            Joint = joint;
            Time = time;
            Degrees = new Vector3(x, y, z);
        }
    }

    public static void Add(Skeleton skeleton, MemoryFileSource files)
    {
        // Lifts it to the other, leans in after it, lets go and straightens.
        Key[] give = new Key[]
        {
            new Key("pelvis", 0, 0, 0, 0), new Key("pelvis", 1.1f, 2, 6, 0), new Key("pelvis", 1.6f, 2, 6, 0), new Key("pelvis", 2.6f, 0, 0, 0),
            new Key("spine", 0, 0, 0, 0), new Key("spine", 0.35f, -2, 0, 0), new Key("spine", 1.1f, 5, 6, 0), new Key("spine", 1.6f, 5, 6, 0), new Key("spine", 2.5f, 0, 0, 0),
            new Key("chest", 0, 0, 0, 0), new Key("chest", 1.1f, 2, 8, 0), new Key("chest", 1.6f, 2, 8, 0), new Key("chest", 2.5f, -2, 0, 0), new Key("chest", 3, 0, 0, 0),
            new Key("head", 0, 0, 0, 0), new Key("head", 1.1f, -8, 0, 0), new Key("head", 1.6f, -8, 0, 0), new Key("head", 2.5f, 0, 0, 0),
            new Key("upperarm_r", 0, 0, 0, 0), new Key("upperarm_r", 0.5f, -25, 0, 0), new Key("upperarm_r", 1.6f, -40, 0, 0), new Key("upperarm_r", 2.6f, 0, 0, 0),
            new Key("lowerarm_r", 0, 0, 0, 0), new Key("lowerarm_r", 0.5f, -70, 0, 0), new Key("lowerarm_r", 1.6f, -40, 0, 0), new Key("lowerarm_r", 2.6f, 0, 0, 0),
            new Key("upperarm_l", 0, 0, 0, 0), new Key("upperarm_l", 1.1f, 10, 0, 6), new Key("upperarm_l", 2.6f, 0, 0, 0),
            new Key("lowerarm_l", 0, 0, 0, 0), new Key("lowerarm_l", 1.1f, -14, 0, 0), new Key("lowerarm_l", 2.6f, 0, 0, 0),
        };
        Write(skeleton, files, Give, 3, give);

        // Reaches a moment later, takes it in to the chest, looks it over and lowers it.
        Key[] take = new Key[]
        {
            new Key("pelvis", 0, 0, 0, 0), new Key("pelvis", 1.3f, 2, 5, 0), new Key("pelvis", 2.1f, 0, 0, 0),
            new Key("spine", 0, 0, 0, 0), new Key("spine", 0.5f, 0, 0, 0), new Key("spine", 1.3f, 4, 5, 0), new Key("spine", 2, -2, 0, 0), new Key("spine", 3, 0, 0, 0),
            new Key("chest", 0, 0, 0, 0), new Key("chest", 0.5f, 0, 0, 0), new Key("chest", 1.3f, 2, 8, 0), new Key("chest", 2, 2, 0, 0), new Key("chest", 3, 0, 0, 0),
            new Key("head", 0, 0, 0, 0), new Key("head", 0.5f, 0, 0, 0), new Key("head", 1.3f, -12, 0, 0), new Key("head", 2.2f, -8, 0, 0), new Key("head", 3, 0, 0, 0),
            new Key("upperarm_r", 0, 0, 0, 0), new Key("upperarm_r", 0.6f, 0, 0, 0), new Key("upperarm_r", 1.3f, -35, 0, 0), new Key("upperarm_r", 2, -22, 0, 0), new Key("upperarm_r", 2.5f, -22, 0, 0), new Key("upperarm_r", 3.2f, 0, 0, 0),
            new Key("lowerarm_r", 0, 0, 0, 0), new Key("lowerarm_r", 0.6f, -10, 0, 0), new Key("lowerarm_r", 1.3f, -50, 0, 0), new Key("lowerarm_r", 2, -98, 0, 0), new Key("lowerarm_r", 2.5f, -98, 0, 0), new Key("lowerarm_r", 3.2f, 0, 0, 0),
            new Key("upperarm_l", 0, 0, 0, 0), new Key("upperarm_l", 1.3f, 8, 0, 5), new Key("upperarm_l", 2.4f, 0, 0, 0),
            new Key("lowerarm_l", 0, 0, 0, 0), new Key("lowerarm_l", 1.3f, -12, 0, 0), new Key("lowerarm_l", 2.4f, 0, 0, 0),
        };
        Write(skeleton, files, Take, 3.2f, take);

        // Down on the haunches with the back held straight, and up again from the knees; putting down is the same the other way round.
        Key[] lift = new Key[]
        {
            new Key(Haunches, 0, 0, 0, 0), new Key(Haunches, 0.9f, 1, 0, 0), new Key(Haunches, 1.25f, 1, 0, 0), new Key(Haunches, 2.3f, 0, 0, 0),
            new Key("spine", 0, 0, 0, 0), new Key("spine", 0.9f, 22, 0, 0), new Key("spine", 1.25f, 22, 0, 0), new Key("spine", 2.3f, 0, 0, 0),
            new Key("chest", 0, 0, 0, 0), new Key("chest", 0.9f, 9, 0, 0), new Key("chest", 1.25f, 9, 0, 0), new Key("chest", 2.3f, 0, 0, 0),
            new Key("head", 0, 0, 0, 0), new Key("head", 0.9f, -22, 0, 0), new Key("head", 1.25f, -22, 0, 0), new Key("head", 2.3f, 0, 0, 0),
        };
        Write(skeleton, files, Lift, 2.4f, lift);
        Key[] lower = new Key[]
        {
            new Key(Haunches, 0, 0, 0, 0), new Key(Haunches, 1, 1, 0, 0), new Key(Haunches, 1.3f, 1, 0, 0), new Key(Haunches, 2.2f, 0, 0, 0),
            new Key("spine", 0, 0, 0, 0), new Key("spine", 1, 22, 0, 0), new Key("spine", 1.3f, 22, 0, 0), new Key("spine", 2.2f, 0, 0, 0),
            new Key("chest", 0, 0, 0, 0), new Key("chest", 1, 9, 0, 0), new Key("chest", 1.3f, 9, 0, 0), new Key("chest", 2.2f, 0, 0, 0),
            new Key("head", 0, 0, 0, 0), new Key("head", 1, -22, 0, 0), new Key("head", 1.3f, -22, 0, 0), new Key("head", 2.2f, 0, 0, 0),
        };
        Write(skeleton, files, Lower, 2.4f, lower);
    }

    // The hips so far down over feet that stay flat where they are, 1 for all the way: the shins and the thighs fold, as long as they are.
    private static void Crouch(Skeleton skeleton, RawClip clip, int frame, float share)
    {
        const float deepest = 0.52f;
        int pose = frame * skeleton.JointCount;
        int pelvis = skeleton.Find("pelvis");
        Vector3 hips = clip.Rest[pelvis].Translation - new Vector3(0, deepest * share, 0);
        clip.Frames[pose + pelvis] = new JointTransform(clip.Rest[pelvis].Rotation, hips, clip.Rest[pelvis].Scale);
        Fold(skeleton, clip, pose, "l", deepest * share);
        Fold(skeleton, clip, pose, "r", deepest * share);
    }

    private static void Fold(Skeleton skeleton, RawClip clip, int pose, string side, float down)
    {
        int thigh = skeleton.Find("thigh_" + side);
        int calf = skeleton.Find("calf_" + side);
        int foot = skeleton.Find("foot_" + side);
        float upper = clip.Rest[calf].Translation.Length();
        float lower = clip.Rest[foot].Translation.Length();
        float reach = upper + lower - down;
        float atHip = MathF.Acos(Math.Clamp(((upper * upper) + (reach * reach) - (lower * lower)) / (2 * upper * reach), -1, 1));
        float atKnee = MathF.PI - MathF.Acos(Math.Clamp(((upper * upper) + (lower * lower) - (reach * reach)) / (2 * upper * lower), -1, 1));
        Bend(clip, pose, thigh, -atHip);
        Bend(clip, pose, calf, atKnee);
        Bend(clip, pose, foot, atHip - atKnee);
    }

    private static void Bend(RawClip clip, int pose, int joint, float angle)
    {
        JointTransform rest = clip.Rest[joint];
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
        clip.Frames[pose + joint] = new JointTransform(Quaternion.Normalize(rest.Rotation * turn), rest.Translation, rest.Scale);
    }

    private static void Write(Skeleton skeleton, MemoryFileSource files, string path, float seconds, Key[] keys)
    {
        RawClip clip = KeeperBody.MakeRest(skeleton, path, seconds);
        for (int next = 1; next < keys.Length; next++)
        {
            Key from = keys[next - 1];
            Key to = keys[next];
            if (from.Joint != to.Joint)
            {
                continue;
            }

            int joint = skeleton.Find(to.Joint);
            bool isLast = next + 1 == keys.Length || keys[next + 1].Joint != to.Joint;
            for (int frame = 0; frame < clip.FrameCount; frame++)
            {
                float time = frame / clip.FrameRate;
                if (time < from.Time || (time > to.Time && !isLast))
                {
                    continue;
                }

                float share = Math.Clamp((time - from.Time) / (to.Time - from.Time), 0, 1);
                float eased = share * share * (3 - 2 * share);
                Vector3 degrees = Vector3.Lerp(from.Degrees, to.Degrees, eased);
                if (to.Joint == Haunches)
                {
                    Crouch(skeleton, clip, frame, degrees.X);
                    continue;
                }

                JointTransform rest = clip.Rest[joint];
                Vector3 turn = degrees * (MathF.PI / 180);
                Quaternion rotation = Quaternion.CreateFromYawPitchRoll(turn.Y, turn.X, turn.Z);
                Quaternion turned = Quaternion.Normalize(rest.Rotation * rotation);
                clip.Frames[frame * skeleton.JointCount + joint] = new JointTransform(turned, rest.Translation, rest.Scale);
            }
        }

        ClipOptions options = new ClipOptions();
        options.Loop = false;
        options.RootMotion = RootMotionMode.None;
        KeeperBody.Write(files, path, clip, options);
    }
}
