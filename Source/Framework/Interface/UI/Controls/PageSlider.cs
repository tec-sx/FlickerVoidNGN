using System.Collections;
using System.Collections.Generic;

namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Shows one page of several and slides between them. When <see cref="SelectedItem"/> changes, the page arriving comes in from the
/// side its place in <see cref="ItemsSource"/> gives (from the right for a page further on) while the page leaving goes out the
/// other way, both moved by <see cref="Progress"/>, which the <see cref="Slide"/> storyboard animates from 0 to 1, so the theme sets
/// the slide's length and easing. Each page's view is made from <see cref="ItemTemplate"/>, or the data template for its type, the
/// first time it shows and kept, hidden, after. Only transforms move, and the slider clips its pages only while they slide.
/// </summary>
public sealed class PageSlider : Noesis.Grid
{
    public static readonly Noesis.DependencyProperty ItemsSourceProperty = Noesis.DependencyProperty.Register(
        nameof(ItemsSource),
        typeof(IEnumerable),
        typeof(PageSlider),
        new Noesis.PropertyMetadata(null));

    public static readonly Noesis.DependencyProperty ItemTemplateProperty = Noesis.DependencyProperty.Register(
        nameof(ItemTemplate),
        typeof(Noesis.DataTemplate),
        typeof(PageSlider),
        new Noesis.PropertyMetadata(null));

    public static readonly Noesis.DependencyProperty SelectedItemProperty = Noesis.DependencyProperty.Register(
        nameof(SelectedItem),
        typeof(object),
        typeof(PageSlider),
        new Noesis.PropertyMetadata(null, OnSelectedItemChanged));

    public static readonly Noesis.DependencyProperty SlideProperty = Noesis.DependencyProperty.Register(
        nameof(Slide),
        typeof(Noesis.Storyboard),
        typeof(PageSlider),
        new Noesis.PropertyMetadata(null));

    public static readonly Noesis.DependencyProperty ProgressProperty = Noesis.DependencyProperty.Register(
        nameof(Progress),
        typeof(float),
        typeof(PageSlider),
        new Noesis.PropertyMetadata(1f, OnProgressChanged));

    public static readonly Noesis.DependencyProperty FocusArrivingProperty = Noesis.DependencyProperty.Register(
        nameof(FocusArriving),
        typeof(bool),
        typeof(PageSlider),
        new Noesis.PropertyMetadata(false));

    private readonly Dictionary<object, Noesis.ContentPresenter> _views = new Dictionary<object, Noesis.ContentPresenter>();
    private Noesis.ContentPresenter? _arriving;
    private Noesis.ContentPresenter? _leaving;
    private float _direction = 1;

    /// <summary>The pages in order, which gives each slide its side.</summary>
    public IEnumerable? ItemsSource
    {
        get
        {
            return (IEnumerable?)GetValue(ItemsSourceProperty);
        }
        set
        {
            SetValue(ItemsSourceProperty, value);
        }
    }

    /// <summary>The template each page's view is made from; none takes the data template for the page's type.</summary>
    public Noesis.DataTemplate? ItemTemplate
    {
        get
        {
            return (Noesis.DataTemplate?)GetValue(ItemTemplateProperty);
        }
        set
        {
            SetValue(ItemTemplateProperty, value);
        }
    }

    /// <summary>The page shown; none hides them all at once.</summary>
    public object? SelectedItem
    {
        get
        {
            return GetValue(SelectedItemProperty);
        }
        set
        {
            SetValue(SelectedItemProperty, value);
        }
    }

    /// <summary>Animates <see cref="Progress"/> from 0 to 1 when the page changes; none changes it at once.</summary>
    public Noesis.Storyboard? Slide
    {
        get
        {
            return (Noesis.Storyboard?)GetValue(SlideProperty);
        }
        set
        {
            SetValue(SlideProperty, value);
        }
    }

    /// <summary>How far the slide has gone, from 0 (the arriving page beside the slider) to 1 (in place, and the leaving one gone).</summary>
    public float Progress
    {
        get
        {
            return (float)GetValue(ProgressProperty);
        }
        set
        {
            SetValue(ProgressProperty, value);
        }
    }

