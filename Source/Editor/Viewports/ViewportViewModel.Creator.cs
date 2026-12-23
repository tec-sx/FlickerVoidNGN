using System.ComponentModel;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private static readonly PropertyChangedEventArgs CreatorChangedArgs = new PropertyChangedEventArgs(nameof(Creator));

    /// <summary>The character being made, while the viewport shows it alone; null in the scene. The kits' creators come back here.</summary>
    public CharacterStage? Creator
    {
        get { return Mode as CharacterStage; }
    }

    /// <summary>Whether a creation is being made, which hides the scene's icons, selection and gizmo.</summary>
    public bool IsCreating
    {
        get { return Creator is not null; }
    }

    /// <summary>The file of the creation being made, as a content path, or null in the scene.</summary>
    public string? CreatorFile { get; private set; }

    /// <summary>Raised as the creator closes, by Leave, Done or Escape, before the scene shows again.</summary>
    public event System.Action? CreatorLeft;

    /// <summary>
    /// Makes the creation in the viewport over the editor open, which hides until it closes: clicks go to it, the selection is
    /// cleared and the view frames it.
    /// </summary>
    public void EnterCreator(CharacterStage creator, string file)
    {
        LeaveCreator();
        CreatorFile = file;
        PushMode(creator, true);
        ModeType = ViewportModeType.Composition;
        Selection.Select(null);
        FrameCreation();
    }

    /// <summary>Leaves the creator, if one is open, for the editor under it, which shows again as it was.</summary>
    [RelayCommand]
    public void LeaveCreator()
    {
        CharacterStage? creator = Creator;
        if (creator is null)
        {
            return;
        }

        CreatorLeft?.Invoke();
        CreatorFile = null;
        creator.Dispose();
        PopMode();
    }

    /// <summary>Frames the character on its stage: its bounds once posed, else a person's height at the origin.</summary>
    public void FrameCreation()
    {
        if (Creator is not { } creator)
        {
            return;
        }

        System.Numerics.Vector3 low = new System.Numerics.Vector3(-0.5f, 0, -0.5f);
        System.Numerics.Vector3 high = new System.Numerics.Vector3(0.5f, 1.8f, 0.5f);
        Straylight.Framework.Animation.Skeletons.Skeleton? skeleton;
        System.ReadOnlySpan<Straylight.Framework.Animation.Skeletons.JointTransform> pose;
        if (creator.TryGetPose(out skeleton, out pose) && pose.Length > 0)
        {
            low = new System.Numerics.Vector3(float.MaxValue);
            high = new System.Numerics.Vector3(float.MinValue);
            for (int joint = 0; joint < pose.Length; joint++)
            {
                low = System.Numerics.Vector3.Min(low, pose[joint].Translation);
                high = System.Numerics.Vector3.Max(high, pose[joint].Translation);
            }
        }

        System.Numerics.Vector3 center = (low + high) / 2;
        float radius = System.Numerics.Vector3.Distance(low, high) / 2;
        float aspect = GetFramedAspect();
        Camera.Frame(center, System.MathF.Max(radius, 0.5f), aspect);
    }

    private void NotifyCreator()
    {
        OnPropertyChanged(CreatorChangedArgs);
        OnPropertyChanged(nameof(IsCreating));
        OnPropertyChanged(nameof(CreatorFile));
        OnPropertyChanged(nameof(IsCharacter));
        NotifyLandscapeBars();
        NotifyMusic();
    }
}
