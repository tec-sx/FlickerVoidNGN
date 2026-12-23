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
            new Key("spine", 0, 0, 0, 0), new Key("spine", 0.35f, -2, 0, 0), new Key("spine", 1.1f, 9, 6, 0), new Key("spine", 1.6f, 9, 6, 0), new Key("spine", 2.5f, 0, 0, 0),
            new Key("chest", 0, 0, 0, 0), new Key("chest", 1.1f, 4, 8, 0), new Key("chest", 1.6f, 4, 8, 0), new Key("chest", 2.5f, -2, 0, 0), new Key("chest", 3, 0, 0, 0),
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
            new Key("spine", 0, 0, 0, 0), new Key("spine", 0.5f, 0, 0, 0), new Key("spine", 1.3f, 8, 5, 0), new Key("spine", 2, -2, 0, 0), new Key("spine", 3, 0, 0, 0),
            new Key("chest", 0, 0, 0, 0), new Key("chest", 0.5f, 0, 0, 0), new Key("chest", 1.3f, 4, 8, 0), new Key("chest", 2, 2, 0, 0), new Key("chest", 3, 0, 0, 0),
            new Key("upperarm_r", 0, 0, 0, 0), new Key("upperarm_r", 0.6f, 0, 0, 0), new Key("upperarm_r", 1.3f, -35, 0, 0), new Key("upperarm_r", 2, -22, 0, 0), new Key("upperarm_r", 2.5f, -22, 0, 0), new Key("upperarm_r", 3.2f, 0, 0, 0),
            new Key("lowerarm_r", 0, 0, 0, 0), new Key("lowerarm_r", 0.6f, -10, 0, 0), new Key("lowerarm_r", 1.3f, -50, 0, 0), new Key("lowerarm_r", 2, -98, 0, 0), new Key("lowerarm_r", 2.5f, -98, 0, 0), new Key("lowerarm_r", 3.2f, 0, 0, 0),
            new Key("upperarm_l", 0, 0, 0, 0), new Key("upperarm_l", 1.3f, 8, 0, 5), new Key("upperarm_l", 2.4f, 0, 0, 0),
            new Key("lowerarm_l", 0, 0, 0, 0), new Key("lowerarm_l", 1.3f, -12, 0, 0), new Key("lowerarm_l", 2.4f, 0, 0, 0),
        };
        Write(skeleton, files, Take, 3.2f, take);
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
            JointTransform rest = clip.Rest[joint];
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
