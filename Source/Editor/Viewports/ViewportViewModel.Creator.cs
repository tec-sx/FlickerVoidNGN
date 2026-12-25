using System.ComponentModel;
using System.Numerics;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Creations;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private static readonly PropertyChangedEventArgs CreatorChangedArgs = new PropertyChangedEventArgs(nameof(Creator));

    /// <summary>The creation being made, while the viewport shows it alone; null in the scene.</summary>
    public CreationStage? Creation
    {
        get { return Mode as CreationStage; }
    }

    /// <summary>The character being made; null in the scene and for any other creation.</summary>
    public CharacterStage? Creator
    {
        get { return Mode as CharacterStage; }
    }

    /// <summary>What a creation's own bar over the viewport shows, by the view its type has; null for none.</summary>
    public object? CreationBar { get; private set; }

    /// <summary>Whether a creation is being made, which hides the scene's icons, selection and gizmo.</summary>
    public bool IsCreating
    {
        get { return Creation is not null; }
    }

    /// <summary>The file of the creation being made, as a content path, or null in the scene.</summary>
    public string? CreatorFile { get; private set; }

    /// <summary>Raised as the creator closes, by Leave, Done or Escape, before the scene shows again.</summary>
    public event System.Action? CreatorLeft;

    /// <summary>
    /// Makes the creation in the viewport over the editor open, which hides until it closes: clicks go to it, the selection is
    /// cleared and the view frames it.
    /// </summary>
    public void EnterCreator(CreationStage creator, string file, object? bar = null)
    {
        LeaveCreator();
        // One that was open has left the level showing.
        creator.Show();
        CreationBar = bar;
        CreatorFile = file;
        creator.ToolsChanged += ToolRail.Refresh;
        PushMode(creator, true);
        ModeType = ViewportModeType.Composition;
        Selection.Select(null);
        FrameCreation();
    }

    /// <summary>Leaves the creator, if one is open, for the editor under it, which shows again as it was.</summary>
    [RelayCommand]
    public void LeaveCreator()
    {
        CreationStage? creator = Creation;
        if (creator is null)
        {
            return;
        }

        CreatorLeft?.Invoke();
        CreatorFile = null;
        CreationBar = null;
        creator.Dispose();
        PopMode();
    }

    /// <summary>Frames the creation on its stage by its bounds.</summary>
    public void FrameCreation()
    {
        CreationStage? creation = Creation;
        if (creation is null)
        {
            return;
        }

        Vector3 low;
        Vector3 high;
        creation.GetBounds(out low, out high);
        Vector3 center = (low + high) / 2;
        float radius = Vector3.Distance(low, high) / 2;
        float aspect = GetFramedAspect();
        Camera.Frame(center, System.MathF.Max(radius, 0.5f), aspect);
    }

    private void NotifyCreator()
    {
        ToolRail.Refresh();
        OnPropertyChanged(CreatorChangedArgs);
        OnPropertyChanged(nameof(Creation));
        OnPropertyChanged(nameof(CreationBar));
        OnPropertyChanged(nameof(IsCreating));
        OnPropertyChanged(nameof(CreatorFile));
        OnPropertyChanged(nameof(IsCharacter));
        NotifyLandscapeBars();
        NotifyMusic();
    }
}
