using System;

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

    public void Dispose()
    {
        _builder.Dispose();
    }
}
