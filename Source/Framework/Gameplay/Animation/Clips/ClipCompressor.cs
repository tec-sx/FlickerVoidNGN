using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// Compresses a clip after the method of the Animation Compression Library: tracks that never leave the rest pose are
/// folded away, still ones kept as one value, and the rest range-reduced over the clip and over segments of 16 frames, then
/// quantised at the fewest bits that keep each joint's points within the tolerance in the rig's space. Joints are settled
/// parents first, each measured through its parents as already compressed; a joint its parents keep from the tolerance even
/// at whole floats gets more bits on its parents.
/// </summary>
public static class ClipCompressor
{
    /// <summary>How far out from a joint its points are measured, at the least.</summary>
    public const float PointDistance = 0.03f;

    // Folding a track away may use this share of a joint's tolerance; the rest is left for quantisation.
    private const float FoldShare = 0.1f;

    public static Clip Compress(RawClip source, ClipOptions options)
    {
        RawClip raw = RawClipResampler.Resample(source, options.Compression.Rate);
        Work work = new Work(raw, options);
        work.ExtractRootMotion();
        work.Classify();
        work.MeasureRanges();
        List<SegmentWork> segments = new List<SegmentWork>();
        for (int start = 0; start < raw.FrameCount; start += Clip.SegmentFrames)
        {
            int count = Math.Min(Clip.SegmentFrames, raw.FrameCount - start);
            SegmentWork segment = work.CompressSegment(start, count);
            segments.Add(segment);
        }

        return work.Pack(segments);
    }

    /// <summary>A segment's chosen bit rates and ranges.</summary>
    private sealed class SegmentWork
    {
        public readonly int Start;

        public readonly int Count;

        public readonly int[] Levels;

        public readonly byte[] Ranges;

        public SegmentWork(int start, int count, int[] levels, byte[] ranges)
        {
            Start = start;
            Count = count;
            Levels = levels;
            Ranges = ranges;
        }
    }

    private sealed class Work
    {
        private readonly RawClip _raw;
        private readonly ClipOptions _options;
        private readonly int _joints;
        private readonly JointTransform[] _frames;
        private readonly float[] _reach;
        private readonly float[] _tolerances;
        private readonly TrackKind[] _kinds;
        private readonly float[] _constants;
        private readonly int[] _trackOf;
        private readonly List<ClipTrack> _tracks = new List<ClipTrack>();
        private readonly List<int> _raised = new List<int>();
        private readonly List<int> _chain = new List<int>();
        private float[] _minimum = Array.Empty<float>();
        private float[] _extent = Array.Empty<float>();
        private JointTransform[]? _rootFrames;

        public Work(RawClip raw, ClipOptions options)
        {
            _raw = raw;
            _options = options;
            _joints = raw.Joints.Length;
            _frames = (JointTransform[])raw.Frames.Clone();
            CompressionSettings compression = options.Compression;
            _reach = MeasureReach(raw.Parents, raw.Rest, compression.PointDistance);
            _tolerances = new float[_joints];
            for (int joint = 0; joint < _joints; joint++)
            {
                float tolerance = compression.GetTolerance(raw.Joints[joint]);
                if (compression.Rotation > 0)
                {
                    tolerance = MathF.Min(tolerance, compression.Rotation * _reach[joint]);
                }

                _tolerances[joint] = tolerance;
            }

            _kinds = new TrackKind[_joints * 3];
            _constants = new float[_joints * 10];
            _trackOf = new int[_joints * 3];
            Array.Fill(_trackOf, -1);
        }

        public void ExtractRootMotion()
        {
            if (_options.RootMotion == RootMotionMode.None || _joints == 0 || _raw.Parents[0] >= 0)
            {
                return;
            }

            if (!HasGroundRoot())
            {
                ExtractHipsTravel();
                return;
            }

            _rootFrames = new JointTransform[_raw.FrameCount];
            JointTransform rest = _raw.Rest[0];
            JointTransform fromRest = rest.Inverse();
            for (int frame = 0; frame < _raw.FrameCount; frame++)
            {
                JointTransform root = _frames[frame * _joints];
                _rootFrames[frame] = JointTransform.Combine(root, fromRest);
                _frames[frame * _joints] = rest;
            }
        }

