using System;
using System.Threading;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests;

public sealed class MainWindowViewModelPaintTests : IDisposable
{
    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    [Fact]
    public void AddingADecalTakesItsToolForTheClickThatLaysIt()
    {
        MainWindowViewModel main = _builder.ViewModel;
        ViewportViewModel viewport = main.Viewport;
        int entities = viewport.Scene.Entities.Count;
        MenuChoice decal = main.AddChoices.Single(choice => choice.Name == "Decal");

        decal.Run();
        bool isPaint = viewport.IsPaint;
        object? tool = viewport.Paint.Tool;
        viewport.ChooseLandscape();
        main.AddChoices.Single(choice => choice.Name == "Decal").Run();

        decal.Group.Should().Be("Model");
        isPaint.Should().BeTrue();
        tool.Should().BeOfType<DecalTool>();
        main.ShowsTool.Should().BeTrue("its pictures are in the Tool tab");
        viewport.IsPaint.Should().BeTrue();
        viewport.Paint.Tool.Should().BeSameAs(tool);
        viewport.Scene.Entities.Should().HaveCount(entities, "it is there once it is laid");
    }

    [Fact]
    public async Task AToolInHandTakesTheKeysAsThePointerComesOverTheView()
    {
        await HeadlessEditor.Session.Dispatch(CheckKeys, CancellationToken.None);
    }

    private void CheckKeys()
    {
        MainWindowViewModel main = _builder.ViewModel;
        ViewportViewModel viewport = main.Viewport;
        MainWindow window = new MainWindow();
        window.Width = 1280;
        window.Height = 720;
        window.DataContext = main;
        window.Show();
        try
        {
            ViewportControl view = window.GetControl<ViewportControl>("Viewport");
            Button paint = window.GetVisualDescendants().OfType<Button>().Single(button => button.Command == viewport.ChoosePaintCommand);
            TextBox search = window.GetVisualDescendants().OfType<TextBox>().First(box => box.IsEffectivelyVisible);
            Point middle = view.TranslatePoint(new Point(view.Bounds.Width / 2, view.Bounds.Height / 2), window)!.Value;
            float size = viewport.Paint.Brush.Radius;

            paint.Focus();
            window.MouseMove(middle);
            bool withoutTool = paint.IsFocused;
            viewport.ChoosePaint();
            window.MouseMove(middle + new Point(1, 0));
            window.KeyPressQwerty(PhysicalKey.BracketRight, RawInputModifiers.None);
            float larger = viewport.Paint.Brush.Radius;
            search.Focus();
            window.MouseMove(middle);

            withoutTool.Should().BeTrue("with nothing in hand the keys stay where they are");
            larger.Should().BeGreaterThan(size, "the first press would paint already");
            search.IsFocused.Should().BeTrue("what is typed is typed on");
        }
        finally
        {
            window.Close();
        }
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
