using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Settings;

/// <summary>What a tool or an extension adds to the settings page: categories of its own, or sections in categories others added.</summary>
public interface ISettingsProvider
{
    void AddTo(SettingsPages pages, EditorScene scene);
}