        /// <summary>
        /// For a rig whose first joint is its hips, such as Mixamo's: the straight line the hips travel over the ground from the
        /// first frame to the last is the root's motion, and the hips keep the rest, their height, bob and sway, so the body is
        /// not left behind. A clip made in place has none.
        /// </summary>
        private void ExtractHipsTravel()
        {
            Vector3 first = _frames[0].Translation;
            Vector3 last = _frames[(_raw.FrameCount - 1) * _joints].Translation;
            Vector3 travel = new Vector3(last.X - first.X, 0, last.Z - first.Z);
            if (travel.Length() <= _tolerances[0])
            {
                return;
            }

            _rootFrames = new JointTransform[_raw.FrameCount];
            float lastFrame = MathF.Max(1, _raw.FrameCount - 1);
            for (int frame = 0; frame < _raw.FrameCount; frame++)
            {
                Vector3 travelled = travel * (frame / lastFrame);
                _rootFrames[frame] = new JointTransform(Quaternion.Identity, travelled, Vector3.One);
                JointTransform hips = _frames[frame * _joints];
                _frames[frame * _joints] = new JointTransform(hips.Rotation, hips.Translation - travelled, hips.Scale);
            }
        }

        public void Classify()
        {
            for (int joint = 0; joint < _joints; joint++)
            {
                JointTransform rest = _raw.Rest[joint];
                JointTransform first = _frames[joint];
                float fold = _tolerances[joint] * FoldShare;
                bool rotationRests = true;
                bool rotationStill = true;
                bool translationRests = true;
                bool translationStill = true;
                bool scaleRests = true;
                bool scaleStill = true;
                for (int frame = 0; frame < _raw.FrameCount; frame++)
                {
                    JointTransform value = _frames[(frame * _joints) + joint];
                    rotationRests &= Angle(value.Rotation, rest.Rotation) * _reach[joint] <= fold;
                    rotationStill &= Angle(value.Rotation, first.Rotation) * _reach[joint] <= fold;
                    translationRests &= Vector3.Distance(value.Translation, rest.Translation) <= fold;
                    translationStill &= Vector3.Distance(value.Translation, first.Translation) <= fold;
                    scaleRests &= LargestDifference(value.Scale, rest.Scale) * _reach[joint] <= fold;
                    scaleStill &= LargestDifference(value.Scale, first.Scale) * _reach[joint] <= fold;
                }

                CompressionSettings compression = _options.Compression;
                rotationRests &= compression.FoldRest;
                translationRests &= compression.FoldRest;
                scaleRests &= compression.FoldRest;
                rotationStill &= compression.KeepStill;
                translationStill &= compression.KeepStill;
                scaleStill &= compression.KeepStill;
                SetKind(joint, TrackPart.Rotation, rotationRests, rotationStill);
                SetKind(joint, TrackPart.Translation, translationRests, translationStill);
                SetKind(joint, TrackPart.Scale, scaleRests, scaleStill);
                JointTransform constant = new JointTransform(Quaternion.Normalize(first.Rotation), first.Translation, first.Scale);
                if (rotationRests)
                {
                    constant = new JointTransform(rest.Rotation, constant.Translation, constant.Scale);
                }

                if (translationRests)
                {
                    constant = new JointTransform(constant.Rotation, rest.Translation, constant.Scale);
                }

                if (scaleRests)
                {
                    constant = new JointTransform(constant.Rotation, constant.Translation, rest.Scale);
                }

                WriteConstant(joint, constant);
            }
        }

