using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EditorLegacy.Core.Tests.Scenes;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Core.Tests.Characters;

/// <summary>
/// Builds the Character Tool's motion preview over a level holding a Slider (<see cref="EditorSceneTestsBuilder.Slider"/>) made by
/// a character file not saved, whose Root chain jiggles on the Slider's root, loose and lightly damped.
/// </summary>
internal sealed class CharacterMotionPreviewTestsBuilder : IDisposable
{
    public const string Path = "Characters/Slider.fvcharacter";

    private const string Level = """{ "entities": [ { "name": "Slider", "components": { "transform": {}, "meshRenderer": { "mesh": "Slider.glb" } } } ] }""";

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder().WithSlider();

    public CharacterMotionPreviewTestsBuilder()
    {
        Entity = _scene.WithScene("Level.fvscene", Level).Open("Level.fvscene");
        Preview = new CharacterMotionPreview(_scene.Scene);
        File.Parts["Body"] = new CharacterPart { Kind = CharacterPartKind.Skin, Mesh = EditorSceneTestsBuilder.Slider };
        File.Jiggle["Root"] = new CharacterJiggle { Joints = ["root"], Stiffness = 2, Damping = 0.2f };
    }

    public Entity Entity { get; }

    public World World => _scene.Scene.Game.World;

    public CharacterMotionPreview Preview { get; }

    public CharacterFile File { get; } = new();

    public AnimationSystem Animation => _scene.Scene.Game.Services.GetService<AnimationSystem>()!;

    /// <summary>Plays the Slide take at the time through the preview, then lets a frame of a sixtieth of a second pass.</summary>
    public bool PlayFrame(float time, bool playing = true)
    {
        bool plays = Preview.Play(Entity, Path, File, EditorSceneTestsBuilder.Slider, "Slide", time, playing);
        Animation.Play(1 / 60f);
        return plays;
    }

    /// <summary>Where the Slider's bone is posed now, in the model's space.</summary>
    public Vector3 Bone()
    {
        Animation.TryGetPose(Entity, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose).Should().BeTrue();
        int bone = skeleton!.Find("bone");
        return pose[bone].Translation;
    }

    public void Dispose()
    {
        Preview.Dispose();
        _scene.Dispose();
    }
}
