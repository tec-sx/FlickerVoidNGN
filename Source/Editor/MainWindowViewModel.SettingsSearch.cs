using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Environments;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Documents;

namespace Straylight.Editor;

/// <summary>Routes lighting settings to the existing Day and View editors without rebuilding their fields or histories.</summary>
public sealed partial class MainWindowViewModel
{
    internal event Action<EditorFocus, FieldViewModel>? SettingRequested;

    private void AddSettingChoices(List<MenuChoice> choices)
    {
        string? path = DayDockPath ?? Viewport.Scene.EnvironmentOverride ?? Viewport.Scene.FindEnvironment();
        string hour = DayDock?.HourText ?? Viewport.HourText;
        string environment = "Environment key at " + hour + " · " + path;
        string mood = "Base mood · " + MoodHeading;
        IReadOnlyList<MoodValueInfo> drawable = MoodValueInfo.All;
        int next = 0;
        for (int index = 0; index < ViewSettings.Fields.Count; index++)
        {
            int setting = index;
            FieldViewModel field = ViewSettings.Fields[index];
            if (path is not null && next < drawable.Count && drawable[next].Value == index)
            {
                MoodValueInfo value = drawable[next];
                next++;
                void ShowKey()
                {
                    ShowDaySetting(value);
                }

                MenuChoice key = new MenuChoice(field.Label + " · Day", ShowKey, "Settings", "Sun", Detail: environment, SearchOnly: true);
                choices.Add(key);
            }

            void ShowBase()
            {
                DismissTemporaryContent();
                Documents.ShowLevel();
                OutlinerTab = ViewTab;
                FieldViewModel target = ViewSettings.Fields[setting];
                ViewSettings.Reveal(target);
                SettingRequested?.Invoke(EditorFocus.Outliner, target);
            }

            MenuChoice basis = new MenuChoice(field.Label + " · View", ShowBase, "Settings", "Mood", Detail: mood, SearchOnly: true);
            choices.Add(basis);
        }
    }

    private void ShowDaySetting(MoodValueInfo value)
    {
        if (Assets.IsBusyInDrawer)
        {
            return;
        }

        if (!IsDayDockOpen)
        {
            ToggleDayDock();
        }

        EnvironmentEditorViewModel? day = DayDock;
        if (day is null)
        {
            return;
        }

        DismissTemporaryContent();
        Documents.ShowLevel();
        Docks.Selected = Docks.Day;
        foreach (EnvironmentGroupViewModel group in day.Groups)
        {
            if (group.Name == value.Group)
            {
                day.SelectedGroup = group;
                EnvironmentValueViewModel target = day.Find(value.Name);
                SettingRequested?.Invoke(EditorFocus.Day, target.Field);
                return;
            }
        }
    }
}