        public void MeasureRanges()
        {
            _minimum = new float[_tracks.Count * 3];
            _extent = new float[_tracks.Count * 3];
            for (int track = 0; track < _tracks.Count; track++)
            {
                for (int component = 0; component < 3; component++)
                {
                    float lowest = float.MaxValue;
                    float highest = float.MinValue;
                    for (int frame = 0; frame < _raw.FrameCount; frame++)
                    {
                        float value = GetValue(track, frame, component);
                        lowest = MathF.Min(lowest, value);
                        highest = MathF.Max(highest, value);
                    }

                    _minimum[(track * 3) + component] = lowest;
                    _extent[(track * 3) + component] = highest - lowest;
                }
            }
        }

        public SegmentWork CompressSegment(int start, int count)
        {
            int[] levels = new int[_tracks.Count];
            byte[] ranges = new byte[_tracks.Count * 6];
            for (int track = 0; track < _tracks.Count; track++)
            {
                for (int component = 0; component < 3; component++)
                {
                    float lowest = float.MaxValue;
                    float highest = float.MinValue;
                    for (int frame = start; frame < start + count; frame++)
                    {
                        float value = GetValue(track, frame, component);
                        lowest = MathF.Min(lowest, value);
                        highest = MathF.Max(highest, value);
                    }

                    int range = (track * 3) + component;
                    byte minimum;
                    byte extent;
                    ClipQuantization.RangeInClip(lowest, highest, _minimum[range], _extent[range], out minimum, out extent);
                    ranges[range * 2] = minimum;
                    ranges[(range * 2) + 1] = extent;
                }
            }

            SegmentWork segment = new SegmentWork(start, count, levels, ranges);
            JointTransform[] exact = ModelFrames(start, count);
            JointTransform[] lossy = new JointTransform[count * _joints];
            int top = ClipQuantization.Rates.Length - 1;
            for (int joint = 0; joint < _joints; joint++)
            {
                List<int> own = OwnTracks(joint);
                while (true)
                {
                    // The ancestors give more bits, up to one read's worth, until the joint keeps within its tolerance at one
                    // read's worth itself; only where none can does the joint take more, then the ancestors past one read.
                    SetLevels(levels, own, ClipQuantization.OneReadLevel);
                    if (MeasureError(segment, joint, exact, lossy) <= _tolerances[joint])
                    {
                        break;
                    }

                    if (!RaiseAncestor(segment, joint, ClipQuantization.OneReadLevel, exact, lossy))
                    {
                        SetLevels(levels, own, top);
                        if (MeasureError(segment, joint, exact, lossy) <= _tolerances[joint])
                        {
                            break;
                        }

                        if (!RaiseAncestor(segment, joint, top, exact, lossy))
                        {
                            break;
                        }
                    }

                    // The ancestors changed, so every joint settled before this one is placed again.
                    PlaceAll(segment, joint, lossy);
                }

                SettleLevels(segment, joint, own, exact, lossy);
                Place(segment, joint, lossy);
            }

            return segment;
        }

