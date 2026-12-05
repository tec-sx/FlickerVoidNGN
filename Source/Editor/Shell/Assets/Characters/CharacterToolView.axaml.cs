using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;

using FlickerVoid.Editor.Viewports;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// Shows a <see cref="CharacterToolViewModel"/>'s Character tab; a joint clicked in a joint list is added where the list was opened,
/// and a joint row's crosshair, or a picker's Pick in the viewport, waits for a click on a joint in the viewport.
/// </summary>
public sealed partial class CharacterToolView : UserControl
{
    private readonly Button _addImpulseJoint;
    private readonly Button _addBoundsJoint;
    private readonly TextBox _impulseName;
    private readonly Button _addDropMask;
    private readonly Button _addKeepJoint;
    private readonly Button _addLookJoint;
    private readonly Button _lookPoses;
    private readonly Control _chainJoints;
    private readonly TextBox _partName;
    private readonly Button _addHide;
    private readonly TextBox _limbName;
    private readonly TextBox _targetName;
    private readonly TextBox _chainName;
    private readonly MenuItem _removeChainJoint;

    public CharacterToolView()
    {
        AvaloniaXamlLoader.Load(this);
        _addImpulseJoint = this.GetControl<Button>("AddImpulseJoint");
        _addBoundsJoint = this.GetControl<Button>("AddBoundsJoint");
        _impulseName = this.GetControl<TextBox>("ImpulseName");
        _addDropMask = this.GetControl<Button>("AddDropMask");
        _addKeepJoint = this.GetControl<Button>("AddKeepJoint");
        _addLookJoint = this.GetControl<Button>("AddLookJoint");
        _lookPoses = this.GetControl<Button>("LookPosesButton");
        _chainJoints = this.GetControl<Control>("ChainJointsCard");
        _partName = this.GetControl<TextBox>("PartName");
        _addHide = this.GetControl<Button>("AddHide");
        _limbName = this.GetControl<TextBox>("LimbName");
        _targetName = this.GetControl<TextBox>("TargetName");
        _chainName = this.GetControl<TextBox>("ChainName");
        _removeChainJoint = this.GetControl<MenuItem>("RemoveChainJoint");
        AddHandler(JointField.PickRequestedEvent, HandleJointPickRequested);
    }

    private CharacterToolViewModel? Tool => DataContext as CharacterToolViewModel;

