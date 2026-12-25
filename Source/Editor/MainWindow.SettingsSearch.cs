using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Documents;
using Straylight.Editor.Environments;
using Straylight.Editor.Inspector;

namespace Straylight.Editor;

/// <summary>Focuses the field's own editor once the palette has closed and its tab has been laid out.</summary>
public sealed partial class MainWindow
{
    private MainWindowViewModel? _settingSource;
    private int _settingRequest;

    private void AttachSettingSearch(MainWindowViewModel main)
    {
        if (_settingSource is not null)
        {
            _settingSource.SettingRequested -= QueueSettingFocus;
        }

        _settingRequest++;
        _settingSource = main;
        main.SettingRequested += QueueSettingFocus;
    }

    private void QueueSettingFocus(EditorFocus destination, FieldViewModel field)
    {
        int request = ++_settingRequest;
        Dispatcher.UIThread.Post(FocusAfterLayout, DispatcherPriority.Loaded);

        void FocusAfterLayout()
        {
            MainWindowViewModel? main = _settingSource;
            if (request != _settingRequest || main is null || main != DataContext || !IsVisible || !main.Documents.IsLevelShown)
            {
                return;
            }

            if (destination == EditorFocus.Day)
            {
                EnvironmentEditorView day = this.GetControl<EnvironmentEditorView>("DayDock");
                FocusSetting(day, field);
                return;
            }

            if (main.OutlinerTab != MainWindowViewModel.ViewTab)
            {
                return;
            }

            TabControl outliner = this.GetControl<TabControl>("Outliner");
            FocusSetting(outliner, field);
        }
    }

    private static void FocusSetting(Control panel, FieldViewModel field)
    {
        foreach (Visual visual in panel.GetVisualDescendants())
        {
            Control? row = visual as Control;
            if (row is null || row.DataContext != field || !row.IsEffectivelyVisible)
            {
                continue;
            }

            if (field is ColorFieldViewModel)
            {
                ColorFieldView? color = row as ColorFieldView ?? row.FindDescendantOfType<ColorFieldView>();
                if (color is not null)
                {
                    color.SetCurrentValue(ColorFieldView.IsExpandedProperty, true);
                    color.UpdateLayout();
                    DragNumberBox? channel = color.FindDescendantOfType<DragNumberBox>();
                    if (channel is not null && channel.Focus(NavigationMethod.Tab))
                    {
                        channel.BringIntoView();
                        return;
                    }
                }
            }

            foreach (Visual child in row.GetSelfAndVisualDescendants())
            {
                Control? input = child as Control;
                if (input is null || !input.Focusable || !input.Focus(NavigationMethod.Tab))
                {
                    continue;
                }

                input.BringIntoView();
                return;
            }
        }
    }
}