        public Clip Pack(List<SegmentWork> segments)
        {
            BitWriter writer = new BitWriter();
            List<ClipSegment> packed = new List<ClipSegment>();
            foreach (SegmentWork segment in segments)
            {
                byte[] bits = new byte[_tracks.Count];
                int[] offsets = new int[_tracks.Count];
                int frameBits = 0;
                for (int track = 0; track < _tracks.Count; track++)
                {
                    bits[track] = ClipQuantization.Rates[segment.Levels[track]];
                    offsets[track] = frameBits;
                    frameBits += bits[track] * 3;
                }

                long dataOffset = writer.Position;
                for (int frame = segment.Start; frame < segment.Start + segment.Count; frame++)
                {
                    for (int track = 0; track < _tracks.Count; track++)
                    {
                        for (int component = 0; component < 3; component++)
                        {
                            uint value = PackValue(segment, track, frame, component, bits[track]);
                            writer.Write(value, bits[track]);
                        }
                    }
                }

                ClipSegment entry = new ClipSegment()
                {
                    StartFrame = segment.Start,
                    FrameCount = segment.Count,
                    Bits = bits,
                    Ranges = segment.Ranges,
                    TrackOffsets = offsets,
                    FrameBits = frameBits,
                    DataOffset = dataOffset,
                };
                entry.Prepare(_minimum, _extent);
                packed.Add(entry);
            }

            int height = Skeleton.FindHeightJoint(_raw.Joints, _raw.Parents);
            JointTransform[] modelRest = ToModel(_raw.Rest, _raw.Parents);
            float speed;
            float turn;
            float slope;
            MeasureRootMotion(out speed, out turn, out slope);
            List<ClipEvent> events = new List<ClipEvent>(_raw.Events);
            events.AddRange(_options.Events);
            for (int index = 0; index < events.Count; index++)
            {
                float time = Math.Clamp(events[index].Time, 0, _raw.Duration);
                events[index] = new ClipEvent(events[index].Name, time);
            }

            events.Sort(CompareEvents);
            List<ClipWarp> warps = new List<ClipWarp>();
            foreach (ClipWarp warp in _options.Warps)
            {
                float from = Math.Clamp(warp.From, 0, _raw.Duration);
                float to = Math.Clamp(warp.To, from, _raw.Duration);
                warps.Add(new ClipWarp(warp.Joint, warp.Target, from, to, warp.Channels));
            }

            warps.Sort(CompareWarps);
            return new Clip
            {
                Name = _raw.Name,
                FrameRate = _raw.FrameRate,
                FrameCount = _raw.FrameCount,
                Loop = _options.Loop,
                RootMotion = _rootFrames is null ? RootMotionMode.None : _options.RootMotion,
                Joints = _raw.Joints,
                Parents = _raw.Parents,
                SourceRest = _raw.Rest,
                ReferenceHeight = _joints == 0 ? 0 : modelRest[height].Translation.Y,
                Kinds = _kinds,
                Constants = _constants,
                Tracks = _tracks.ToArray(),
                RangeMinimum = _minimum,
                RangeExtent = _extent,
                Segments = packed.ToArray(),
                Data = writer.ToArray(),
                RootFrames = _rootFrames,
                Speed = _options.Speed ?? speed,
                TurnRate = turn,
                Slope = slope,
                Events = events.ToArray(),
                Warps = warps.ToArray(),
                Curves = MakeCurves(),
                Tags = ToArray(_options.Tags),
            };
        }

        /// <summary>
        /// Whether the first joint is a root on the ground, such as the Mannequin's root between the feet, whose motion is the
        /// character's: no higher than a quarter of the hips. A rig whose first joint is the hips gives only its travel.
        /// </summary>
        private bool HasGroundRoot()
        {
            int height = Skeleton.FindHeightJoint(_raw.Joints, _raw.Parents);
            if (height == 0)
            {
                return false;
            }

            JointTransform[] modelRest = ToModel(_raw.Rest, _raw.Parents);
            float hips = MathF.Abs(modelRest[height].Translation.Y);
            float root = MathF.Abs(modelRest[0].Translation.Y);
            return root <= hips * 0.25f;
        }

        /// <summary>How far out each joint's points are measured: the point distance, or as far as its farthest child joint at rest.</summary>
        private static float[] MeasureReach(int[] parents, JointTransform[] rest, float pointDistance)
        {
            JointTransform[] model = ToModel(rest, parents);
            float[] reach = new float[parents.Length];
            Array.Fill(reach, pointDistance);
            for (int joint = 0; joint < parents.Length; joint++)
            {
                for (int ancestor = parents[joint]; ancestor >= 0; ancestor = parents[ancestor])
                {
                    float distance = Vector3.Distance(model[joint].Translation, model[ancestor].Translation);
                    reach[ancestor] = MathF.Max(reach[ancestor], distance + pointDistance);
                }
            }

            return reach;
        }

        private static JointTransform[] ToModel(ReadOnlySpan<JointTransform> local, int[] parents)
        {
            JointTransform[] model = new JointTransform[local.Length];
            for (int joint = 0; joint < local.Length; joint++)
            {
                int parent = parents[joint];
                model[joint] = parent < 0 ? local[joint] : JointTransform.Combine(model[parent], local[joint]);
            }

            return model;
        }

