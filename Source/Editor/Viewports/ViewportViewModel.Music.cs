using System.Numerics;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Music;
using Straylight.Editor.Core.Overlays;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>The music editor that plays, for the chip over the viewport and the music area tools; null without one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMusicTools))]
    public partial MusicEditorViewModel? Music { get; set; }

    /// <summary>Whether the music hears what the scene's listener hears where it stands, as the fox walking would make it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMusicTools))]
    public partial bool IsListening { get; set; }

    /// <summary>The theme colour of what a tag brings into the playing music, for the area chips; null without music.</summary>
    public System.Func<string, string?>? MusicTint { get; set; }

    /// <summary>Whether the selection is a music area, which shows the music area tools under the view.</summary>
    public bool IsMusicAreaSelected
    {
        get
        {
            Entity? selected = Selection.Selected;
            return selected is not null && Scene.IsAlive(selected) && ListenerAreas.IsMusicArea(selected);
        }
    }

    /// <summary>The music area tools show over the level with a music area picked, or while the music listens from the fox.</summary>
    public bool ShowsMusicTools
    {
        get { return Creator is null && !IsGameView && (IsMusicAreaSelected || IsListening); }
    }

    /// <summary>Adds a music area at the camera's pivot and selects it.</summary>
    [RelayCommand]
    public void AddMusicArea()
    {
        if (Scene.ScenePath is null)
        {
            Warn("Open a scene before adding a music area: double-click one in the content browser.");
            return;
        }

        string role = string.Empty;
        foreach (Entity area in ListenerAreas.FindAreas(Scene))
        {
            JsonObject? trigger = area.Entry[ListenerAreas.TriggerKey] as JsonObject;
            if (trigger is not null && trigger["activatedBy"] is JsonValue value && value.TryGetValue(out string? text) && text is not null)
            {
                role = text;
                break;
            }
        }

        JsonObject entry = ListenerAreas.CreateArea("Music Area", Camera.Pivot, role);
        Entity entity = Scene.AddEntity(entry);
        Selection.Select(entity);
        Status = "Added " + entity.Name + ". Give it the tag it asks the music for in the inspector.";
    }

    /// <summary>Stands the scene's listener, the fox, in the middle of the selected music area's floor, as an edit undo takes back.</summary>
    [RelayCommand]
    public void WalkFoxHere()
    {
        if (!IsMusicAreaSelected || Selection.Selected is not { } area)
        {
            return;
        }

        if (ListenerAreas.FindListener(Scene) is not { } listener)
        {
            Warn("Nothing in the scene listens: give the music area an activator that an entity of the scene has.");
            return;
        }

        Vector3 point = ListenerAreas.FindStandingPoint(Scene, area);
        Transform transform = Scene.GetWorldTransform(listener);
        transform.Position = point;
        Scene.SetWorldTransform(listener, transform);
        string name = listener.Name.Length > 0 ? listener.Name : "The listener";
        string place = area.Name.Length > 0 ? area.Name : "the music area";
        Status = IsListening ? name + " stands in " + place + "; the music hears it there." : name + " stands in " + place + ". Listen from the fox to hear the music it asks for.";
    }

    /// <summary>Turns listening from the fox on, starting the music when it is stopped, or off, letting go of what the fox asked for.</summary>
    [RelayCommand]
    public void ToggleListening()
    {
        IsListening = !IsListening;
        if (Music is not { } music)
        {
            return;
        }

        if (!IsListening)
        {
            music.StopListening();
            return;
        }

        if (!music.Transport.IsPlaying)
        {
            music.Transport.TogglePlay();
        }
    }

    private void NotifyMusic()
    {
        OnPropertyChanged(nameof(IsMusicAreaSelected));
        OnPropertyChanged(nameof(ShowsMusicTools));
    }

    private void DrawMusicAreas(OverlayBuilder overlay)
    {
        Vector4 green = new Vector4(0.55f, 0.85f, 0.5f, 1);
        foreach (Entity area in ListenerAreas.FindAreas(Scene))
        {
            Transform transform = Scene.GetWorldTransform(area);
            Matrix4x4 matrix = ToMatrix(transform);
            Vector3 half = ListenerAreas.ReadHalfSize(area);
            overlay.AddBox(-half, half, matrix, green, 1.5f);
        }
    }
}
