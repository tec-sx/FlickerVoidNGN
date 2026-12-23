using System.Numerics;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Inspector;

namespace Straylight.Editor.Tests.Inspector;

[Collection(GameCollection.Name)]
public sealed class ColorFieldViewTests
{
    private readonly UndoHistory _history = new UndoHistory();
    private Vector3 _color = new Vector3(0.2f);

    [Fact]
    public async Task AllThatIsTriedWhileThePickerIsOpenIsOneUndoStep()
    {
        await HeadlessEditor.Session.Dispatch(PickInOneVisit, CancellationToken.None);
    }

    [Fact]
    public async Task TheStepEndsThoughTheFieldIsTakenAwayWhileItsPickerIsOpen()
    {
        await HeadlessEditor.Session.Dispatch(TakeFieldAway, CancellationToken.None);
    }

    private void PickInOneVisit()
    {
        ColorFieldViewModel model = MakeModel();
        ColorFieldView field = new ColorFieldView { DataContext = model, IsExpanded = true };
        Window window = Show(field);
        try
        {
            DropDownButton button = field.GetVisualDescendants().OfType<DropDownButton>().First();
            button.Flyout!.ShowAt(button);
            for (int i = 1; i <= 10; i++)
            {
                model.Color = new Vector3(i / 10f, 0, 0);
            }

            button.Flyout.Hide();
            Dispatcher.UIThread.RunJobs();

            _color.X.Should().BeApproximately(1, 0.01f);
            _history.Undo().Should().BeTrue();
            _color.Should().Be(new Vector3(0.2f));
            _history.CanUndo.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    private void TakeFieldAway()
    {
        ColorFieldViewModel model = MakeModel();
        ColorFieldView field = new ColorFieldView { DataContext = model, IsExpanded = true };
        Window window = Show(field);
        try
        {
            DropDownButton button = field.GetVisualDescendants().OfType<DropDownButton>().First();
            FlyoutBase flyout = button.Flyout!;
            flyout.ShowAt(button);
            model.Color = new Vector3(1, 0, 0);
            window.Content = null;
            flyout.Hide();
            Dispatcher.UIThread.RunJobs();

            _history.Undo().Should().BeTrue("a step left open would hold all that comes after it");
        }
        finally
        {
            window.Close();
        }
    }

    private ColorFieldViewModel MakeModel()
    {
        return new ColorFieldViewModel(new LandscapeColor("Tint", () => _color, Set));
    }

    private Window Show(ColorFieldView field)
    {
        Window window = new Window { Width = 320, Height = 400, Content = field };
        UndoShortcuts.Attach(window, () => _history);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return window;
    }

    private void Set(Vector3 color)
    {
        _history.Record(new ColorStep(this, _color, color));
        _color = color;
    }

    private sealed class ColorStep(ColorFieldViewTests owner, Vector3 before, Vector3 after) : UndoStep("Colour")
    {
        public override void Undo() => owner._color = before;

        public override void Redo() => owner._color = after;
    }
}