        /// <summary>
        /// The angle between two turns, from the sine of half of it (the length of the turn between them's axis part), which is
        /// exact near zero where the arc cosine of their dot product reads a thousandth of a radian for two equal turns.
        /// </summary>
        private static float Angle(Quaternion first, Quaternion second)
        {
            Quaternion between = Quaternion.Conjugate(first) * second;
            Vector3 axis = new Vector3(between.X, between.Y, between.Z);
            float sine = MathF.Min(1, axis.Length());
            return 2 * MathF.Asin(sine);
        }

        private static float LargestDifference(Vector3 first, Vector3 second)
        {
            Vector3 difference = Vector3.Abs(first - second);
            float across = MathF.Max(difference.X, difference.Y);
            return MathF.Max(across, difference.Z);
        }

        private static void SetLevels(int[] levels, List<int> tracks, int level)
        {
            foreach (int track in tracks)
            {
                levels[track] = level;
            }
        }

        private void SetKind(int joint, TrackPart part, bool rests, bool still)
        {
            TrackKind kind = TrackKind.Animated;
            if (rests)
            {
                kind = TrackKind.Rest;
            }
            else if (still)
            {
                kind = TrackKind.Constant;
            }

            int index = (joint * 3) + (int)part;
            _kinds[index] = kind;
            if (kind == TrackKind.Animated)
            {
                _trackOf[index] = _tracks.Count;
                ClipTrack track = new ClipTrack(joint, part);
                _tracks.Add(track);
            }
        }

        private void WriteConstant(int joint, JointTransform value)
        {
            Span<float> constant = _constants.AsSpan(joint * 10, 10);
            constant[0] = value.Rotation.X;
            constant[1] = value.Rotation.Y;
            constant[2] = value.Rotation.Z;
            constant[3] = value.Rotation.W;
            constant[4] = value.Translation.X;
            constant[5] = value.Translation.Y;
            constant[6] = value.Translation.Z;
            constant[7] = value.Scale.X;
            constant[8] = value.Scale.Y;
            constant[9] = value.Scale.Z;
        }

        /// <summary>An animated track's component at a frame, rotations turned to have a w of at least 0, as they are stored.</summary>
        private float GetValue(int track, int frame, int component)
        {
            ClipTrack entry = _tracks[track];
            JointTransform value = _frames[(frame * _joints) + entry.Joint];
            switch (entry.Part)
            {
                case TrackPart.Rotation:
                    Quaternion rotation = Quaternion.Normalize(value.Rotation);
                    if (rotation.W < 0)
                    {
                        rotation = -rotation;
                    }

                    switch (component)
                    {
                        case 0:
                            return rotation.X;
                        case 1:
                            return rotation.Y;
                        default:
                            return rotation.Z;
                    }
                case TrackPart.Translation:
                    return value.Translation[component];
                default:
                    return value.Scale[component];
            }
        }

        private uint PackValue(SegmentWork segment, int track, int frame, int component, int bits)
        {
            int range = (track * 3) + component;
            float value = GetValue(track, frame, component);
            float segmentMinimum = segment.Ranges[range * 2] / 255f;
            float segmentExtent = segment.Ranges[(range * 2) + 1] / 255f;
            return ClipQuantization.Pack(value, bits, _minimum[range], _extent[range], segmentMinimum, segmentExtent);
        }

        private float Unpacked(SegmentWork segment, int track, int frame, int component)
        {
            int bits = ClipQuantization.Rates[segment.Levels[track]];
            uint packed = PackValue(segment, track, frame, component, bits);
            int range = (track * 3) + component;
            float segmentMinimum = segment.Ranges[range * 2] / 255f;
            float segmentExtent = segment.Ranges[(range * 2) + 1] / 255f;
            return ClipQuantization.Unpack(packed, bits, _minimum[range], _extent[range], segmentMinimum, segmentExtent);
        }