    /// <summary>Whether the first control of a page that arrives takes the keyboard focus, so keys go on inside it.</summary>
    public bool FocusArriving
    {
        get
        {
            return (bool)GetValue(FocusArrivingProperty);
        }
        set
        {
            SetValue(FocusArrivingProperty, value);
        }
    }

    /// <summary>Whether two pages are sliding now.</summary>
    public bool IsSliding
    {
        get
        {
            return _leaving is not null;
        }
    }

    /// <summary>The view kept for a page, made the first time it showed; null before that.</summary>
    public Noesis.FrameworkElement? FindView(object page)
    {
        Noesis.ContentPresenter? view;
        _views.TryGetValue(page, out view);
        return view;
    }

    private static void OnSelectedItemChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        PageSlider slider = (PageSlider)element;
        slider.Show(change.NewValue, change.OldValue);
    }

    private static void OnProgressChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        PageSlider slider = (PageSlider)element;
        slider.Place((float)change.NewValue);
    }

    private static void Move(Noesis.UIElement view, float x)
    {
        Noesis.TranslateTransform? translate = view.RenderTransform as Noesis.TranslateTransform;
        if (translate is not null)
        {
            translate.X = x;
            return;
        }

        Noesis.TranslateTransform made = new Noesis.TranslateTransform();
        made.X = x;
        view.RenderTransform = made;
    }

    private void Show(object? page, object? previous)
    {
        if (_leaving is not null)
        {
            Finish();
        }

        Noesis.ContentPresenter? from = null;
        if (previous is not null)
        {
            _views.TryGetValue(previous, out from);
        }

        Noesis.ContentPresenter? to = null;
        if (page is not null)
        {
            to = GetView(page);
            to.Visibility = Noesis.Visibility.Visible;
            Move(to, 0);
        }

        // A view in no layer, such as a closed menu's as the language changes, can neither be laid out nor hold the focus.
        if (FocusArriving && to is not null && View is not null)
        {
            to.UpdateLayout();
            Focusing.First(to);
        }

        Noesis.Storyboard? slide = Slide;
        if (from is null || to is null || from == to || slide is null || ActualWidth <= 0)
        {
            if (from is not null && from != to)
            {
                from.Visibility = Noesis.Visibility.Collapsed;
            }

            return;
        }

        _arriving = to;
        _leaving = from;
        _direction = SideOf(page!, previous!);
        ClipToBounds = true;

        // The last slide holds Progress at 1. Without it, Progress starts at 0, so reaching 1 is a change that ends the slide even
        // when one slow frame, such as one that builds a page, passes the whole slide at once.
        slide.Remove(this);
        Progress = 0;
        Place(0);
        slide.Begin(this, true);
    }

    private Noesis.ContentPresenter GetView(object page)
    {
        Noesis.ContentPresenter? view;
        if (_views.TryGetValue(page, out view))
        {
            return view;
        }

        view = new Noesis.ContentPresenter();
        view.Content = page;
        view.ContentTemplate = ItemTemplate;
        _views[page] = view;
        Children.Add(view);
        return view;
    }

    /// <summary>1 when the page arriving lies after the one leaving in the items (it comes in from the right), else -1.</summary>
    private float SideOf(object page, object previous)
    {
        int arriving = -1;
        int leaving = -1;
        int index = 0;
        IEnumerable? items = ItemsSource;
        if (items is not null)
        {
            foreach (object item in items)
            {
                if (Equals(item, page))
                {
                    arriving = index;
                }

                if (Equals(item, previous))
                {
                    leaving = index;
                }

                index++;
            }
        }

        if (arriving < leaving)
        {
            return -1;
        }

        return 1;
    }

    private void Place(float progress)
    {
        if (_arriving is null || _leaving is null)
        {
            return;
        }

        float width = ActualWidth;
        Move(_arriving, _direction * (1 - progress) * width);
        Move(_leaving, -_direction * progress * width);
        if (progress >= 1)
        {
            Finish();
        }
    }

    private void Finish()
    {
        if (_leaving is not null)
        {
            _leaving.Visibility = Noesis.Visibility.Collapsed;
            Move(_leaving, 0);
        }

        if (_arriving is not null)
        {
            Move(_arriving, 0);
        }

        _leaving = null;
        _arriving = null;
        ClipToBounds = false;
    }
}
