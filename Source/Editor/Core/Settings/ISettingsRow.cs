namespace Straylight.Editor.Core.Settings;

/// <summary>One row of a settings section, shown again when what it shows was changed elsewhere.</summary>
public interface ISettingsRow
{
    void Refresh();
}