        /// <summary>The joint at a frame as the sampler will unpack it with the segment's current bit rates.</summary>
        private JointTransform Reconstruct(SegmentWork segment, int joint, int frame)
        {
            ReadOnlySpan<float> constant = _constants.AsSpan(joint * 10, 10);
            Quaternion rotation = new Quaternion(constant[0], constant[1], constant[2], constant[3]);
            Vector3 translation = new Vector3(constant[4], constant[5], constant[6]);
            Vector3 scale = new Vector3(constant[7], constant[8], constant[9]);
            int rotationTrack = _trackOf[joint * 3];
            if (rotationTrack >= 0)
            {
                float x = Unpacked(segment, rotationTrack, frame, 0);
                float y = Unpacked(segment, rotationTrack, frame, 1);
                float z = Unpacked(segment, rotationTrack, frame, 2);
                rotation = ClipSampler.Rebuild(x, y, z);
            }

            int translationTrack = _trackOf[(joint * 3) + 1];
            if (translationTrack >= 0)
            {
                translation = UnpackedVector(segment, translationTrack, frame);
            }

            int scaleTrack = _trackOf[(joint * 3) + 2];
            if (scaleTrack >= 0)
            {
                scale = UnpackedVector(segment, scaleTrack, frame);
            }

            return new JointTransform(rotation, translation, scale);
        }

        private Vector3 UnpackedVector(SegmentWork segment, int track, int frame)
        {
            float x = Unpacked(segment, track, frame, 0);
            float y = Unpacked(segment, track, frame, 1);
            float z = Unpacked(segment, track, frame, 2);
            return new Vector3(x, y, z);
        }

        private JointTransform[] ModelFrames(int start, int count)
        {
            JointTransform[] model = new JointTransform[count * _joints];
            for (int frame = 0; frame < count; frame++)
            {
                ReadOnlySpan<JointTransform> local = _frames.AsSpan((start + frame) * _joints, _joints);
                JointTransform[] placed = ToModel(local, _raw.Parents);
                placed.CopyTo(model, frame * _joints);
            }

            return model;
        }

        private List<int> OwnTracks(int joint)
        {
            List<int> own = new List<int>();
            for (int part = 0; part < 3; part++)
            {
                int track = _trackOf[(joint * 3) + part];
                if (track >= 0)
                {
                    own.Add(track);
                }
            }

            return own;
        }

        /// <summary>The farthest any of the joint's points strays from the source over the segment, through its parents as compressed.</summary>
        private float MeasureError(SegmentWork segment, int joint, JointTransform[] exact, JointTransform[] lossy)
        {
            int parent = _raw.Parents[joint];
            float distance = _reach[joint];
            float worst = 0;
            for (int frame = 0; frame < segment.Count; frame++)
            {
                JointTransform local = Reconstruct(segment, joint, segment.Start + frame);
                JointTransform placed = parent < 0 ? local : JointTransform.Combine(lossy[(frame * _joints) + parent], local);
                JointTransform source = exact[(frame * _joints) + joint];
                float origin = PointError(placed, source, Vector3.Zero);
                Vector3 sidePoint = new Vector3(distance, 0, 0);
                Vector3 upPoint = new Vector3(0, distance, 0);
                Vector3 forwardPoint = new Vector3(0, 0, distance);
                float side = PointError(placed, source, sidePoint);
                float up = PointError(placed, source, upPoint);
                float forward = PointError(placed, source, forwardPoint);
                float near = MathF.Max(origin, side);
                float far = MathF.Max(up, forward);
                float frameWorst = MathF.Max(near, far);
                worst = MathF.Max(worst, frameWorst);
            }

            return worst;
        }

        private static float PointError(in JointTransform placed, in JointTransform source, Vector3 point)
        {
            Vector3 compressed = placed.TransformPoint(point);
            Vector3 exact = source.TransformPoint(point);
            return Vector3.Distance(compressed, exact);
        }

