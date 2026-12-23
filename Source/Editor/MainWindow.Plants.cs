using Straylight.Editor.Documents;
using Straylight.Editor.Plants;

namespace Straylight.Editor;

/// <summary>Shows the New Plant creator: the plant in the view's place, its panel in the side column.</summary>
public sealed partial class MainWindow
{
    private void ShowPlant(PlantEditorViewModel editor)
    {
        MainWindowViewModel? main = DataContext as MainWindowViewModel;
        if (main is null)
        {
            editor.Dispose();
            return;
        }

        PlantEditorView view = new PlantEditorView();
        view.DataContext = editor;
        PlantPanelView side = new PlantPanelView();
        side.DataContext = editor;
        EditorDocument tab = new EditorDocument(editor.Path, editor.Name, view, editor.Dispose, null, nameof(LucideIcons.Sprout))
        {
            Side = side,
            IsFile = true,
            History = main.GetFlowHistory(editor.Path),
        };
        main.Documents.Show(tab);
    }
}
