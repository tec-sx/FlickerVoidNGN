using Arch.Core;
using Arch.System;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Extraction;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Engine.Runtime.Jobs;
using FlickerVoid.Engine.Runtime.Loop;

namespace FlickerVoid.Engine.Animation.Frames;

/// <summary>
/// Plays a world's animations once a frame and fills its <see cref="SkinPalette"/> with the skins of every drawn character, which
/// the renderers draw: it gathers the characters and reserves their room in the palette on the calling thread, then poses and
/// skins them on the worker threads. A paused game holds every pose, and a pose that did not change is copied, not posed again.
/// The results are the same on one thread and on many.
/// </summary>
public sealed class AnimationSystem : ISystem<GameTime>
{
    private const int Batch = 16;

    private static readonly QueryDescription MeshAnimators = new QueryDescription().WithAll<MeshRenderer, MeshAnimator>().WithNone<Hidden, Undrawn>();

    private readonly World _world;
    private readonly Func<IContentManager?> _content;
    private readonly Func<IJobs> _jobs;
    private readonly Dictionary<int, MeshCharacter> _characters = [];
    private readonly Dictionary<Rig, RigPlayback> _playbacks = [];
    private readonly List<MeshCharacter> _gathered = [];
    private readonly List<int> _gone = [];
    private readonly EvaluateJob _evaluate;
    private RigLibrary? _rigs;
    private int _frame;
    private bool _remade;

    /// <summary>
    /// A system over the world, filling <paramref name="palette"/>, which finds rigs through the content <paramref name="content"/>
    /// gives once it has one and runs its jobs on <paramref name="jobs"/>, asked for only when there is more than one batch of work.
    /// </summary>
    public AnimationSystem(World world, SkinPalette palette, Func<IContentManager?> content, Func<IJobs> jobs)
    {
        _world = world;
        Palette = palette;
        _content = content;
        _jobs = jobs;
        _evaluate = new EvaluateJob(_gathered, palette);
    }

    /// <summary>The skins of the frame last played, which the world's renderers draw.</summary>
    public SkinPalette Palette { get; }

    /// <summary>How many characters the last frame posed or held.</summary>
    public int CharacterCount => _gathered.Count;

    public void Initialize()
    {
    }

    public void BeforeUpdate(in GameTime t)
    {
    }

    /// <summary>Advances every animator by the frame's time, unless the game is paused, and poses the frame.</summary>
    public void Update(in GameTime t)
    {
        float seconds = 0;
        if (!t.Paused)
        {
            seconds = (float)t.Elapsed.TotalSeconds;
        }

        Play(seconds);
    }

    public void AfterUpdate(in GameTime t)
    {
    }

    public void Dispose()
    {
        _rigs?.Dispose();
    }

    /// <summary>Advances every animator by <paramref name="seconds"/> and fills the palette with the frame's skins.</summary>
    public void Play(float seconds)
    {
        _frame++;
        Palette.Begin();
        _gathered.Clear();
        Gather gather = new(this, seconds);
        _world.InlineEntityQuery<Gather, MeshRenderer, MeshAnimator>(in MeshAnimators, ref gather);
        Forget();
        int batches = (_gathered.Count + Batch - 1) / Batch;
        if (batches > 1)
        {
            IJobs jobs = _jobs();
            jobs.For(_evaluate, _gathered.Count, Batch);
        }
        else
        {
            _evaluate.Execute(0, _gathered.Count);
        }
    }

    private void Add(Entity entity, ref MeshRenderer renderer, ref MeshAnimator animator, float seconds)
    {
        MeshCharacter? character = Find(entity.Id, renderer.Mesh);
        if (character is null)
        {
            return;
        }

        animator.Time = character.Play(animator.Animation, animator.Time, seconds * animator.Speed);
        bool scaled = character.Take?.Scaled ?? character.Playback.Binding.IsScaled;
        character.Room = Palette.Reserve(entity.Id, character.Playback.Rig.JointCount, scaled, character.Changed);
        character.Frame = _frame;
        _gathered.Add(character);
    }

    // The entity's character, made again when its mesh or the mesh's rig changed; null for a mesh without a rig.
    private MeshCharacter? Find(int entity, string mesh)
    {
        Rig? rig = FindRig(mesh);
        if (rig is null)
        {
            return null;
        }

        if (_characters.TryGetValue(entity, out MeshCharacter? character)
            && ContentManager.PathComparer.Equals(character.Mesh, mesh)
            && ReferenceEquals(character.Playback.Rig, rig))
        {
            return character;
        }

        if (!_playbacks.TryGetValue(rig, out RigPlayback? playback))
        {
            playback = new RigPlayback(rig);
            _playbacks.Add(rig, playback);
        }

        _remade |= character is not null;
        character = new MeshCharacter(mesh, playback);
        _characters[entity] = character;
        return character;
    }

    private Rig? FindRig(string mesh)
    {
        if (mesh.Length == 0)
        {
            return null;
        }

        if (_rigs is null)
        {
            IContentManager? content = _content();
            if (content is null)
            {
                return null;
            }

            _rigs = new RigLibrary(content);
        }

        return _rigs.Find(mesh);
    }

    // Characters not gathered this frame are forgotten, and with them, or when a character changed its rig, the playbacks of rigs
    // no character plays.
    private void Forget()
    {
        _gone.Clear();
        foreach ((int entity, MeshCharacter character) in _characters)
        {
            if (character.Frame != _frame)
            {
                _gone.Add(entity);
            }
        }

        foreach (int entity in _gone)
        {
            _characters.Remove(entity);
        }

        if (_gone.Count > 0 || _remade)
        {
            ForgetPlaybacks();
            _remade = false;
        }
    }

    private void ForgetPlaybacks()
    {
        HashSet<Rig> played = [];
        foreach (MeshCharacter character in _characters.Values)
        {
            played.Add(character.Playback.Rig);
        }

        List<Rig> unplayed = [.. _playbacks.Keys.Where(rig => !played.Contains(rig))];
        foreach (Rig rig in unplayed)
        {
            _playbacks.Remove(rig);
        }
    }

    /// <summary>Gathers the drawn meshes with an animator, advancing their time.</summary>
    private readonly struct Gather(AnimationSystem system, float seconds) : IForEachWithEntity<MeshRenderer, MeshAnimator>
    {
        public void Update(Entity entity, ref MeshRenderer renderer, ref MeshAnimator animator)
        {
            system.Add(entity, ref renderer, ref animator, seconds);
        }
    }

    /// <summary>Poses the gathered characters into their rooms, a range at a time.</summary>
    private sealed class EvaluateJob(List<MeshCharacter> characters, SkinPalette palette) : IRangeJob
    {
        public void Execute(int start, int end)
        {
            for (int index = start; index < end; index++)
            {
                characters[index].Evaluate(palette);
            }
        }
    }
}