        /// <summary>Lowers each of the joint's tracks to the fewest bits that keep it within the tolerance.</summary>
        private void SettleLevels(SegmentWork segment, int joint, List<int> own, JointTransform[] exact, JointTransform[] lossy)
        {
            if (own.Count == 0)
            {
                return;
            }

            float tolerance = _tolerances[joint];
            int top = ClipQuantization.Rates.Length - 1;
            int shared = top;
            for (int level = 0; level <= top; level++)
            {
                SetLevels(segment.Levels, own, level);
                if (MeasureError(segment, joint, exact, lossy) <= tolerance)
                {
                    shared = level;
                    break;
                }
            }

            SetLevels(segment.Levels, own, shared);
            foreach (int track in own)
            {
                while (segment.Levels[track] > 0)
                {
                    segment.Levels[track]--;
                    if (MeasureError(segment, joint, exact, lossy) > tolerance)
                    {
                        segment.Levels[track]++;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Gives one of the joint's ancestors one level more on each of its tracks below <paramref name="limit"/>: of those that
        /// have one, the ancestor whose raise brings the joint's error lowest. False when none has a track below the limit.
        /// </summary>
        private bool RaiseAncestor(SegmentWork segment, int joint, int limit, JointTransform[] exact, JointTransform[] lossy)
        {
            int[] levels = segment.Levels;
            int chosen = -1;
            float lowest = float.MaxValue;
            for (int ancestor = _raw.Parents[joint]; ancestor >= 0; ancestor = _raw.Parents[ancestor])
            {
                List<int> own = OwnTracks(ancestor);
                _raised.Clear();
                foreach (int track in own)
                {
                    if (levels[track] < limit)
                    {
                        levels[track]++;
                        _raised.Add(track);
                    }
                }

                if (_raised.Count == 0)
                {
                    continue;
                }

                PlaceChain(segment, ancestor, joint, lossy);
                float error = MeasureError(segment, joint, exact, lossy);
                foreach (int track in _raised)
                {
                    levels[track]--;
                }

                PlaceChain(segment, ancestor, joint, lossy);
                if (error < lowest)
                {
                    lowest = error;
                    chosen = ancestor;
                }
            }

            if (chosen < 0)
            {
                return false;
            }

            List<int> tracks = OwnTracks(chosen);
            foreach (int track in tracks)
            {
                if (levels[track] < limit)
                {
                    levels[track]++;
                }
            }

            return true;
        }

        /// <summary>Places again the joints from <paramref name="ancestor"/> down to the parent of <paramref name="joint"/>, parents first.</summary>
        private void PlaceChain(SegmentWork segment, int ancestor, int joint, JointTransform[] lossy)
        {
            _chain.Clear();
            for (int above = _raw.Parents[joint]; above >= 0; above = _raw.Parents[above])
            {
                _chain.Add(above);
                if (above == ancestor)
                {
                    break;
                }
            }

            for (int index = _chain.Count - 1; index >= 0; index--)
            {
                Place(segment, _chain[index], lossy);
            }
        }

        private void Place(SegmentWork segment, int joint, JointTransform[] lossy)
        {
            int parent = _raw.Parents[joint];
            for (int frame = 0; frame < segment.Count; frame++)
            {
                JointTransform local = Reconstruct(segment, joint, segment.Start + frame);
                lossy[(frame * _joints) + joint] = parent < 0 ? local : JointTransform.Combine(lossy[(frame * _joints) + parent], local);
            }
        }

        private void PlaceAll(SegmentWork segment, int end, JointTransform[] lossy)
        {
            for (int joint = 0; joint < end; joint++)
            {
                Place(segment, joint, lossy);
            }
        }

        private void MeasureRootMotion(out float speed, out float turn, out float slope)
        {
            speed = 0;
            turn = 0;
            slope = 0;
            if (_rootFrames is null || _raw.FrameCount < 2 || _raw.Duration <= 0)
            {
                return;
            }

            JointTransform first = _rootFrames[0];
            JointTransform last = _rootFrames[_rootFrames.Length - 1];
            Vector3 moved = last.Translation - first.Translation;
            float flat = MathF.Sqrt((moved.X * moved.X) + (moved.Z * moved.Z));
            speed = flat / _raw.Duration;
            turn = MeasureTurn() / _raw.Duration;
            if (flat > 1e-4f)
            {
                slope = moved.Y / flat;
            }
        }

        private static int CompareEvents(ClipEvent first, ClipEvent second)
        {
            return first.Time.CompareTo(second.Time);
        }

        private static int CompareWarps(ClipWarp first, ClipWarp second)
        {
            return first.From.CompareTo(second.From);
        }

        /// <summary>How far the root turns about the up axis over the clip, frame by frame, so a turn past half a circle counts whole.</summary>
        private float MeasureTurn()
        {
            float turned = 0;
            float previous = Yaw(_rootFrames![0].Rotation);
            for (int frame = 1; frame < _rootFrames.Length; frame++)
            {
                float yaw = Yaw(_rootFrames[frame].Rotation);
                turned += MathF.IEEERemainder(yaw - previous, MathF.Tau);
                previous = yaw;
            }

            return turned;
        }

        /// <summary>The rotation's turn about the up axis, from where it points the forward axis, between -π and π.</summary>
        private static float Yaw(Quaternion rotation)
        {
            Vector3 forward = Vector3.Transform(Vector3.UnitZ, rotation);
            return MathF.Atan2(forward.X, forward.Z);
        }

        private ClipCurve[] MakeCurves()
        {
            List<ClipCurve> curves = new List<ClipCurve>();
            foreach (KeyValuePair<string, float[]> pair in _raw.Curves)
            {
                string name = pair.Key;
                float[] values = pair.Value;
                ClipCurve curve = new ClipCurve(name, values);
                curves.Add(curve);
            }

            foreach (KeyValuePair<string, IReadOnlyList<CurveKey>> pair in _options.Curves)
            {
                string name = pair.Key;
                IReadOnlyList<CurveKey> keys = pair.Value;
                float[] values = new float[_raw.FrameCount];
                for (int frame = 0; frame < values.Length; frame++)
                {
                    float time = frame / _raw.FrameRate;
                    values[frame] = Evaluate(keys, time);
                }

                ClipCurve curve = new ClipCurve(name, values);
                curves.Add(curve);
            }

            CompressionSettings compression = _options.Compression;
            if (compression.ReduceCurves)
            {
                for (int curve = 0; curve < curves.Count; curve++)
                {
                    curves[curve] = curves[curve].Reduce(compression.CurveTolerance);
                }
            }

            return curves.ToArray();
        }

        private static float Evaluate(IReadOnlyList<CurveKey> keys, float time)
        {
            if (keys.Count == 0)
            {
                return 0;
            }

            if (time <= keys[0].Time)
            {
                return keys[0].Value;
            }

            for (int key = 1; key < keys.Count; key++)
            {
                if (time <= keys[key].Time)
                {
                    CurveKey start = keys[key - 1];
                    CurveKey end = keys[key];
                    float span = end.Time - start.Time;
                    float amount = span > 0 ? (time - start.Time) / span : 1;
                    float shaped = Shape(start.Shape, amount);
                    return start.Value + ((end.Value - start.Value) * shaped);
                }
            }

            return keys[keys.Count - 1].Value;
        }

        /// <summary>How far along the way from a key to the next the value is, by the key's shape.</summary>
        private static float Shape(KeyShape shape, float amount)
        {
            switch (shape)
            {
                case KeyShape.Smooth:
                    return amount * amount * (3 - (2 * amount));
                case KeyShape.Step:
                    return amount >= 1 ? 1 : 0;
                default:
                    return amount;
            }
        }
    }

    private static string[] ToArray(IReadOnlyList<string> names)
    {
        string[] array = new string[names.Count];
        for (int i = 0; i < names.Count; i++)
        {
            array[i] = names[i];
        }

        return array;
    }
}
