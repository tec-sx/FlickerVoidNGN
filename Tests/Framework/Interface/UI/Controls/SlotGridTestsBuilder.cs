using System;
using System.Collections.Generic;
using Straylight.Framework.Interface.UI.Controls;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>A list of seven cells, each a named block, laid in a slot grid of three columns of 50 by 40 slots with 10 between them.</summary>
public sealed class SlotGridTestsBuilder : IDisposable
{
    private const string Xaml = "<StackPanel " + ControlView.Namespaces + " HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\">"
        + "<ItemsControl x:Name=\"Cells\" ItemsSource=\"{Binding Cells}\">"
        + "<ItemsControl.ItemsPanel><ItemsPanelTemplate><ui:SlotGrid x:Name=\"Grid\" Columns=\"3\" SlotWidth=\"50\" SlotHeight=\"40\" Spacing=\"10\" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>"
        + "<ItemsControl.ItemTemplate><DataTemplate><Border Background=\"White\" Tag=\"{Binding}\" /></DataTemplate></ItemsControl.ItemTemplate>"
        + "</ItemsControl></StackPanel>";

    private readonly ControlView _view = new ControlView();

    public SlotGridTestsBuilder()
    {
        _view.Show(Xaml, Model);
        _view.Frame();
    }

    public Grid Model { get; } = new Grid();

    public Noesis.ItemsControl Cells
    {
        get
        {
            return _view.Find<Noesis.ItemsControl>("Cells");
        }
    }

    /// <summary>The cell hit at the pixel, or null.</summary>
    public string? CellAt(float x, float y)
    {
        object? hit = _view.Game.UI.FindTopElement(new System.Numerics.Vector2(x, y));
        Noesis.FrameworkElement? element = hit as Noesis.FrameworkElement;
        if (element is null)
        {
            return null;
        }

        return element.Tag as string;
    }

    public void Dispose()
    {
        _view.Dispose();
    }

    public sealed class Grid
    {
        public List<string> Cells { get; } = new List<string> { "1", "2", "3", "4", "5", "6", "7" };
    }
}
