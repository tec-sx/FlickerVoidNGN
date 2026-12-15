using System;
using System.Collections.Generic;
using Straylight.Framework.Interface.UI.Controls;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>
/// A page slider 800 by 400 at the top left over three pages (A, B and C, each a panel holding a button), sliding for 0.2 s unless
/// built without a slide, or over pages of text shown by a template.
/// </summary>
public sealed class PageSliderTestsBuilder : IDisposable
{
    private const string Xaml = "<Grid " + ControlView.Namespaces + ">"
        + "<ui:PageSlider x:Name=\"Slider\" Width=\"800\" Height=\"400\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\">"
        + "<ui:PageSlider.Slide><Storyboard><DoubleAnimation Storyboard.TargetProperty=\"Progress\" From=\"0\" To=\"1\" Duration=\"0:0:0.2\" />"
        + "</Storyboard></ui:PageSlider.Slide></ui:PageSlider></Grid>";

    private const string TextTemplate = "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
        + "<TextBlock Text=\"{Binding StringFormat=Page {0}}\" /></DataTemplate>";

    private readonly ControlView _view = new ControlView();
    private bool _slide = true;
    private bool _textPages;
    private bool _built;

    public PageSliderTestsBuilder()
    {
        A = Page("A");
        B = Page("B");
        C = Page("C");
    }

    public Noesis.StackPanel A { get; }

    public Noesis.StackPanel B { get; }

    public Noesis.StackPanel C { get; }

    public PageSlider Slider
    {
        get
        {
            Build();
            return _view.Find<PageSlider>("Slider");
        }
    }

    public PageSliderTestsBuilder WithoutSlide()
    {
        _slide = false;
        return this;
    }

    /// <summary>Pages of text in place of the panels (One, Two and Three), each shown by a template as "Page" and its text.</summary>
    public PageSliderTestsBuilder WithTextPages()
    {
        _textPages = true;
        return this;
    }

    public string TextOf(string page)
    {
        Noesis.FrameworkElement view = Slider.FindView(page)!;
        Noesis.TextBlock text = (Noesis.TextBlock)Noesis.VisualTreeHelper.GetChild(view, 0);
        return text.Text;
    }

    /// <summary>Shows a page and runs a frame of the length.</summary>
    public void Show(Noesis.StackPanel page, float seconds)
    {
        Slider.SelectedItem = page;
        Frame(seconds);
    }

    public void Show(Noesis.StackPanel page)
    {
        Show(page, 0);
    }

    public void Frame(float seconds)
    {
        Build();
        _view.Frame(seconds);
    }

    public void Frame()
    {
        Frame(1f / 60);
    }

    /// <summary>How far a page's view is moved across.</summary>
    public float OffsetOf(Noesis.StackPanel page)
    {
        Noesis.FrameworkElement view = Slider.FindView(page)!;
        Noesis.TranslateTransform? translate = view.RenderTransform as Noesis.TranslateTransform;
        if (translate is not null)
        {
            return translate.X;
        }

        return 0;
    }

    public bool IsShowing(Noesis.StackPanel page)
    {
        Noesis.FrameworkElement? view = Slider.FindView(page);
        return view is not null && view.Visibility == Noesis.Visibility.Visible;
    }

    public Noesis.Button ButtonOf(Noesis.StackPanel page)
    {
        return (Noesis.Button)page.Children[0];
    }

    public void Dispose()
    {
        _view.Dispose();
    }

    private static Noesis.StackPanel Page(string name)
    {
        Noesis.StackPanel page = new Noesis.StackPanel();
        page.Name = name;
        Noesis.Button button = new Noesis.Button();
        button.Content = name;
        button.Width = 120;
        button.Height = 40;
        page.Children.Add(button);
        return page;
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _view.Show(Xaml, new EmptyModel());
        PageSlider slider = _view.Find<PageSlider>("Slider");
        if (!_slide)
        {
            slider.Slide = null;
        }

        slider.ItemsSource = new List<object> { A, B, C };
        if (_textPages)
        {
            slider.ItemsSource = new List<object> { "One", "Two", "Three" };
            slider.ItemTemplate = (Noesis.DataTemplate)Noesis.GUI.ParseXaml(TextTemplate);
        }

        _view.Frame(0);
    }
}
