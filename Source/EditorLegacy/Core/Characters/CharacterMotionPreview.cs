using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

namespace FlickerVoid.EditorLegacy.Core.Characters;

/// <summary>
/// Plays the take the Character Tool holds through the character file as edited, so its jiggle chains swing as the take plays
/// (board 3): a setup of the full body through a jiggle node, the file given to the scene's animation in place of the one saved,
/// and the take held at the dock's time, moving on while the dock plays; a scrub is a cut, after which the chains hang again. A
/// character with no chain is left to its take.
/// </summary>
public sealed class CharacterMotionPreview(EditorScene scene) : IDisposable
{
    /// <summary>The path the preview's setup is played under; no file has it.</summary>
    public const string Setup = "Editor/CharacterMotion.fvanim";

    /// <summary>How far the take's time may be from the dock's before it is set to it: a frame and a half at 60 frames a second.</summary>
    private const float SameTime = 1.5f / 60;

    private AnimationLibrary? _library;
    private string _path = "";
    private CharacterFile? _given;

    /// <summary>
    /// Plays the model's take (its first for null) on the entity through the character file's chains, held at
    /// <paramref name="time"/> and moving on while <paramref name="playing"/>; false, with nothing played, for a file without chains.
    /// </summary>
    public bool Play(Entity entity, string path, CharacterFile file, string model, string? take, float time, bool playing)
    {
        World world = scene.Game.World;
        if (file.Jiggle.Count == 0 || scene.Game.Services.GetService<AnimationSystem>() is not { Library: { } library } animation)
        {
            Stop(entity);
            return false;
        }

        Give(library, path, file);
        Animator animator = new() { Character = path, Setup = Setup, MeasureMotion = false, Fade = 0, Speed = playing ? 1 : 0 };
        string plays = model;
        if (take is not null)
        {
            plays = $"{model}#{take}";
        }

        animator.Plays[Animator.FullBody] = plays;
        if (!world.Has<Animator>(entity))
        {
            world.Add(entity, animator);
        }
        else if (!IsSame(world.Get<Animator>(entity), animator))
        {
            world.Set(entity, animator);
        }

        // The take plays on with the dock, so it is set only when the dock's time is elsewhere: a scrub, a pause or the first frame.
        if (animation.FindInstance(entity) is { } instance && MathF.Abs(instance.GetTime(Animator.FullBody) - time) > SameTime)
        {
            instance.SetTime(Animator.FullBody, time);
        }

        return true;
    }

    /// <summary>Leaves the entity to its take again, and the scene's animation to the files saved.</summary>
    public void Stop(Entity entity)
    {
        World world = scene.Game.World;
        if (world.IsAlive(entity) && world.Has<Animator>(entity))
        {
            world.Remove<Animator>(entity);
        }

        GiveBack();
    }

    public void Dispose() => GiveBack();

    private static bool IsSame(in Animator held, in Animator wanted)
    {
        return held.Character == wanted.Character
            && held.Setup == wanted.Setup
            && held.Speed == wanted.Speed
            && held.Plays.GetValueOrDefault(Animator.FullBody) == wanted.Plays[Animator.FullBody];
    }

    private static PoseGraphFile MakeSetup()
    {
        PoseGraphFile file = new() { Scopes = [Animator.FullBody] };
        file.Nodes.Add(new ScopeNode { Id = "body", Scope = Animator.FullBody });
        file.Nodes.Add(new JiggleNode { Id = "jiggle" });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "body", To = "jiggle", Input = "Pose" });
        file.Links.Add(new GraphLink { From = "jiggle", To = "output", Input = "Pose" });
        return file;
    }

    /// <summary>Gives the scene's animation the file as edited, once for each edit, the characters made again with it.</summary>
    private void Give(AnimationLibrary library, string path, CharacterFile file)
    {
        if (!ReferenceEquals(library, _library))
        {
            library.UseSetup(Setup, MakeSetup());
            _given = null;
        }

        if (ReferenceEquals(file, _given) && path == _path)
        {
            return;
        }

        if (_library is { } previous && _path.Length > 0 && path != _path)
        {
            previous.UseCharacter(_path, null);
        }

        library.UseCharacter(path, file);
        _library = library;
        _path = path;
        _given = file;
    }

    private void GiveBack()
    {
        if (_library is { } library && _given is not null)
        {
            library.UseCharacter(_path, null);
        }

        _given = null;
    }
}
