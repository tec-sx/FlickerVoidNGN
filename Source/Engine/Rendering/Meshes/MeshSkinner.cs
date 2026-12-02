using System.Numerics;
using System.Runtime.InteropServices;

using FlickerVoid.Engine.Graphics.Buffers;
using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Pipelines;

namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// Poses the skinned parts of animated meshes on the GPU: it runs Shaders/Skinning.hlsl over the frame's joints
/// (<see cref="JointBuffers"/>) for every mesh the palette posed, into vertex buffers that belong to the entity, which every pass
/// then draws. Each entity has two sets, used in turn, so the pose of the frame before stays readable. A pose that did not change
/// since the frame before is neither skinned again nor swapped.
/// </summary>
internal sealed class MeshSkinner : IDisposable
{
    private const int GroupSize = 64;

    private readonly IGraphicsDevice _device;
    private readonly IPipeline _pipeline;
    private readonly List<SkinningWork> _work = [];
    private readonly Dictionary<int, PosedMesh> _posed = [];
    private readonly HashSet<int> _seen = [];
    private readonly List<int> _gone = [];

    public MeshSkinner(IGraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        ComputePipelineDescription description = new()
        {
            ComputeShader = shaders.Load("Skinning", "ComputeMain"),
            Name = "Skinning",
        };
        _pipeline = device.CreateComputePipeline(description);
    }

    /// <summary>Starts a frame: forgets the meshes queued last frame.</summary>
    public void Begin()
    {
        _work.Clear();
        _seen.Clear();
    }

    /// <summary>
    /// Returns the vertex buffers each part of the entity's model should be drawn from, now and in the frame before, queuing its
    /// skinned parts in the pose the palette holds for it unless they already hold that pose: the posed ones for skinned parts,
    /// its own for the rest. A mesh posed for the first time, or again after frames unseen, was in this pose before too. Returns
    /// null when the pose is missing or has fewer joints than the model's skins name, so the mesh draws in its bind pose.
    /// </summary>
    public PosedVertices? Pose(int entity, GpuModel model, SkinPalette palette, JointBuffers joints)
    {
        if (!palette.TryGet(entity, out SkinPose pose) || pose.JointCount < model.JointCount)
        {
            return null;
        }

        _seen.Add(entity);
        if (!_posed.TryGetValue(entity, out PosedMesh? posed) || !ReferenceEquals(posed.Model, model))
        {
            posed?.Dispose();
            IBuffer[] buffers = CreatePosedBuffers(model);
            IBuffer[] others = CreatePosedBuffers(model);
            posed = new PosedMesh(model, buffers, others);
            _posed[entity] = posed;
        }

        PosedVertices vertices = posed.Advance(palette.Frame, pose.Changed);
        if (vertices.Skinned)
        {
            SkinOffsets offsets = joints.Place(entity, pose);
            Queue(model, vertices.Current, offsets);
        }

        return vertices;
    }

    /// <summary>Poses every queued part from the frame's joints; releases the buffers of entities not seen this frame.</summary>
    public void Dispatch(ICommandList commands, IBuffer? joints, int maxWeights)
    {
        ReleaseUnseen();
        if (_work.Count == 0 || joints is null)
        {
            return;
        }

        commands.SetPipeline(_pipeline);
        foreach (SkinningWork work in _work)
        {
            GpuSkin skin = work.Part.Skin!;
            commands.Barrier(work.Output, ResourceState.ShaderWrite);
            SkinningConstants constants = new(
                work.Part.Vertices.BindlessIndex,
                skin.Buffer.BindlessIndex,
                joints.BindlessIndex,
                work.Offsets.Joints,
                work.Offsets.Scales,
                work.Output.BindlessIndex,
                (uint)work.Part.VertexCount,
                (uint)skin.Influences,
                (uint)maxWeights,
                (uint)skin.Method,
                skin.BlendsOffset);
            commands.PushConstants(constants);
            commands.Dispatch((work.Part.VertexCount + GroupSize - 1) / GroupSize);
            commands.Barrier(work.Output, ResourceState.ShaderRead);
        }
    }

