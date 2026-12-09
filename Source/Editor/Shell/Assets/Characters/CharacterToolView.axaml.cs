using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FlickerVoid.Editor.Controls;
using FlickerVoid.Editor.Controls.Lists;
using FlickerVoid.Editor.Core.Characters;
using FlickerVoid.Editor.Viewports;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// Shows a <see cref="CharacterToolViewModel"/>'s Character tab; a joint clicked in a joint list is added where the list was opened,
/// and a joint row's crosshair, or a picker's Pick in the viewport, waits for a click on a joint in the viewport.
/// </summary>
public sealed partial class CharacterToolView : UserControl
{
    private readonly RowList _impulseJoints;
    private readonly Button _addBoundsJoint;
    private readonly TextBox _impulseName;
    private readonly Button _addDropMask;
    private readonly Button _addKeepJoint;
    private readonly RowList _lookJoints;
    private readonly Button _lookPoses;
    private readonly Control _chainJoints;
    private readonly TextBox _partName;
    private readonly Button _addHide;
    private readonly MenuItem _removeChainJoint;
    private Control? _menuRow;

    public CharacterToolView()
    {
        AvaloniaXamlLoader.Load(this);
        _impulseJoints = this.GetControl<RowList>("ImpulseJoints");
        _addBoundsJoint = this.GetControl<Button>("AddBoundsJoint");
        _impulseName = this.GetControl<TextBox>("ImpulseName");
        _addDropMask = this.GetControl<Button>("AddDropMask");
        _addKeepJoint = this.GetControl<Button>("AddKeepJoint");
        _lookJoints = this.GetControl<RowList>("LookJoints");
        _lookPoses = this.GetControl<Button>("LookPosesButton");
        _chainJoints = this.GetControl<Control>("ChainJointsCard");
        _partName = this.GetControl<TextBox>("PartName");
        _addHide = this.GetControl<Button>("AddHide");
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
        _impulseJoints.AddFlyout?.Hide();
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
        _lookJoints.AddFlyout?.Hide();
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
        _lookJoints.AddFlyout?.Hide();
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

    /// <summary>A section under the pointer lights its nodes in the setup's graph and its bones.</summary>
    private void HandleSectionEntered(object? sender, PointerEventArgs e)
    {
        // A row the pointer entered with it is told first and keeps its narrower light.
        if (sender is PanelCard { Actions: CharacterSectionNodes section } && Tool?.Nodes.Lit?.Section != section.Section)
        {
            LightSection(section, []);
        }
    }

    private void HandleSectionExited(object? sender, PointerEventArgs e) => Tool?.Nodes.Light(null);

    /// <summary>A limb, chain or impulse under the pointer lights the nodes naming it and its bones.</summary>
    private void HandleRowEntered(object? sender, PointerEventArgs e)
    {
        if (sender is not Control { DataContext: { } row } control || control.FindAncestorOfType<PanelCard>() is not { Actions: CharacterSectionNodes section })
        {
            return;
        }

        string? name = row switch
        {
            CharacterIkRow limb => limb.Name,
            CharacterImpulseRow impulse => impulse.Name,
            _ => null,
        };
        if (name is not null)
        {
            LightSection(section, [name]);
        }
    }

    private void HandleRowExited(object? sender, PointerEventArgs e)
    {
        if (sender is Control control && control.FindAncestorOfType<PanelCard>() is { Actions: CharacterSectionNodes section })
        {
            LightSection(section, []);
        }
    }

    private void LightSection(CharacterSectionNodes section, string[] names)
    {
        CharacterLight light = new(section.Section, names);
        Tool?.Nodes.Light(light);
    }

    /// <summary>Chooses the row whose More button was clicked, which its menu then acts on.</summary>
    private void HandleRowMoreClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.FindAncestorOfType<ListBox>() is not { } list)
        {
            return;
        }

        list.SelectedItem = button.DataContext;
        _menuRow = button;
    }

    private void HandleRowRenameClick(object? sender, RoutedEventArgs e)
    {
        if (_menuRow?.Parent is Grid row)
        {
            // After the menu has closed and given the focus back, so the box keeps it.
            Dispatcher.UIThread.Post(() => StartRowRename(row), DispatcherPriority.Input);
        }
    }

    private void HandleRowDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (Tool is not { } tool || _menuRow?.FindAncestorOfType<ListBox>() is not { } list)
        {
            return;
        }

        switch (list.Tag)
        {
            case "Limb":
                tool.Ik.RemoveLimbCommand.Execute(null);
                break;
            case "Target":
                tool.Ik.RemoveTargetCommand.Execute(null);
                break;
            case "Chain":
                tool.Jiggle.RemoveChainCommand.Execute(null);
                break;
        }
    }

    /// <summary>A double click on a row's name renames it in place.</summary>
    private void HandleRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Control source || source.FindAncestorOfType<ListBoxItem>(true) is not { } item)
        {
            return;
        }

        if (item.GetVisualDescendants().OfType<Grid>().FirstOrDefault() is { } row)
        {
            StartRowRename(row);
            e.Handled = true;
        }
    }

    private void HandleRowNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is TextBox box)
        {
            TypeName(box, e, name => RenameRow(box, name));
        }
    }

    private void HandleRowNameLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
        {
            EndRename(box, name => RenameRow(box, name));
        }
    }

    private static void StartRowRename(Grid row)
    {
        if (row.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is { } box && row.DataContext is CharacterIkRow entry)
        {
            StartRename(box, entry.Name);
        }
    }

    private void RenameRow(TextBox box, string name)
    {
        if (Tool is not { } tool || box.FindAncestorOfType<ListBox>() is not { } list)
        {
            return;
        }

        switch (list.Tag)
        {
            case "Limb":
                tool.Ik.RenameLimb(name);
                break;
            case "Target":
                tool.Ik.RenameTarget(name);
                break;
            case "Chain":
                tool.Jiggle.RenameChain(name);
                break;
        }
    }

    /// <summary>Shows a name box with the entry's name, selected for typing over.</summary>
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
