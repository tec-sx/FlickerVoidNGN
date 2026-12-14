using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Viewports;
using FlickerVoid.EditorLegacy.Music;

namespace FlickerVoid.EditorLegacy.Viewports;

/// <summary>
/// The controls drawn over the viewport: Unreal-style tool and view icons in the top left, and Blender's navigation gizmo with its
/// pan and zoom handles in the top right, and the name chips of the scene's music areas.
/// </summary>
public sealed partial class ViewportOverlay : UserControl
{
    private readonly DispatcherTimer _chips = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly List<AreaChip> _areaChips = [];

    public ViewportOverlay()
    {
        AvaloniaXamlLoader.Load(this);
        Control bars = this.GetControl<Control>("TopBars");
        bars.SizeChanged += HandleTopBarsSized;
        _chips.Tick += (_, _) => RefreshChips();
        AttachedToVisualTree += (_, _) => _chips.Start();
        DetachedFromVisualTree += (_, _) => _chips.Stop();
    }

    /// <summary>Keeps the gizmo, the tool rail and the warnings under the top bars, however many rows they wrap onto.</summary>
    private void HandleTopBarsSized(object? sender, SizeChangedEventArgs e)
    {
        Control bars = (Control)sender!;
        double below = bars.Margin.Top + e.NewSize.Height + 8;
        Control gizmo = this.GetControl<Control>("Gizmo");
        Control rail = this.GetControl<Control>("Rail");
        Control toasts = this.GetControl<Control>("Toasts");
        gizmo.Margin = new Avalonia.Thickness(12, below, 12, 0);
        rail.Margin = new Avalonia.Thickness(12, below + 2, 0, 0);
        toasts.Margin = new Avalonia.Thickness(60, below + 4, 60, 0);
    }

    private void RefreshChips()
    {
        if (!IsEffectivelyVisible)
        {
            return;
        }

        Canvas? canvas = this.FindControl<Canvas>("AreaChips");
        if (canvas is null)
        {
            return;
        }

        IReadOnlyList<MusicAreaLabel> labels = [];
        // A creator draws its creation alone, so the level's music areas are not named over it.
        if (DataContext is ViewportViewModel { IsGameView: false, Creator: null } viewModel && Bounds.Width >= 1 && Bounds.Height >= 1)
        {
            labels = MusicAreaLabels.Collect(viewModel.Scene.Game.World, viewModel.Camera, (int)Bounds.Width, (int)Bounds.Height, viewModel.MusicTint);
        }

        // Chips are kept and only changed where their label did, as rebuilding them ten times a second fills the heap.
        while (_areaChips.Count > labels.Count)
        {
            AreaChip last = _areaChips[^1];
            _areaChips.RemoveAt(_areaChips.Count - 1);
            canvas.Children.Remove(last.Chip);
        }

        for (int index = 0; index < labels.Count; index++)
        {
            if (index == _areaChips.Count)
            {
                AreaChip made = new();
                _areaChips.Add(made);
                canvas.Children.Add(made.Chip);
            }

            _areaChips[index].Show(labels[index]);
        }
    }

    /// <summary>The chip naming one music area and the tags it asks for, each in the colour of what it brings in.</summary>
    private sealed class AreaChip
    {
        private readonly TextBlock _name = new() { FontWeight = FontWeight.SemiBold, FontSize = 12 };
        private readonly StackPanel _asks = new() { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
        private readonly TranslateTransform _move = new();
        private MusicAreaLabel? _shown;

        public AreaChip()
        {
            StackPanel text = new() { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
            text.Children.Add(_name);
            text.Children.Add(_asks);
            // Moved by a transform, so following the camera draws the chip again without laying the overlay out.
            Chip = new Border { Child = text, RenderTransform = _move };
            Chip.Classes.Add("areaChip");
        }

        public Border Chip { get; }

        public void Show(MusicAreaLabel label)
        {
            if (label.Shows(_shown))
            {
                return;
            }

            bool sameAsks = _shown is not null && _shown.Asks.SequenceEqual(label.Asks);
            _shown = label;
            _name.Text = label.Name;
            if (!sameAsks)
            {
                ShowAsks(label.Asks);
            }

            _move.X = label.X - 40;
            _move.Y = label.Y - 24;
        }

        /// <summary>A tag per ask, the part after its last dot, in its colour, or faint when nothing open brings it in.</summary>
        private void ShowAsks(IReadOnlyList<AreaAsk> asks)
        {
            _asks.Children.Clear();
            foreach (AreaAsk ask in asks)
            {
                int dot = ask.Tag.LastIndexOf('.');
                TextBlock tag = new() { Text = ask.Tag[(dot + 1)..], FontSize = 11, FontWeight = FontWeight.SemiBold };
                if (ask.ThemeKey is { } key)
                {
                    Color color = LayerTint.FindKey(key);
                    tag.Foreground = new SolidColorBrush(color);
                }
                else
                {
                    tag.Opacity = 0.7;
                }

                _asks.Children.Add(tag);
            }
        }
    }
}
