using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;

using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Core.Viewports;

namespace FlickerVoid.Editor.Viewports;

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
        _chips.Tick += (_, _) => RefreshChips();
        AttachedToVisualTree += (_, _) => _chips.Start();
        DetachedFromVisualTree += (_, _) => _chips.Stop();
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
            labels = MusicAreaLabels.Collect(viewModel.Scene.Game.World, viewModel.Camera, (int)Bounds.Width, (int)Bounds.Height);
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

    /// <summary>The chip naming one music area and its layers.</summary>
    private sealed class AreaChip
    {
        private readonly TextBlock _name = new() { FontWeight = FontWeight.SemiBold, FontSize = 12 };
        private readonly TextBlock _layers = new() { FontSize = 11, Opacity = 0.7 };
        private MusicAreaLabel? _shown;

        public AreaChip()
        {
            StackPanel text = new() { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
            text.Children.Add(_name);
            text.Children.Add(_layers);
            Chip = new Border { Child = text };
            Chip.Classes.Add("areaChip");
        }

        public Border Chip { get; }

        public void Show(MusicAreaLabel label)
        {
            if (_shown == label)
            {
                return;
            }

            _shown = label;
            _name.Text = label.Name;
            _layers.Text = label.Layers;
            _layers.IsVisible = label.Layers.Length > 0;
            Canvas.SetLeft(Chip, label.X - 40);
            Canvas.SetTop(Chip, label.Y - 24);
        }
    }
}
