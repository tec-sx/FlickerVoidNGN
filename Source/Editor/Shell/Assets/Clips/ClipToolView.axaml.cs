using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Assets.Clips;

/// <summary>Shows a <see cref="ClipToolViewModel"/>'s Clip tab; its joint lists offer the character's joints.</summary>
public sealed partial class ClipToolView : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<string>> JointsProperty =
        AvaloniaProperty.Register<ClipToolView, IReadOnlyList<string>>(nameof(Joints), []);

    private readonly Button _addTag;
    private readonly Button _addJointOverride;
    private readonly TextBox _curveName;

    public ClipToolView()
    {
        AvaloniaXamlLoader.Load(this);
        _addTag = this.GetControl<Button>("AddTag");
        _addJointOverride = this.GetControl<Button>("AddJointOverride");
        _curveName = this.GetControl<TextBox>("CurveName");
    }

    /// <summary>The joints the joint lists offer.</summary>
    public IReadOnlyList<string> Joints
    {
        get => GetValue(JointsProperty);
        set => SetValue(JointsProperty, value);
    }

    private ClipToolViewModel? Tool => DataContext as ClipToolViewModel;

    private void HandleTagKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Tool is not { } clip || sender is not TextBox { Text: { } tag } box)
        {
            return;
        }

        clip.AddTag(tag.Trim());
        box.Text = "";
        _addTag.Flyout?.Hide();
        e.Handled = true;
    }

    private void HandleJointOverrideTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } clip || sender is not ListBox { SelectedItem: string joint })
        {
            return;
        }

        clip.AddJointOverride(joint);
        _addJointOverride.Flyout?.Hide();
    }

    private void HandleAddKeyClick(object? sender, RoutedEventArgs e)
    {
        if (Tool is not { } clip)
        {
            return;
        }

        float time = clip.KeyTime + 0.1f;
        clip.AddKey(time, clip.KeyValue);
    }

    private void HandleCurveNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            RenameCurve();
            e.Handled = true;
        }
    }

    private void HandleCurveNameLostFocus(object? sender, RoutedEventArgs e) => RenameCurve();

    private void RenameCurve()
    {
        if (Tool is { } clip && _curveName.Text is { } name && name != clip.SelectedCurve?.Name)
        {
            clip.RenameCurve(name);
        }
    }
}
