using System.ComponentModel;

using Arch.Core;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Assets.BlendSpaces;
using FlickerVoid.EditorLegacy.Assets.Blender;
using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EditorLegacy.Assets.Clips;
using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EditorLegacy.Core.Creators;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EditorLegacy;

public sealed partial class MainWindowViewModel
{
    private ClipDockViewModel? _watchedClipDock;
    private ClipCompressionViewModel? _watchedCompression;
    private ClipCompareViewModel? _watchedCompare;

    /// <summary>The Character Tool while a character is made, else null.</summary>
    [ObservableProperty]
    public partial CharacterToolViewModel? Character { get; private set; }

    /// <summary>Whether the outliner's creator tab shows the character's explorer rather than a creation's parts.</summary>
    public bool ShowsCharacterExplorer => Character is not null;

    /// <summary>The outliner's creator tab's title: the character's name in the Character Tool, else Parts.</summary>
    public string PartsTitle => Character?.Name ?? "Parts";

    partial void OnCharacterChanged(CharacterToolViewModel? oldValue, CharacterToolViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= HandleCharacterChanged;
            oldValue.Dispose();
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += HandleCharacterChanged;
        }

        OnPropertyChanged(nameof(ShowsCharacterExplorer));
        OnPropertyChanged(nameof(PartsTitle));
        OnPropertyChanged(nameof(CreatorIcon));
    }

    /// <summary>
    /// Makes the character opened in the content drawer alone in the viewport (board 1): its body at the origin, the level set aside,
    /// the Character tab in the context panel and its explorer in the outliner's place.
    /// </summary>
    private void OpenCharacter(string path)
    {
        CharacterDocument document;
        try
        {
            document = new CharacterDocument(_content, path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = $"Can't open {path}: {exception.Message}";
            return;
        }

        Viewport.LeaveCreator();
        _characterMotion?.Dispose();
        _characterMotion = new CharacterMotionPreview(Viewport.Scene);
        CharacterToolViewModel tool = new(_content, document);
        MeshRenderer body = new() { Mesh = FindBody(document.File) };
        UndoHistory history = _content.GetHistory(path);
        CreatorMode creator = CreatorMode.Alone(Viewport.Scene, Viewport.Camera, body, history, SaveCharacter);
        _characterEdited = null;
        _characterFiles.Clear();
        _characterFiles.Add(path);
        World world = Viewport.Scene.Game.World;
        world.Add(creator.Root, new MeshAnimator());
        Viewport.EnterCreator(creator, path);
        Character = tool;
        document.Changed += ShowCharacterBody;
        document.Changed += PoseAtClipTime;
        Viewport.ShowCharacter(() => tool.Document.File, ReadPlantedFeet, () => ClipDock?.Time ?? 0, FocusCharacterOverlay);
        Viewport.CharacterHovered -= LightCharacter;
        Viewport.CharacterHovered += LightCharacter;
        tool.Nodes.LitChanged += LightCharacterSetupNodes;
        ShowContext(CharacterTab);
        OutlinerTab = PartsTab;
        Viewport.Status = $"Making {path}. Escape goes back to the level.";
    }

    /// <summary>
    /// Opens a clip or blend space in the Character Tool of the character whose clips folder holds it, chosen and playing; the tool
    /// already open keeps its character when the file is among its clips.
    /// </summary>
    private void OpenAnimation(string path)
    {
        if (Character is { } open && open.Show(path))
        {
            return;
        }

        if (CharacterFinder.FindFor(_content, path) is not { } character)
        {
            Viewport.Status = $"No character's clips folder holds {path}.";
            return;
        }

        OpenCharacter(character);
        Character?.Show(path);
    }

    /// <summary>Draws the character's body as its file names it now, after an edit, undo or change on disk of its parts.</summary>
    private void ShowCharacterBody()
    {
        if (Character is not { } tool || Viewport.Creator is not { } creator)
        {
            return;
        }

        World world = Viewport.Scene.Game.World;
        Entity root = creator.Root;
        string mesh = FindBody(tool.Document.File);
        if (!world.Has<MeshRenderer>(root) || world.Get<MeshRenderer>(root).Mesh == mesh)
        {
            return;
        }

        MeshRenderer body = world.Get<MeshRenderer>(root);
        body.Mesh = mesh;
        world.Set(root, body);
    }

    /// <summary>Saves every file edited in the Character Tool: the character, its clips, blend spaces and presets.</summary>
    private bool SaveCharacter()
    {
        foreach (string path in _characterFiles)
        {
            if (_content.IsUnsaved(path))
            {
                _content.Save(path);
            }
        }

        return true;
    }

    /// <summary>Whether a file edited in the Character Tool has unsaved edits, as the breadcrumb's dot shows.</summary>
    private bool IsCharacterUnsaved()
    {
        if (Character is null)
        {
            return false;
        }

        foreach (string path in _characterFiles)
        {
            if (_content.IsUnsaved(path))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Notes an edit of a file the Character Tool shows, so Ctrl+Z undoes it, Ctrl+S saves it and the breadcrumb's dot shows it;
    /// a change on disk or a discard is no edit.
    /// </summary>
    private void FollowCharacterEdit(string fullPath)
    {
        if (Character is not { } tool)
        {
            return;
        }

        string?[] shown = [tool.Document.Path, tool.Clip?.Path, tool.BlendSpace?.Path, ClipDock?.Compression?.Preset?.Path, tool.SetupPath];
        foreach (string? path in shown)
        {
            if (path is not { Length: > 0 } || !IsPath(path, fullPath) || !_content.IsUnsaved(path))
            {
                continue;
            }

            _characterFiles.Add(path);
            if (_characterEdited != path)
            {
                _characterEdited = path;
                WatchHistory();
            }

            OnPropertyChanged(nameof(IsCreatorUnsaved));
            return;
        }
    }

    /// <summary>The mesh of the character's first skin, which the viewport draws; empty when it has none.</summary>
    private static string FindBody(CharacterFile file) => CharacterFilesViewModel.FindBody(file);

    /// <summary>Opens the character's body in Blender, whose saves come back over it, and says what happened.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenCharacterInBlender()
    {
        if (Character?.Files.Body is not { Length: > 0 } body)
        {
            return;
        }

        BlenderLauncher launcher = new();
        BlenderRoundTrip blender = new(_content, launcher, BlenderLocator.Find);
        Viewport.Status = blender.OpenModel(body);
    }

    /// <summary>Copies the character's body, its skin, rig and takes, to the file chosen, and says so.</summary>
    public void ExportCharacter(string target)
    {
        if (Character?.Files.Body is not { Length: > 0 } body)
        {
            return;
        }

        string source = _content.GetSourcePath(body);
        try
        {
            File.Copy(source, target, overwrite: true);
            Viewport.Status = $"Exported {body} to {target}";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Viewport.Status = $"Can't export {body}: {exception.Message}";
        }
    }

    /// <summary>The feet the clip in the dock has planted at its time; none without a clip.</summary>
    private CharacterFeetPlanted ReadPlantedFeet()
    {
        if (ClipDock is not { } dock)
        {
            return default;
        }

        return new CharacterFeetPlanted(dock.IsPlanted("Left"), dock.IsPlanted("Right"));
    }

    private void LeaveCharacter()
    {
        if (Character is null)
        {
            return;
        }

        StopCharacterSetup();
        Character = null;
        _characterEdited = null;
        _characterFiles.Clear();
        _characterMotion?.Dispose();
        _characterMotion = null;
        ShowBlendSpace();
        Viewport.HideCharacter();
        WatchClipDock();
        HideContext(PresetTab);
        HideContext(ClipTab);
        HideContext(BlendSpaceTab);
        OnPropertyChanged(nameof(HasBlendSpace));
        HideContext(CharacterTab);
    }

    /// <summary>Shows the character again when an undo, a discard or a change on disk put other contents in its file.</summary>
    private void ShowCharacter(string fullPath)
    {
        if (Character is not { } tool)
        {
            return;
        }

        if (tool.Clip is { } clip && IsPath(clip.Path, fullPath))
        {
            ReloadClip(clip);
            return;
        }

        if (ClipDock?.Compression?.Preset is { Path.Length: > 0 } preset && IsPath(preset.Path, fullPath))
        {
            ReloadPreset(preset);
            return;
        }

        if (tool.BlendSpace is { } space && IsPath(space.Path, fullPath))
        {
            ReloadBlendSpace(space);
            return;
        }

        // A clip or blend space made, built or taken away shows in the explorer and the picker.
        bool listed = fullPath.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase)
            || fullPath.EndsWith(ClipFile.Extension + AnimationLibrary.BuiltClipSuffix, StringComparison.OrdinalIgnoreCase)
            || fullPath.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase);
        if (listed)
        {
            tool.Explorer.Refresh();
            tool.ClipPicker.Refresh();
            return;
        }

        if (!IsPath(tool.Document.Path, fullPath))
        {
            return;
        }

        try
        {
            tool.Document.Reload();
        }
        catch (InvalidDataException exception)
        {
            Viewport.Status = $"Can't read {tool.Document.Path}: {exception.Message}";
        }
    }

    /// <summary>Whether the viewport's left half shows the blend space chosen in the Character Tool's explorer.</summary>
    public bool HasBlendSpace => Character?.BlendSpace is not null;

    private BlendSpaceToolViewModel? _watchedBlendSpace;

    /// <summary>The files edited in the Character Tool since it opened, which Ctrl+S saves together.</summary>
    private readonly HashSet<string> _characterFiles = new(StringComparer.Ordinal);

    /// <summary>Plays the dock's take through the character's jiggle chains as edited while the Character Tool is open.</summary>
    private CharacterMotionPreview? _characterMotion;

    /// <summary>The file edited last in the Character Tool, whose history Ctrl+Z works on; null before an edit.</summary>
    private string? _characterEdited;
    private BlendSpacePhasesViewModel? _watchedPhases;

    /// <summary>Shows the blend space's graph and tab, and has the character play it at the cursor; or takes them away.</summary>
    private void ShowBlendSpace()
    {
        if (_watchedBlendSpace is { } old)
        {
            old.PropertyChanged -= HandleBlendSpaceChanged;
        }

        if (_watchedPhases is { } oldPhases)
        {
            oldPhases.PropertyChanged -= HandlePhasesChanged;
        }

        _watchedBlendSpace = Character?.BlendSpace;
        _watchedPhases = _watchedBlendSpace?.PhaseDock;
        Viewport.IsBesideGraph = _watchedBlendSpace is not null || HasCharacterSetup;
        OnPropertyChanged(nameof(HasBlendSpace));
        OnPropertyChanged(nameof(PhaseDock));
        OnPropertyChanged(nameof(NeedsFrames));
        if (_watchedBlendSpace is not { } space)
        {
            HideContext(BlendSpaceTab);
            PlayBlendSpace(null);
            return;
        }

        space.PropertyChanged += HandleBlendSpaceChanged;
        space.PhaseDock.PropertyChanged += HandlePhasesChanged;
        HideContext(ClipTab);
        ShowContext(BlendSpaceTab);
        PlayBlendSpace(space);
    }

    private void HandleBlendSpaceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BlendSpaceToolViewModel.Cursor) or nameof(BlendSpaceToolViewModel.Revision))
        {
            PlayBlendSpace(_watchedBlendSpace);
        }
    }

    /// <summary>Holds the character at the Phases dock's phase, and asks for frames while the dock plays.</summary>
    private void HandlePhasesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BlendSpacePhasesViewModel.IsPlaying))
        {
            OnPropertyChanged(nameof(NeedsFrames));
        }

        if (e.PropertyName == nameof(BlendSpacePhasesViewModel.Phase))
        {
            PoseAtPhase();
        }
    }

    /// <summary>Puts the blend space playing on the character at the Phases dock's phase.</summary>
    private void PoseAtPhase()
    {
        if (Viewport.Creator is not { } creator || PhaseDock is not { } dock)
        {
            return;
        }

        PoseGraphInstance? instance = Viewport.Scene.FindAnimation(creator.Root);
        instance?.SetPhase(Animator.FullBody, (float)dock.Phase);
    }

    /// <summary>
    /// Plays the blend space on the character with the cursor's values as its parameters, held still at the Phases dock's phase,
    /// which moves it on; null goes back to its take.
    /// </summary>
    private void PlayBlendSpace(BlendSpaceToolViewModel? space)
    {
        if (Viewport.Creator is not { } creator)
        {
            return;
        }

        World world = Viewport.Scene.Game.World;
        Entity root = creator.Root;
        if (space is null || space.Problem.Length > 0)
        {
            if (world.Has<Animator>(root))
            {
                world.Remove<Animator>(root);
            }

            return;
        }

        AnimationParameters parameters = new();
        for (int axis = 0; axis < Math.Min(space.Axes.Count, 2); axis++)
        {
            float value = axis == 0 ? space.Cursor.X : space.Cursor.Y;
            parameters.Values[space.Axes[axis].Name] = value;
        }

        // The same blend space takes the cursor's values; another is played anew.
        if (world.Has<Animator>(root) && world.Get<Animator>(root).Plays.GetValueOrDefault(Animator.FullBody) == space.Path)
        {
            world.Set(root, parameters);
            PoseAtPhase();
            return;
        }

        if (world.Has<Animator>(root))
        {
            world.Remove<Animator>(root);
        }

        Animator animator = new() { MeasureMotion = false, Speed = 0 };
        animator.Plays[Animator.FullBody] = space.Path;
        world.Add(root, animator, parameters);
        PoseAtPhase();
    }

    /// <summary>The playback dock under the viewport while the Character Tool has a clip chosen, or null.</summary>
    public ClipDockViewModel? ClipDock => Character?.ClipDock;

    public bool HasClipDock => ClipDock is not null;

    /// <summary>Whether the window's frames are wanted: the music editor's preview runs, or the clip dock plays.</summary>
    public bool NeedsFrames => HasMusic || ClipDock is { IsPlaying: true } || PhaseDock is { IsPlaying: true } || HasCharacterSetup;

    /// <summary>The Phases dock under the blend space chosen in the Character Tool's explorer, or null.</summary>
    public BlendSpacePhasesViewModel? PhaseDock => Character?.BlendSpace?.PhaseDock;

    /// <summary>The playback dock's height, until its top line is dragged.</summary>
    [ObservableProperty]
    public partial double ClipDockHeight { get; set; } = 236;

    /// <summary>Plays the clip dock or the Phases dock a frame, and the character in the viewport with it.</summary>
    public void TickClip(TimeSpan elapsed)
    {
        ClipDock?.Tick(elapsed);
        if (PhaseDock is { } phases)
        {
            phases.Tick(elapsed);

            // Held each frame, as the character's animation is made anew when a clip it plays is built again.
            PoseAtPhase();
        }
    }

    private void WatchClipDock()
    {
        if (_watchedClipDock is { } old)
        {
            old.PropertyChanged -= HandleClipDockChanged;
        }

        _watchedClipDock = ClipDock;
        if (_watchedClipDock is { } dock)
        {
            dock.PropertyChanged += HandleClipDockChanged;
            dock.TogglePlay();
        }

        OnPropertyChanged(nameof(ClipDock));
        OnPropertyChanged(nameof(HasClipDock));
        OnPropertyChanged(nameof(NeedsFrames));
        PoseAtClipTime();
        WatchCompression();
    }

    /// <summary>Follows the dock's Compression tab, whose chosen preset the Preset tab shows.</summary>
    private void WatchCompression()
    {
        if (_watchedCompression is { } old)
        {
            old.PropertyChanged -= HandleCompressionChanged;
        }

        _watchedCompression = ClipDock?.Compression;
        if (_watchedCompression is { } compression)
        {
            compression.PropertyChanged += HandleCompressionChanged;
        }

        if (_watchedCompare is { } oldCompare)
        {
            oldCompare.PropertyChanged -= HandleCompareChanged;
        }

        _watchedCompare = _watchedCompression?.Compare;
        if (_watchedCompare is { } compare)
        {
            compare.PropertyChanged += HandleCompareChanged;
        }

        ShowPreset();
        ShowCompare();
    }

    private void HandleCompareChanged(object? sender, PropertyChangedEventArgs e) => ShowCompare();

    /// <summary>Shows the twin beside the character while the Compression tab compares two presets, each side posed at the dock's time.</summary>
    private void ShowCompare()
    {
        if (ClipDock is { ShowsCompression: true, Compression.Compare: { IsOn: true } compare })
        {
            Viewport.ShowCompare(compare);
        }
        else
        {
            Viewport.HideCompare();
        }

        PoseAtClipTime();
    }

    private void HandleCompressionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ClipCompressionViewModel.Preset))
        {
            ShowPreset();
        }
    }

    /// <summary>Shows the Preset tab in front while the dock's Compression tab shows a preset, and takes it away otherwise.</summary>
    private void ShowPreset()
    {
        OnPropertyChanged(nameof(Compression));
        bool shows = ClipDock is { ShowsCompression: true, Compression.Preset: not null };
        if (!shows)
        {
            HideContext(PresetTab);
            return;
        }

        if (!ShowsPreset)
        {
            ShowContext(PresetTab);
        }
    }

    /// <summary>The clip dock's Compression tab, which the Preset tab shows the chosen preset of; null before it shows.</summary>
    public ClipCompressionViewModel? Compression => ClipDock?.Compression;

    private void ReloadBlendSpace(BlendSpaceToolViewModel space)
    {
        try
        {
            space.Reload();
        }
        catch (InvalidDataException exception)
        {
            Viewport.Status = $"Can't read {space.Path}: {exception.Message}";
        }
    }

    private void ReloadPreset(CompressionPresetViewModel preset)
    {
        try
        {
            preset.Reload();
        }
        catch (InvalidDataException exception)
        {
            Viewport.Status = $"Can't read {preset.Path}: {exception.Message}";
        }
    }

    private void HandleClipDockChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ClipDockViewModel.Time))
        {
            PoseAtClipTime();
        }
        else if (e.PropertyName == nameof(ClipDockViewModel.IsPlaying))
        {
            OnPropertyChanged(nameof(NeedsFrames));
            PoseAtClipTime();
        }
        else if (e.PropertyName is nameof(ClipDockViewModel.ShowsCompression) or nameof(ClipDockViewModel.Compression))
        {
            WatchCompression();
        }
    }

    /// <summary>Holds the character in the viewport at the dock's time of the clip's take.</summary>
    private void PoseAtClipTime()
    {
        // A take the picker previews plays on until the pointer leaves it.
        if (Character is not { } tool || ClipDock is not { } dock || Viewport.Creator is not { } creator || tool.IsPreviewingTake)
        {
            return;
        }

        World world = Viewport.Scene.Game.World;
        Clip? left = Viewport.Compare?.LeftClip;
        Viewport.PoseTwin(tool.PlayingTake, (float)dock.Time);

        // The jiggle chains swing as the take plays (board 3), but not in a compare, whose sides show the takes as they are.
        string body = FindBody(tool.Document.File);
        if (left is null && _characterMotion is { } motion
            && motion.Play(creator.Root, tool.Document.Path, tool.Document.File, body, tool.PlayingTake, (float)dock.Time, dock.IsPlaying))
        {
            return;
        }

        MeshAnimator animator = new() { Animation = tool.PlayingTake, Clip = left, Time = (float)dock.Time, Speed = 0 };
        world.Set(creator.Root, animator);
    }

    private void ShowClip()
    {
        if (Character?.Clip is null)
        {
            HideContext(ClipTab);
            return;
        }

        ShowContext(ClipTab);
    }

    private void ReloadClip(ClipToolViewModel clip)
    {
        try
        {
            clip.Document.Reload();
        }
        catch (InvalidDataException exception)
        {
            Viewport.Status = $"Can't read {clip.Path}: {exception.Message}";
        }
    }

    /// <summary>Plays the clip chosen in the explorer on the character in the viewport, and shows its Clip tab.</summary>
    /// <summary>Gives the overlay what the open panel chose: the look, feet and limb with the IK panel, the chain with the Jiggle panel.</summary>
    private void FocusCharacterOverlay(CharacterOverlay overlay)
    {
        CharacterToolViewModel? tool = Character;
        bool ik = tool?.IsIk == true;
        bool jiggle = tool?.IsJiggle == true;
        overlay.ShowsLook = ik && overlay.ShowsIkTargets;
        overlay.ChosenLimb = ik ? tool?.Ik.SelectedLimb?.Name : null;
        overlay.ChosenChain = jiggle ? tool?.Jiggle.Selected?.Name : null;
        overlay.Light = tool?.Nodes.Lit;
    }

    /// <summary>Lights what the pointer is over, in the setup's graph, on the Character tab and on the bones alike.</summary>
    private void LightCharacter(CharacterLight? light) => Character?.Nodes.Light(light);

    /// <summary>Shows what the IK or the Jiggle panel edits over the character as the panel opens (boards 2 and 3).</summary>
    private void ShowPanelOverlay(CharacterToolViewModel tool)
    {
        CharacterOverlay overlay = Viewport.CharacterOverlay;
        if (tool.IsIk)
        {
            overlay.ShowsIkTargets = true;
            overlay.ShowsJiggle = false;
        }
        else if (tool.IsJiggle)
        {
            overlay.ShowsJiggle = true;
            overlay.ShowsIkTargets = false;
        }
    }

    private void HandleCharacterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CharacterToolViewModel.Category) && Character is { } shown)
        {
            ShowPanelOverlay(shown);
            return;
        }

        if (e.PropertyName == nameof(CharacterToolViewModel.Clip))
        {
            ShowClip();
            return;
        }

        if (e.PropertyName == nameof(CharacterToolViewModel.ClipDock))
        {
            WatchClipDock();
            return;
        }

        if (e.PropertyName == nameof(CharacterToolViewModel.BlendSpace))
        {
            ShowBlendSpace();
            return;
        }

        if (e.PropertyName == nameof(CharacterToolViewModel.SetupPath))
        {
            ShowCharacterSetup();
            return;
        }

        if (e.PropertyName != nameof(CharacterToolViewModel.PlayingTake) || Character is not { } tool || Viewport.Creator is not { } creator)
        {
            return;
        }

        // The explorer's clip or blend space again after a preview: the character goes back to the dock's time or the blend space.
        World world = Viewport.Scene.Game.World;
        if (!tool.IsPreviewingTake && _watchedBlendSpace is { } space)
        {
            PlayBlendSpace(space);
            return;
        }

        if (!tool.IsPreviewingTake && ClipDock is not null)
        {
            PoseAtClipTime();
            return;
        }

        // A blend space playing would hide the take previewed.
        if (world.Has<Animator>(creator.Root))
        {
            world.Remove<Animator>(creator.Root);
        }

        MeshAnimator animator = new() { Animation = tool.PlayingTake };
        world.Set(creator.Root, animator);
    }
}
