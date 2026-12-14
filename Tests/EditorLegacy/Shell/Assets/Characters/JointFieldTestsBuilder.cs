using Avalonia.Controls;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Tests.Assets.Characters;

/// <summary>
/// Shows a joint field in a headless window over an arm's skeleton: root, clavicle, upperarm, lowerarm and hand down one line, with
/// a twist beside the lowerarm under the upperarm.
/// </summary>
internal sealed class JointFieldTestsBuilder
{
    private readonly SkeletonFile _skeleton = new()
    {
        Joints =
        [
            new SkeletonFileJoint { Name = "root" },
            new SkeletonFileJoint { Name = "clavicle", Parent = "root" },
            new SkeletonFileJoint { Name = "upperarm", Parent = "clavicle" },
            new SkeletonFileJoint { Name = "twist", Parent = "upperarm" },
            new SkeletonFileJoint { Name = "lowerarm", Parent = "upperarm" },
            new SkeletonFileJoint { Name = "hand", Parent = "lowerarm" },
        ],
    };

    private Window? _window;

    public JointSelection Selection { get; set; }

    public IReadOnlyList<string>? Joints { get; set; }

    public JointField Field { get; private set; } = null!;

    /// <summary>Runs <paramref name="test"/> on the headless UI thread with the field shown.</summary>
    public async Task Run(Action test)
    {
        await HeadlessEditor.Session.Dispatch(
            () =>
            {
                Show();
                test();
                _window!.Close();
            },
            CancellationToken.None);
    }

    private void Show()
    {
        JointPickerViewModel picker = new(() => _skeleton);
        Field = new JointField { Selection = Selection, Joints = Joints, Picker = picker };
        _window = new Window { Width = 320, Height = 80, Content = Field };
        _window.Show();
        Dispatcher.UIThread.RunJobs();
    }
}
