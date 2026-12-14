using FlickerVoid.EditorLegacy.Assets;
using FlickerVoid.EditorLegacy.Assets.References;

namespace FlickerVoid.EditorLegacy;

/// <summary>The references of a content file (right-click, References): what it names and what names it, in one tab.</summary>
public sealed partial class MainWindowViewModel
{
    private ReferenceIndex? _references;

    /// <summary>Raised to show a file's references: the tab's graph, made when the tab is first opened.</summary>
    public event Action<string, Func<ReferenceGraphViewModel>>? ReferencesRequested;

    /// <summary>Shows the references of the file (Alt+Shift+R), reading the project's files the first time.</summary>
    public void ShowReferences(string path)
    {
        if (_references is null)
        {
            _references = new ReferenceIndex(_content, () => Viewport.Scene.Game, _codeFolder);
            _references.Build();
        }

        ReferencesRequested?.Invoke(path, CreateReferenceGraph);

        ReferenceGraphViewModel CreateReferenceGraph()
        {
            ReferenceGraphViewModel graph = new(_references!, path);
            graph.OpenRequested += OpenContentFile;
            graph.RevealRequested += RevealContentFile;
            return graph;
        }
    }

    /// <summary>Shows the references of the file selected in the content drawer.</summary>
    public void ShowSelectedReferences()
    {
        if (Assets.SelectedAsset is { } asset)
        {
            ShowReferences(asset.Path);
            return;
        }

        Viewport.Status = "Select a file in the content drawer to see its references.";
    }

    /// <summary>Opens the content drawer on the file, selected.</summary>
    private void RevealContentFile(string path)
    {
        IsContentOpen = true;
        if (Assets.Reveal(path) is null)
        {
            Viewport.Status = $"{path} is not in the content folder.";
        }
    }
}
