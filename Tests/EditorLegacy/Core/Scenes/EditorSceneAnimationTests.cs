using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Tests.Scenes;

public sealed class EditorSceneAnimationTests : IDisposable
{
    private readonly EditorSceneTestsBuilder _builder = new EditorSceneTestsBuilder().WithSlider();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PosesTheScenesCharactersAndMovesThemOnByTheSecondsGiven()
    {
        EditorScene scene = _builder.Scene;
        Entity slider = AddSlider(scene, "Slide");

        scene.Animate(0.5f);

        AnimationSystem animation = scene.Game.Services.GetService<AnimationSystem>()!;
        bool posed = animation.TryGetPose(slider, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose);
        posed.Should().BeTrue();
        int bone = skeleton!.Find("bone");
        Vector3 expected = new(0.5f, 1, 0);
        Vector3.Distance(pose[bone].Translation, expected).Should().BeLessThan(1e-2f);
    }

    [Fact]
    public void HoldsTheScenesCharactersWhereTheyAreForNoSeconds()
    {
        EditorScene scene = _builder.Scene;
        Entity slider = AddSlider(scene, "Slide");

        scene.Animate(0);
        scene.Animate(0);

        AnimationSystem animation = scene.Game.Services.GetService<AnimationSystem>()!;
        animation.TryGetPose(slider, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose);
        int bone = skeleton!.Find("bone");
        Vector3 expected = new(0, 1, 0);
        Vector3.Distance(pose[bone].Translation, expected).Should().BeLessThan(1e-3f);
    }

    private static Entity AddSlider(EditorScene scene, string take)
    {
        MeshRenderer renderer = new() { Mesh = EditorSceneTestsBuilder.Slider };
        MeshAnimator animator = new() { Animation = take };
        return scene.Game.World.Create(renderer, animator, new Transform());
    }
}
