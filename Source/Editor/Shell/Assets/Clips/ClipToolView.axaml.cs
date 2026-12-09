using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Editor.Controls.Lists;
using FlickerVoid.Editor.Core.Tags;
using FlickerVoid.Editor.Tags;

namespace FlickerVoid.Editor.Assets.Clips;

/// <summary>Shows a <see cref="ClipToolViewModel"/>'s Clip tab; its joint lists offer the character's joints.</summary>
public sealed partial class ClipToolView : UserControl
{
    public static readonly StyledProperty<JointPickerViewModel?> JointPickerProperty =
        AvaloniaProperty.Register<ClipToolView, JointPickerViewModel?>(nameof(JointPicker));

    private readonly RowList _jointOverrides;
    private readonly TextBox _curveName;
    private readonly Button _warpJoint;

    public ClipToolView()
    {
        AvaloniaXamlLoader.Load(this);
        _jointOverrides = this.GetControl<RowList>("JointOverrides");
        _curveName = this.GetControl<TextBox>("CurveName");
        _warpJoint = this.GetControl<Button>("WarpJointButton");
    }

    /// <summary>The character's joint picker, which the joint lists open.</summary>
    public JointPickerViewModel? JointPicker
    {
        get => GetValue(JointPickerProperty);
        set => SetValue(JointPickerProperty, value);
    }

    private ClipToolViewModel? Tool => DataContext as ClipToolViewModel;

    /// <summary>Gives the tag picker a fresh tree of the project's tags each time it opens, the clip's tags ticked.</summary>
    private void HandleTagPickerOpening(object? sender, EventArgs e)
    {
        if (sender is not Flyout { Content: TagPickerView picker } || Tool is not { } clip)
        {
            return;
        }

        TagPickerViewModel model = new(TagCatalog.Current, () => clip.Tags, clip.SetTags);
        picker.DataContext = model;
    }

    private void HandleJointOverrideTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } clip || sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        clip.AddJointOverride(joint);
        _jointOverrides.AddFlyout?.Hide();
    }

    private void HandleWarpJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } clip || sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        clip.WarpJoint = joint;
        _warpJoint.Flyout?.Hide();
    }

    private void HandleAddKeyClick(object? sender, RoutedEventArgs e)
    {
        if (Tool is not { } clip)
        {
            return;
        }

        clip.AddKey(clip.NewTime, clip.KeyValue);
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
