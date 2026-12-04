using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>Shows a <see cref="CharacterToolViewModel"/>'s Character tab; a joint clicked in a joint list is added where the list was opened.</summary>
public sealed partial class CharacterToolView : UserControl
{
    private readonly Button _addImpulseJoint;
    private readonly Button _addBoundsJoint;
    private readonly TextBox _impulseName;
    private readonly Button _addDropMask;
    private readonly Button _addKeepJoint;
    private readonly Button _addLookJoint;
    private readonly Button _addJiggleJoint;

    public CharacterToolView()
    {
        AvaloniaXamlLoader.Load(this);
        _addImpulseJoint = this.GetControl<Button>("AddImpulseJoint");
        _addBoundsJoint = this.GetControl<Button>("AddBoundsJoint");
        _impulseName = this.GetControl<TextBox>("ImpulseName");
        _addDropMask = this.GetControl<Button>("AddDropMask");
        _addKeepJoint = this.GetControl<Button>("AddKeepJoint");
        _addLookJoint = this.GetControl<Button>("AddLookJoint");
        _addJiggleJoint = this.GetControl<Button>("AddJiggleJoint");
    }

    private CharacterToolViewModel? Tool => DataContext as CharacterToolViewModel;

    private void HandleImpulseJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not ListBox { SelectedItem: string joint })
        {
            return;
        }

        tool.Impulses.AddJoint(joint);
        _addImpulseJoint.Flyout?.Hide();
    }

    private void HandleBoundsJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not ListBox { SelectedItem: string joint })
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
        if (Tool is not { } tool || sender is not ListBox { SelectedItem: string joint })
        {
            return;
        }

        tool.Lods.KeepJoint(joint);
        _addKeepJoint.Flyout?.Hide();
    }

    private void HandleLookJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not ListBox { SelectedItem: string joint })
        {
            return;
        }

        tool.Ik.AddLookJoint(joint);
        _addLookJoint.Flyout?.Hide();
    }

    private void HandleJiggleJointTapped(object? sender, TappedEventArgs e)
    {
        if (Tool is not { } tool || sender is not ListBox { SelectedItem: string joint })
        {
            return;
        }

        tool.Jiggle.AddJoint(joint);
        _addJiggleJoint.Flyout?.Hide();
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
}
