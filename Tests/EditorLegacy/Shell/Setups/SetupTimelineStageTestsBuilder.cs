using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Core.Setups.Live;
using FlickerVoid.EditorLegacy.Core.Setups.Timelines;
using FlickerVoid.EditorLegacy.Setups;

namespace FlickerVoid.EditorLegacy.Tests.Setups;

/// <summary>
/// Shows the Timelines view's stage, 600 by 400, in a headless window: a fox's three joints, 0.6 m high, a metre before a door's box,
/// with the stand, the reach and a place marked, the door's sweep, a reach falling short and the Use event just passed.
/// </summary>
internal sealed class SetupTimelineStageTestsBuilder
{
    private Window? _window;

    public SetupTimelineStage Stage { get; private set; } = null!;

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

    /// <summary>Lets the window lay out and draw a frame.</summary>
    public static void Draw()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>A shot of the fox before the door, framed about the point given.</summary>
    public static TimelineShot CreateShot(Vector3 focus)
    {
        LivePose pose = new([new Vector3(0, 0, 0), new Vector3(0, 0.4f, 0), new Vector3(0.2f, 0.6f, 0.3f)], [-1, 0, 1]);
        ShotFigure fox = new("Fox", "Protagonist", pose, false, Vector3.UnitZ, ["root", "spine", "paw"]) { Height = 0.6f };
        Vector3[] corners = new Vector3[8];
        for (int corner = 0; corner < 8; corner++)
        {
            float x = (corner & 1) == 0 ? -0.5f : 0.5f;
            float y = (corner & 2) == 0 ? 0 : 2;
            float z = (corner & 4) == 0 ? 1 : 1.1f;
            corners[corner] = new Vector3(x, y, z);
        }

        ShotBox door = new("Door", "Cellar Door", corners);
        ShotMark[] marks =
        [
            new("Door · Reach", new Vector3(0.3f, 1, 1), ShotMarkKind.Reach, false) { Facing = -Vector3.UnitZ },
            new("Door · Stand", Vector3.Zero, ShotMarkKind.Stand, false) { Facing = Vector3.UnitZ },
            new("Door · Handle", new Vector3(0.35f, 1, 1), ShotMarkKind.Place, true),
        ];
        ShotArc sweep = new(new Vector3(-0.5f, 0, 1), 0.9f, Vector3.UnitX, -Vector3.UnitZ);
        return new TimelineShot([fox], [door], marks, [], focus, 1.5f) { Stands = 1, Short = 0.3f, Sweep = sweep, HasOtherSide = true, Used = true };
    }

    /// <summary>Presses, drags and releases the left button across the stage.</summary>
    public void Turn()
    {
        Point from = Stage.TranslatePoint(new Point(300, 200), _window!)!.Value;
        Point to = Stage.TranslatePoint(new Point(380, 220), _window!)!.Value;
        _window!.MouseDown(from, MouseButton.Left);
        _window!.MouseMove(to, RawInputModifiers.LeftMouseButton);
        _window!.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private void Show()
    {
        Stage = new SetupTimelineStage { Shot = CreateShot(new Vector3(0, 0.5f, 0.5f)) };
        _window = new Window { Width = 600, Height = 400, Content = Stage };
        _window.Show();
        Draw();
    }
}
