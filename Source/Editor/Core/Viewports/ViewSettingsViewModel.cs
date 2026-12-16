using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Viewports;

/// <summary>
/// The look of the viewport: a switch for each part of the picture the editor's view can leave out (the sky, local lights,
/// probes, ray tracing, depth fades), which the game's own views keep; <see cref="Edited"/> follows each change.
/// </summary>
public sealed class ViewSettingsViewModel
{
    public ViewSettingsViewModel(EditorView view)
    {
        List<FieldViewModel> fields = new List<FieldViewModel>();
        for (int index = 0; index < (int)ViewSwitchType.Count; index++)
        {
            ViewSwitchType type = (ViewSwitchType)index;
            ViewSwitchValue value = new ViewSwitchValue(view, type, RaiseEdited);
            FieldViewModel field = FieldFactory.Create(value);
            fields.Add(field);
        }

        Fields = fields;
    }

    public event Action? Edited;

    public IReadOnlyList<FieldViewModel> Fields { get; }

    private void RaiseEdited()
    {
        Edited?.Invoke();
    }
}
