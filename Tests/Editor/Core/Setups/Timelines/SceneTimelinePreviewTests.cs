using System.Numerics;

using FlickerVoid.Editor.Core.Setups.Timelines;

namespace FlickerVoid.Editor.Core.Tests.Setups.Timelines;

public sealed class SceneTimelinePreviewTests : IDisposable
{
    private readonly SceneTimelinePreviewTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PosesThePlayerAsTheTimelineHasItAtTheTimeShown()
    {
        TimelineShot shot = _builder.Show(0.5f)!;

        ShotFigure slider = shot.Figures.Should().ContainSingle().Subject;
        Vector3 bone = BoneOf(slider);
        Vector3.Distance(bone, new Vector3(0.5f, 1, 0)).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void PosesThePlayerAgainWhenTheTimeGoesBack()
    {
        _builder.Show(0.8f);

        TimelineShot shot = _builder.Show(0.25f)!;

        Vector3 bone = BoneOf(shot.Figures[0]);
        Vector3.Distance(bone, new Vector3(0.25f, 1, 0)).Should().BeLessThan(0.05f);
    }

    private static Vector3 BoneOf(ShotFigure figure)
    {
        int index = figure.JointNames.ToList().IndexOf("bone");
        return figure.Pose.Joints[index];
    }
}
