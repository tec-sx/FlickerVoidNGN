using System;
using System.Collections.Generic;

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>The Paint mode's side panel, shown in a window of its own for the tests to look at and press.</summary>
internal sealed class PaintToolsViewTestsBuilder : IDisposable
{
    private const double Width = 320;
    private const double Height = 900;

    private readonly ViewportViewModelPaintTestsBuilder _builder = new ViewportViewModelPaintTestsBuilder();
    private Window _window = null!;

    public ViewportViewModel Viewport { get; private set; } = null!;

    public PaintToolSettings Settings
    {
        get { return _builder.Settings; }
    }

    public DecalToolSettings Decals
    {
        get { return DecalTool.Settings; }
    }

    private DecalTool DecalTool
    {
        get { return (DecalTool)Viewport.Tools.Paint.Groups[1].Tools[0]; }
    }

    /// <summary>The view with the entities, one of them selected, and its panel in a window.</summary>
    public Window Show(string entities, string selected)
    {
        Viewport = _builder.Build(entities);
        Viewport.Selection.Select(_builder.Find(selected));
        _builder.Update();
        PaintToolsView view = new PaintToolsView();
        view.DataContext = Viewport.PaintTools;
        _window = new Window();
        _window.Width = Width;
        _window.Height = Height;
        _window.Content = view;
        _window.Show();
        _window.UpdateLayout();
        return _window;
    }

    public void TakeDecalTool()
    {
        Viewport.TakeTool(ViewportModeType.Paint, DecalTool);
    }

    /// <summary>The next frame of the view, with the panel laid out after it.</summary>
    public void Update()
    {
        _builder.Update();
        _window.UpdateLayout();
    }

    /// <summary>What is seen of a kind of control and says such a name, in the order it is laid out.</summary>
    public List<T> FindAll<T>(string? name)
        where T : Control
    {
        List<T> found = new List<T>();
        foreach (Visual visual in _window.GetVisualDescendants())
        {
            T? control = visual as T;
            if (control is not null && control.IsEffectivelyVisible && (name is null || AutomationProperties.GetName(control) == name))
            {
                found.Add(control);
            }
        }

        return found;
    }

    /// <summary>The words that are seen, in the order they are laid out.</summary>
    public List<string> ReadTexts(Visual parent)
    {
        List<string> texts = new List<string>();
        foreach (Visual visual in parent.GetVisualDescendants())
        {
            TextBlock? block = visual as TextBlock;
            if (block is not null && block.IsEffectivelyVisible && !string.IsNullOrEmpty(block.Text))
            {
                texts.Add(block.Text);
            }
        }

        return texts;
    }

    public Point GetPlace(Control control)
    {
        return control.TranslatePoint(new Point(0, 0), _window)!.Value;
    }

    public void Click(Control control)
    {
        Point middle = control.Bounds.WithX(0).WithY(0).Center;
        Point at = control.TranslatePoint(middle, _window)!.Value;
        _window.MouseDown(at, MouseButton.Left);
        _window.MouseUp(at, MouseButton.Left);
        _window.UpdateLayout();
    }

    public void Dispose()
    {
        _window.Close();
        _builder.Dispose();
    }
}