    public void Dispose()
    {
        foreach (PosedMesh posed in _posed.Values)
        {
            posed.Dispose();
        }

        _posed.Clear();
        _pipeline.Dispose();
    }

    private void Queue(GpuModel model, IBuffer[] buffers, SkinOffsets offsets)
    {
        for (int index = 0; index < model.Parts.Count; index++)
        {
            GpuMeshPart part = model.Parts[index];
            if (part.Skin is not null)
            {
                _work.Add(new SkinningWork(part, buffers[index], offsets));
            }
        }
    }

    // Skinned parts get a buffer of their own to pose into; rigid parts keep their shared vertices.
    private IBuffer[] CreatePosedBuffers(GpuModel model)
    {
        IBuffer[] buffers = new IBuffer[model.Parts.Count];
        for (int index = 0; index < buffers.Length; index++)
        {
            GpuMeshPart part = model.Parts[index];
            if (part.Skin is null)
            {
                buffers[index] = part.Vertices;
                continue;
            }

            BufferDescription description = new(part.Vertices.Description.Size, BufferUsage.ShaderRead | BufferUsage.ShaderWrite | BufferUsage.AccelerationStructureInput) { Name = "Posed vertices" };
            buffers[index] = _device.CreateBuffer(description);
        }

        return buffers;
    }

    private void ReleaseUnseen()
    {
        _gone.Clear();
        foreach (int entity in _posed.Keys)
        {
            if (!_seen.Contains(entity))
            {
                _gone.Add(entity);
            }
        }

        foreach (int entity in _gone)
        {
            _posed[entity].Dispose();
            _posed.Remove(entity);
        }
    }

    /// <summary>A skinned part to pose this frame, the buffer it is posed into, and where its joints sit in the frame's joints.</summary>
    private readonly record struct SkinningWork(GpuMeshPart Part, IBuffer Output, SkinOffsets Offsets);

    /// <summary>An entity's two sets of posed buffers for its model: the one posed most lately and the one posed before it.</summary>
    private sealed class PosedMesh : IDisposable
    {
        private IBuffer[] _current;
        private IBuffer[] _previous;
        private PosedVertices _vertices;
        private int _frame;
        private bool _posed;

        public PosedMesh(GpuModel model, IBuffer[] current, IBuffer[] previous)
        {
            Model = model;
            _current = current;
            _previous = previous;
        }

        public GpuModel Model { get; }

        /// <summary>
        /// Moves to the palette's frame: a changed pose, or one after frames unseen, swaps the sets and is skinned into the
        /// current one; a pose unchanged since the frame just before stays where it is and was there before too; a second view
        /// of the same frame draws what the first did.
        /// </summary>
        public PosedVertices Advance(int frame, bool changed)
        {
            if (_posed && _frame == frame)
            {
                return _vertices with { Skinned = false };
            }

            bool followsOn = _posed && _frame == frame - 1;
            _frame = frame;
            if (!_posed)
            {
                _posed = true;
                _vertices = new PosedVertices(_current, _current, true);
            }
            else if (followsOn && !changed)
            {
                _vertices = new PosedVertices(_current, _current, false);
            }
            else
            {
                (_current, _previous) = (_previous, _current);
                IBuffer[] before = _previous;
                if (!followsOn)
                {
                    before = _current;
                }

                _vertices = new PosedVertices(_current, before, true);
            }

            return _vertices;
        }

        public void Dispose()
        {
            DisposeMade(_current);
            DisposeMade(_previous);
        }

        // Only the buffers the skinner made, not the model's own; the device releases them once the GPU is done with them.
        private void DisposeMade(IBuffer[] buffers)
        {
            for (int index = 0; index < buffers.Length; index++)
            {
                if (!ReferenceEquals(buffers[index], Model.Parts[index].Vertices))
                {
                    buffers[index].Dispose();
                }
            }
        }
    }
}
