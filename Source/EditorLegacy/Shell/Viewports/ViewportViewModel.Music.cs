using System.Numerics;

using Arch.Core;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Runtime.Components;

using EntityData = FlickerVoid.EngineLegacy.Runtime.Scenes.EntityData;

namespace FlickerVoid.EditorLegacy.Viewports;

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

    /// <summary>Whether the selection is a music area, which shows the music area tools under the view.</summary>
    public bool IsMusicAreaSelected => Selection.Selected is { } selected && Scene.Game.World.IsAlive(selected) && Scene.Game.World.Has<MusicArea>(selected);

    /// <summary>The music area tools show over the level with a music area picked, or while the music listens from the fox.</summary>
    public bool ShowsMusicTools => Creator is null && !IsGameView && (IsMusicAreaSelected || IsListening);

    /// <summary>Adds a music area at the camera's pivot and selects it.</summary>
    [RelayCommand]
    public void AddMusicArea()
    {
        if (Scene.ScenePath is null)
        {
            Warn("Open a scene before adding a music area: double-click one in the content browser.");
            return;
        }

        EntityData data = EntityPreset.MusicArea.Create(Scene.Game.World, Scene.Entities, Camera.Pivot);
        Entity entity = Scene.AddEntity(data);
        Selection.Select(entity);
        Status = $"Added {data.Name}. Give it the tags it asks the music for in the inspector.";
    }

    /// <summary>Stands the scene's listener, the fox, in the middle of the selected music area's floor, as an edit undo takes back.</summary>
    [RelayCommand]
    public void WalkFoxHere()
    {
        World world = Scene.Game.World;
        if (!IsMusicAreaSelected || Selection.Selected is not { } area)
        {
            return;
        }

        if (ListenerAreas.FindListener(world) is not { } listener)
        {
            Warn("Nothing in the scene listens: give the fox an Audio Listener to walk it here.");
            return;
        }

        Vector3 point = ListenerAreas.FindStandingPoint(world, area);
        Transform transform = world.Get<Transform>(listener);
        transform.Position = point;
        Scene.SetComponent(listener, transform);
        string name = world.TryGet(listener, out EntityName listenerName) ? listenerName.Value : "The listener";
        string place = world.TryGet(area, out EntityName areaName) ? areaName.Value : "the music area";
        Status = IsListening ? $"{name} stands in {place}; the music hears it there." : $"{name} stands in {place}. Listen from the fox to hear the music it asks for.";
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
}