    private void HandleImpulseJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        tool.Impulses.AddJoint(joint);
        _addImpulseJoint.Flyout?.Hide();
    }

    private void HandleBoundsJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        tool.Bounds.AddJoint(joint);
        _addBoundsJoint.Flyout?.Hide();
    }

    private void HandleDropMaskTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not ListBox { SelectedItem: string mask })
        {
            return;
        }

        tool.Lods.DropMask(mask);
        _addDropMask.Flyout?.Hide();
    }

    private void HandleKeepJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        tool.Lods.KeepJoint(joint);
        _addKeepJoint.Flyout?.Hide();
    }

    private void HandleLookJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        tool.Ik.AddLookJoint(joint);
        _addLookJoint.Flyout?.Hide();
    }

    private void HandleLookPosesTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not ClipPickerView { Picked: string path })
        {
            return;
        }

        tool.Ik.Poses = path;
        _lookPoses.Flyout?.Hide();
    }

    private void HandleJiggleJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        tool.Jiggle.AddJoint(joint);
        FlyoutBase.GetAttachedFlyout(_chainJoints)?.Hide();
    }

    private ViewportViewModel? Viewport => TopLevel.GetTopLevel(this)?.DataContext is MainWindowViewModel window ? window.Viewport : null;

    /// <summary>Waits for a click on a joint in the viewport for the row whose crosshair was pressed, or gives the wait up.</summary>
    private void HandleJointPickRequested(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not JointField field || Viewport is not { } viewport)
        {
            return;
        }

        if (field.IsPicking)
        {
            viewport.PickJoint(field.Pick);
        }
        else
        {
            viewport.PickJoint(null);
        }
    }

    private void HandleEyeChosen(object? sender, RoutedEventArgs e)
    {
        if (Tool is { } tool && sender is JointField { Last: { } joint })
        {
            tool.Ik.ToggleEye(joint);
            e.Handled = true;
        }
    }

    private void HandleAddLookJointClick(object? sender, RoutedEventArgs e)
    {
        if (Tool is { } tool)
        {
            IEnumerable<string> joints = tool.Ik.LookJoints.Select(static row => row.Joint);
            tool.JointPicker.Mark(joints, JointPickerViewModel.ChainMark);
        }
    }

    private void HandleLookJointPickInViewport(object? sender, RoutedEventArgs e)
    {
        _addLookJoint.Flyout?.Hide();
        Viewport?.PickJoint(joint =>
        {
            if (joint is not null)
            {
                Tool?.Ik.AddLookJoint(joint);
            }
        });
    }

    private void HandleJiggleJointPickInViewport(object? sender, RoutedEventArgs e)
    {
        FlyoutBase.GetAttachedFlyout(_chainJoints)?.Hide();
        PickChainJoint();
    }

    private void HandleAddChainJointClick(object? sender, RoutedEventArgs e)
    {
        if (Tool is { } tool)
        {
            tool.JointPicker.Mark(tool.Jiggle.Joints, JointPickerViewModel.ChainMark);
            // The card's own flyout is outside the panel's tree, so its picker is given the tool's here.
            if (FlyoutBase.GetAttachedFlyout(_chainJoints) is Flyout { Content: JointPickerView picker })
            {
                picker.DataContext = tool.JointPicker;
            }

            FlyoutBase.ShowAttachedFlyout(_chainJoints);
        }
    }

    private void HandlePickChainJointClick(object? sender, RoutedEventArgs e) => PickChainJoint();

    private void PickChainJoint()
    {
        Viewport?.PickJoint(joint =>
        {
            if (joint is not null)
            {
                Tool?.Jiggle.AddJoint(joint);
            }
        });
    }

    /// <summary>Lists the chosen chain's joints under Remove joint as the card's menu opens.</summary>
    private void HandleChainJointsMenuOpening(object? sender, EventArgs e)
    {
        _removeChainJoint.Items.Clear();
        if (Tool is not { } tool)
        {
            return;
        }

        foreach (string joint in tool.Jiggle.Joints)
        {
            MenuItem item = new() { Header = joint, Command = tool.Jiggle.RemoveJointCommand, CommandParameter = joint };
            _removeChainJoint.Items.Add(item);
        }

        _removeChainJoint.IsEnabled = _removeChainJoint.Items.Count > 0;
    }

    private void HandleRenameLimbClick(object? sender, RoutedEventArgs e) => StartRename(_limbName, Tool?.Ik.SelectedLimb?.Name);

    private void HandleRenameTargetClick(object? sender, RoutedEventArgs e) => StartRename(_targetName, Tool?.Ik.SelectedTarget?.Name);

    private void HandleRenameChainClick(object? sender, RoutedEventArgs e) => StartRename(_chainName, Tool?.Jiggle.Selected?.Name);

    private void HandleLimbNameKeyDown(object? sender, KeyEventArgs e) => TypeName(_limbName, e, name => Tool?.Ik.RenameLimb(name));

    private void HandleLimbNameLostFocus(object? sender, RoutedEventArgs e) => EndRename(_limbName, name => Tool?.Ik.RenameLimb(name));

    private void HandleTargetNameKeyDown(object? sender, KeyEventArgs e) => TypeName(_targetName, e, name => Tool?.Ik.RenameTarget(name));

    private void HandleTargetNameLostFocus(object? sender, RoutedEventArgs e) => EndRename(_targetName, name => Tool?.Ik.RenameTarget(name));

    private void HandleChainNameKeyDown(object? sender, KeyEventArgs e) => TypeName(_chainName, e, name => Tool?.Jiggle.RenameChain(name));

    private void HandleChainNameLostFocus(object? sender, RoutedEventArgs e) => EndRename(_chainName, name => Tool?.Jiggle.RenameChain(name));

    /// <summary>Shows the name box under a list with the chosen entry's name, selected for typing over.</summary>
    private static void StartRename(TextBox box, string? name)
    {
        if (name is null)
        {
            return;
        }

        box.Text = name;
        box.IsVisible = true;
        box.Focus();
        box.SelectAll();
    }

    /// <summary>Enter renames with the name typed, Escape leaves the name as it was.</summary>
    private static void TypeName(TextBox box, KeyEventArgs e, Action<string> rename)
    {
        if (e.Key == Key.Enter)
        {
            EndRename(box, rename);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            box.IsVisible = false;
            e.Handled = true;
        }
    }

    private static void EndRename(TextBox box, Action<string> rename)
    {
        if (!box.IsVisible)
        {
            return;
        }

        box.IsVisible = false;
        string name = box.Text?.Trim() ?? "";
        rename(name);
    }

    private void HandleImpulseNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            RenameImpulse();
            e.Handled = true;
        }
    }

    private void HandleImpulseNameLostFocus(object? sender, RoutedEventArgs e) => RenameImpulse();

    private void RenameImpulse()
    {
        if (Tool is { } tool && _impulseName.Text is { } name && name != tool.Impulses.Selected?.Name)
        {
            tool.Impulses.Rename(name);
        }
    }

    private void HandlePartNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            RenamePart();
            e.Handled = true;
        }
    }

    private void HandlePartNameLostFocus(object? sender, RoutedEventArgs e) => RenamePart();

    private void RenamePart()
    {
        if (Tool is { } tool && _partName.Text is { } name && name != tool.Parts.Selected?.Name)
        {
            tool.Parts.Rename(name);
        }
    }

    private void HandleHideRegionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Tool is not { } tool || sender is not TextBox { Text: { } region } box)
        {
            return;
        }

        tool.Parts.AddHide(region.Trim());
        box.Text = "";
        _addHide.Flyout?.Hide();
        e.Handled = true;
    }

    /// <summary>Asks where to export the character's body as a <c>.glb</c>, and copies it there.</summary>
    private async void HandleExportClicked(object? sender, RoutedEventArgs e)
    {
        if (Tool is not { Files.Body: { Length: > 0 } body } || TopLevel.GetTopLevel(this) is not { DataContext: MainWindowViewModel window } top)
        {
            return;
        }

        FilePickerFileType models = new("glTF binary") { Patterns = ["*.glb"] };
        FilePickerSaveOptions options = new() { SuggestedFileName = System.IO.Path.GetFileName(body), FileTypeChoices = [models] };
        IStorageFile? file = await top.StorageProvider.SaveFilePickerAsync(options);
        if (file?.TryGetLocalPath() is not { } target)
        {
            return;
        }

        window.ExportCharacter(target);
    }
}
