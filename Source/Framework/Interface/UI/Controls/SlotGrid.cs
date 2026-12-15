using System;

namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Lays its children in slots of one size, row after row of <see cref="Columns"/>, with <see cref="Spacing"/> between them, such as
/// an inventory's cells: as a list's panel, a view model that keeps its cells and fills them in place moves nothing as items come
/// and go. Every child takes its slot, shown or not.
/// </summary>
public sealed class SlotGrid : Noesis.Panel
{
    public static readonly Noesis.DependencyProperty ColumnsProperty = Noesis.DependencyProperty.Register(
        nameof(Columns),
        typeof(int),
        typeof(SlotGrid),
        new Noesis.FrameworkPropertyMetadata(4, Noesis.FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly Noesis.DependencyProperty SlotWidthProperty = Noesis.DependencyProperty.Register(
        nameof(SlotWidth),
        typeof(float),
        typeof(SlotGrid),
        new Noesis.FrameworkPropertyMetadata(64f, Noesis.FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly Noesis.DependencyProperty SlotHeightProperty = Noesis.DependencyProperty.Register(
        nameof(SlotHeight),
        typeof(float),
        typeof(SlotGrid),
        new Noesis.FrameworkPropertyMetadata(64f, Noesis.FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly Noesis.DependencyProperty SpacingProperty = Noesis.DependencyProperty.Register(
        nameof(Spacing),
        typeof(float),
        typeof(SlotGrid),
        new Noesis.FrameworkPropertyMetadata(4f, Noesis.FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int Columns
    {
        get
        {
            return (int)GetValue(ColumnsProperty);
        }
        set
        {
            SetValue(ColumnsProperty, value);
        }
    }

    public float SlotWidth
    {
        get
        {
            return (float)GetValue(SlotWidthProperty);
        }
        set
        {
            SetValue(SlotWidthProperty, value);
        }
    }

    public float SlotHeight
    {
        get
        {
            return (float)GetValue(SlotHeightProperty);
        }
        set
        {
            SetValue(SlotHeightProperty, value);
        }
    }

    public float Spacing
    {
        get
        {
            return (float)GetValue(SpacingProperty);
        }
        set
        {
            SetValue(SpacingProperty, value);
        }
    }

    protected override Noesis.Size MeasureOverride(Noesis.Size availableSize)
    {
        Noesis.UIElementCollection children = Children;
        int count = children.Count;
        Noesis.Size slot = new Noesis.Size(SlotWidth, SlotHeight);
        for (int i = 0; i < count; i++)
        {
            children[i].Measure(slot);
        }

        int columns = Math.Max(Columns, 1);
        int rows = (count + columns - 1) / columns;
        float spacing = Spacing;
        float width = (columns * slot.Width) + ((columns - 1) * spacing);
        float height = 0;
        if (rows > 0)
        {
            height = (rows * slot.Height) + ((rows - 1) * spacing);
        }

        return new Noesis.Size(width, height);
    }

    protected override Noesis.Size ArrangeOverride(Noesis.Size finalSize)
    {
        Noesis.UIElementCollection children = Children;
        int count = children.Count;
        int columns = Math.Max(Columns, 1);
        float slotWidth = SlotWidth;
        float slotHeight = SlotHeight;
        float spacing = Spacing;
        for (int i = 0; i < count; i++)
        {
            int column = i % columns;
            int row = i / columns;
            float x = column * (slotWidth + spacing);
            float y = row * (slotHeight + spacing);
            children[i].Arrange(new Noesis.Rect(x, y, slotWidth, slotHeight));
        }

        return finalSize;
    }
}
