using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Materials;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    /// <summary>A material was opened: the window shows the material editor on it.</summary>
    public event Action<string>? MaterialRequested;

    /// <summary>A material editor over the project's content, previewing in the game the viewport shows.</summary>
    public MaterialEditorViewModel CreateMaterialEditor()
    {
        EditorScene scene = Viewport.Scene;
        MaterialPreview preview = new MaterialPreview(scene);
        MaterialEditorViewModel editor = new MaterialEditorViewModel(_content, preview, scene.BuiltContent);
        if (scene.Game.Graphics is null)
        {
            editor.Status = "The game draws nothing here, so materials are edited without a preview.";
        }

        return editor;
    }
}
