using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Lists;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Tests.Inspector;
using Straylight.Editor.Inspector;

namespace Straylight.Editor.Tests.Inspector;

[Collection(GameCollection.Name)]
public sealed class InspectorViewTests : IDisposable
{
    private readonly InspectorViewTestsBuilder _builder = new InspectorViewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public async Task ProjectionChangesSwapTheActiveEditorAtNarrowWidth()
    {
        await HeadlessEditor.Session.Dispatch(CheckProjection, CancellationToken.None);
    }

    private void CheckProjection()
    {
        Window window = _builder.Show(ComponentViewModelTestsBuilder.Camera, "Camera", 240);
        try
        {
            ButtonGroup projection = window.FindDescendantOfType<ButtonGroup>()!;
            PanelRow perspective = FindRow(window, "Field of view");
            PanelRow height = FindRow(window, "Ortho height");
            perspective.IsEffectivelyVisible.Should().BeTrue();
            height.IsEffectivelyVisible.Should().BeFalse();
            projection.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            perspective.IsEffectivelyVisible.Should().BeFalse();
            height.IsEffectivelyVisible.Should().BeTrue();
            projection.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            DragNumberBox original = perspective.FindDescendantOfType<DragNumberBox>()!;
            original.Value.Should().Be(64);
        }
        finally
        {
            window.Close();
        }
    }

    private static PanelRow FindRow(Window window, string label)
    {
        foreach (Visual visual in window.GetVisualDescendants())
        {
            PanelRow? row = visual as PanelRow;
            if (row is not null && row.Label == label)
            {
                return row;
            }
        }

        throw new InvalidOperationException("Missing inspector row " + label);
    }

    [Fact]
    public async Task CornerValuesAlignByAxisAndStructuralEditsOpenArchitect()
    {
        await HeadlessEditor.Session.Dispatch(CheckCorners, CancellationToken.None);
    }

    private void CheckCorners()
    {
        Window window = _builder.Show(ComponentViewModelTestsBuilder.Hall, "Hall", 320);
        try
        {
            BuildingPlanView plan = window.FindDescendantOfType<BuildingPlanView>()!;
            List<double> x = new List<double>();
            List<double> z = new List<double>();
            foreach (Visual visual in plan.GetVisualDescendants())
            {
                RowList? list = visual as RowList;
                if (list is not null)
                {
                    list.AddText.Should().BeNullOrEmpty();
                }

                DragNumberBox? number = visual as DragNumberBox;
                if (number is null || !number.IsEffectivelyVisible)
                {
                    continue;
                }

                Point point = number.TranslatePoint(default, window)!.Value;
                if (number.Axis == "X")
                {
                    x.Add(point.X);
                }
                else if (number.Axis == "Z")
                {
                    z.Add(point.X);
                }
            }

            x.Should().HaveCount(4);
            z.Should().HaveCount(4);
            x[0].Should().BeLessThan(z[0]);
            for (int i = 1; i < x.Count; i++)
            {
                x[i].Should().Be(x[0]);
                z[i].Should().Be(z[0]);
            }

            MainWindowViewModel main = (MainWindowViewModel)window.DataContext!;
            foreach (Visual visual in window.GetVisualDescendants())
            {
                Button? button = visual as Button;
                if (button is not null && AutomationProperties.GetName(button) == "Edit in Architect")
                {
                    button.IsEffectivelyEnabled.Should().BeTrue();
                    RoutedEventArgs click = new RoutedEventArgs(Button.ClickEvent);
                    button.RaiseEvent(click);
                    break;
                }
            }

            main.Viewport.IsArchitect.Should().BeTrue();
            main.Viewport.Architect!.Storey.Corners[1].Id.Should().Be(22);
        }
        finally
        {
            window.Close();
        }
    }
}
