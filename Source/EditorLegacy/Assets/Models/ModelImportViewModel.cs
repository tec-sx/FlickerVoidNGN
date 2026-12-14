using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>
/// The import popup (board 14): the models of one import or reimport, one shown at a time with its settings and preview, then
/// Import (or Reimport) or Cancel. The import wrote its files before the popup opened, so the content build makes the models for
/// the preview; cancelling puts every file back as it was, deleting the new ones and their settings, and removing a model from
/// the popup does the same for it alone.
/// </summary>
public sealed partial class ModelImportViewModel : ObservableObject
{
    /// <summary>How fast the preview turns the model while turning, in radians a second.</summary>
    public const float TurnSpeed = 0.6f;

    // The preview first looks from the model's front right, a little above it; dragging keeps it between straight down and level.
    private const float StartYaw = 0.6f;
    private const float StartPitch = -0.2f;
    private const float LowestPitch = -1.5f;
    private const float HighestPitch = 0;

    /// <summary>How often a preview that neither plays nor turns is drawn again, to show what loads after it was drawn.</summary>
    private const float StillRedraw = 0.5f;

    private readonly ModelImportContext _context;
    private readonly List<ImportedFile> _files;
    private readonly string _folderName;
    private float _yaw = StartYaw;
    private float _pitch = StartPitch;
    private ModelPreviewView? _drawn;
    private float _sinceDrawn;

    internal ModelImportViewModel(ModelImportContext context, IReadOnlyList<ImportedFile> files, IReadOnlyList<string> models, string folderName, bool isReimport)
    {
        _context = context;
        _files = [.. files];
        _folderName = folderName;
        IsReimport = isReimport;
        Items = [.. models.Select(model => new ModelImportItemViewModel(context, model))];
        Selected = Items[0];
    }

    /// <summary>Follows the content build in each model: its preview's note and why its build failed.</summary>
    public void ShowBuild(ContentBuildStatus status)
    {
        foreach (ModelImportItemViewModel item in Items)
        {
            item.ShowBuild(status);
        }
    }

    /// <summary>Raised once as the popup closes: true when its models were imported, false when they were cancelled.</summary>
    public event Action<bool>? Closed;

    public bool IsReimport { get; }

    public string Title => IsReimport ? "Reimport" : "Import";

    /// <summary>How many models go where: 3 models into Characters.</summary>
    public string Summary
    {
        get
        {
            string models = Items.Count == 1 ? "1 model" : $"{Items.Count} models";
            string where = IsReimport ? "in" : "into";
            return $"{models} {where} {_folderName}";
        }
    }

    /// <summary>What the status bar says while the popup is open: Characters: 3 models to import.</summary>
    public string Status
    {
        get
        {
            string models = Items.Count == 1 ? "1 model" : $"{Items.Count} models";
            string action = IsReimport ? "reimport" : "import";
            return $"{_folderName}: {models} to {action}";
        }
    }

    /// <summary>What the status bar says once the models are in.</summary>
    public string Done
    {
        get
        {
            if (IsReimport)
            {
                return $"Reimported {Items[0].FileName}.";
            }

            string models = Items.Count == 1 ? "1 model" : $"{Items.Count} models";
            return $"Imported {models} into {_folderName}.";
        }
    }

    public string ConfirmLabel => IsReimport ? "Reimport" : $"Import {Items.Count}";

    public ObservableCollection<ModelImportItemViewModel> Items { get; }

    /// <summary>The model whose settings and preview show.</summary>
    [ObservableProperty]
    public partial ModelImportItemViewModel? Selected { get; set; }

    /// <summary>What draws the preview; null where there is no GPU, and the preview stays empty.</summary>
    public IModelPreview? Preview { get; init; }

    /// <summary>The preview as Rgba8 pixels, top row first, as <see cref="Tick"/> last drew it; null before.</summary>
    [ObservableProperty]
    public partial byte[]? PreviewPixels { get; private set; }

    /// <summary>The preview's size in pixels as last drawn.</summary>
    public (int Width, int Height) PreviewSize { get; private set; }

    /// <summary>
    /// Plays the preview on by the seconds and draws it at the size: the chosen model posed by its take while it plays, turned
    /// about while it turns.
    /// </summary>
    public void Tick(float seconds, int width, int height)
    {
        if (Preview is null || Selected is not { } item || width <= 0 || height <= 0)
        {
            return;
        }

        if (item.Problem.Length > 0)
        {
            _drawn = null;
            PreviewPixels = null;
            return;
        }

        float played = 0;
        if (item.IsPlaying)
        {
            played = seconds;
        }

        if (item.Turns)
        {
            _yaw += seconds * TurnSpeed;
        }

        ModelPreviewView view = new(item.Path, item.PreviewTake?.Name, item.ShowsSkeleton, item.ShowsMesh, _yaw, _pitch);
        _sinceDrawn += seconds;
        bool still = !item.IsPlaying && !item.Turns && _drawn == view && PreviewSize == (width, height);
        if (still && _sinceDrawn < StillRedraw)
        {
            return;
        }

        _drawn = view;
        _sinceDrawn = 0;
        PreviewSize = (width, height);
        PreviewPixels = Preview.Render(view, played, width, height);
    }

    /// <summary>Turns the preview's camera about the model by a drag, in radians, from no higher than straight down to level.</summary>
    public void Orbit(float yaw, float pitch)
    {
        _yaw += yaw;
        _pitch = Math.Clamp(_pitch + pitch, LowestPitch, HighestPitch);
    }

    /// <summary>Keeps the models with their settings, writes the kept takes' clips and closes.</summary>
    [RelayCommand]
    public void Confirm()
    {
        foreach (ModelImportItemViewModel item in Items)
        {
            item.Confirm();
        }

        Closed?.Invoke(true);
    }

    /// <summary>Puts back every file the import wrote and every setting the popup changed, and closes.</summary>
    [RelayCommand]
    public void Cancel()
    {
        foreach (ModelImportItemViewModel item in Items)
        {
            item.Revert();
        }

        foreach (ImportedFile file in _files)
        {
            Revert(file);
        }

        Closed?.Invoke(false);
    }

    /// <summary>Leaves the model out of the import, putting its file and settings back; leaving out the last cancels.</summary>
    [RelayCommand]
    public void Remove(ModelImportItemViewModel item)
    {
        if (Items.Count == 1)
        {
            Cancel();
            return;
        }

        item.Revert();
        ImportedFile? file = _files.Find(imported => imported.Path == item.Path);
        if (file is not null)
        {
            Revert(file);
            _files.Remove(file);
        }

        int index = Items.IndexOf(item);
        Items.Remove(item);
        if (Selected == item)
        {
            Selected = Items[Math.Min(index, Items.Count - 1)];
        }

        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(ConfirmLabel));
        OnPropertyChanged(nameof(Status));
    }

    [RelayCommand]
    private void Select(ModelImportItemViewModel item) => Selected = item;

    /// <summary>
    /// Puts the file back as it was before the import: its earlier bytes or none, and its earlier source or none, so a reimport of
    /// a file missing from the source folder keeps where it was imported from.
    /// </summary>
    private void Revert(ImportedFile file)
    {
        if (file.Previous is null)
        {
            _context.Content.Delete(file.Path);
        }
        else
        {
            _context.Content.Write(file.Path, file.Previous);
        }

        if (file.PreviousSource is null)
        {
            _context.Imports.Remove(file.Path);
            return;
        }

        _context.Imports.Set(file.Path, file.PreviousSource);
    }
}
