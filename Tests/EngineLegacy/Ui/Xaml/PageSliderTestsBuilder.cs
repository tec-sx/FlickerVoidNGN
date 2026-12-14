using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Builds a page slider 800 by 400 at the top left of a view without a GPU, over three pages (A, B and C, each a panel holding a
/// button), sliding for 0.2 s unless built without a slide.
/// </summary>
internal sealed class PageSliderTestsBuilder : IDisposable
{
    private const string Xaml = """
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
              xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
              xmlns:ui="clr-namespace:FlickerVoid.EngineLegacy.Ui.Xaml;assembly=FlickerVoid.EngineLegacy.Ui">
          <ui:PageSlider x:Name="Slider" Width="800" Height="400" HorizontalAlignment="Left" VerticalAlignment="Top">
            <ui:PageSlider.Slide>
              <Storyboard>
                <DoubleAnimation Storyboard.TargetProperty="Progress" From="0" To="1" Duration="0:0:0.2" />
              </Storyboard>
            </ui:PageSlider.Slide>
          </ui:PageSlider>
        </Grid>
        """;

    private const string TextTemplate = """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <TextBlock Text="{Binding StringFormat=Page {0}}" />
        </DataTemplate>
        """;

    private readonly InputState _input = new();
    private XamlView? _view;
    private bool _slide = true;
    private bool _textPages;

    public PageSliderTestsBuilder()
    {
        NoesisRuntime.Start(NullLogger.Instance);
        A = Page("A");
        B = Page("B");
        C = Page("C");
    }

    public Noesis.StackPanel A { get; }

    public Noesis.StackPanel B { get; }

    public Noesis.StackPanel C { get; }

    public PageSlider Slider => (PageSlider)(_view ?? Build()).Content.FindName("Slider");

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

    /// <summary>The text a page of text shows.</summary>
    public string TextOf(string page)
    {
        Noesis.FrameworkElement view = Slider.FindView(page)!;
        Noesis.TextBlock text = (Noesis.TextBlock)Noesis.VisualTreeHelper.GetChild(view, 0);
        return text.Text;
    }

    /// <summary>Shows a page and runs a frame of the given length.</summary>
    public void Show(Noesis.StackPanel page, float seconds = 0)
    {
        Slider.SelectedItem = page;
        Frame(seconds);
    }

    public void Frame(float seconds = 1f / 60)
    {
        XamlView view = _view ?? Build();
        view.Update(_input, seconds);
    }

    /// <summary>How far a page's view is moved across.</summary>
    public float OffsetOf(Noesis.StackPanel page)
    {
        Noesis.FrameworkElement view = Slider.FindView(page)!;
        if (view.RenderTransform is Noesis.TranslateTransform translate)
        {
            return translate.X;
        }

        return 0;
    }

    public bool IsShowing(Noesis.StackPanel page) => Slider.FindView(page)?.Visibility == Noesis.Visibility.Visible;

    public Noesis.Button ButtonOf(Noesis.StackPanel page) => (Noesis.Button)page.Children[0];

    public void Dispose() => _view?.Dispose();

    private static Noesis.StackPanel Page(string name)
    {
        Noesis.StackPanel page = new() { Name = name };
        page.Children.Add(new Noesis.Button { Content = name, Width = 120, Height = 40 });
        return page;
    }

    private XamlView Build()
    {
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(Xaml);
        PageSlider slider = (PageSlider)content.FindName("Slider");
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

        _view = new XamlView(content, 1280, 720);
        return _view;
    }
}
