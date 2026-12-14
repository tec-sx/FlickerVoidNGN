using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;
using FlickerVoid.EditorLegacy.Assets.BlendSpaces;
using FlickerVoid.EditorLegacy.Assets.Clips;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// The Character Tool over a character file (the animation mockups' board 1): the Character tab's categories on its rail and their
/// cards, and the explorer of its animations, whose chosen clip the viewport plays.
/// </summary>
public sealed partial class CharacterToolViewModel : ObservableObject, IDisposable
{
    private readonly UnsavedContent _content;
    private SkeletonFile? _skeleton;
    private string? _chosenTake;

    public CharacterToolViewModel(UnsavedContent content, CharacterDocument document)
    {
        _content = content;
        Document = document;
        Name = Path.GetFileNameWithoutExtension(document.Path);
        Files = new CharacterFilesViewModel(document);
        Skinning = new CharacterSkinningViewModel(document);
        Impulses = new CharacterImpulsesViewModel(document);
        Bounds = new CharacterBoundsViewModel(document);
        Lods = new CharacterLodsViewModel(document, () => _skeleton);
        Ik = new CharacterIkViewModel(document);
        Jiggle = new CharacterJiggleViewModel(document);
        Nodes = new CharacterSetupNodes(document, Ik, Jiggle);
        JointPicker = new JointPickerViewModel(() => _skeleton);
        Parts = new CharacterPartsViewModel(document);
        Parts.PropertyChanged += HandlePartsChanged;
        string clips = FindClips(document);
        Explorer = new CharacterExplorerViewModel(content, clips);
        ClipPicker = new ClipPickerViewModel(content, clips);
        ClipPicker.PropertyChanged += HandleClipPickerChanged;
        Explorer.PropertyChanged += HandleExplorerChanged;
        document.Changed += Refresh;
        Refresh();
    }

    public CharacterDocument Document { get; }

    /// <summary>The folder of the character's clips and blend spaces: its prototype's, else Animations/ and its name.</summary>
    public static string FindClips(CharacterDocument document)
    {
        string clips = document.File.Prototype?.Clips ?? "";
        if (clips.Length > 0)
        {
            return clips;
        }

        string name = Path.GetFileNameWithoutExtension(document.Path);
        return PrototypeCharacter.GetDefaultClips(name);
    }

    /// <summary>Chooses the clip or blend space in the explorer, which plays it or opens its view; false when it isn't listed.</summary>
    public bool Show(string path)
    {
        Explorer.Filter = "";
        CharacterExplorerItem? item = Explorer.Items.FirstOrDefault(row => !row.IsFolder && row.Path == path);
        if (item is null)
        {
            return false;
        }

        ExplorerSection = CharacterExplorerSection.Animations;
        Explorer.Selected = item;
        return true;
    }

    /// <summary>The character's name, as the explorer's heading shows it: Protagonist.</summary>
    public string Name { get; }

    /// <summary>Under the name in the tab's header: the file it extends, else its own path.</summary>
    public string Subtitle
    {
        get
        {
            string extends = Document.Extends ?? "";
            if (extends.Length > 0)
            {
                return $"extends {System.IO.Path.GetFileName(extends)}";
            }

            return Document.Path;
        }
    }

    /// <summary>Beside the name in the tab's header: how many joints the character is posed with.</summary>
    public string JointCount => $"{JointNames.Count} joints";

    /// <summary>Why the body's rig could not be read, such as one an older engine baked; empty when it was read or there is none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRigProblem))]
    public partial string RigProblem { get; private set; } = "";

    public bool HasRigProblem => RigProblem.Length > 0;

    public IReadOnlyList<CharacterCategory> Categories { get; } = Enum.GetValues<CharacterCategory>();

    /// <summary>The category whose cards the tab shows; null while a part's card shows in their place.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiles), nameof(IsSkinning), nameof(IsImpulses), nameof(IsBounds), nameof(IsLods), nameof(IsIk), nameof(IsJiggle))]
    [NotifyPropertyChangedFor(nameof(PanelTitle))]
    public partial CharacterCategory? Category { get; set; } = CharacterCategory.Files;

    /// <summary>Over the panel: the category's name, or Part or Socket while one's card shows.</summary>
    public string PanelTitle
    {
        get
        {
            if (Parts.Selected is { } part)
            {
                return part.IsSocket ? "Socket" : "Part";
            }

            return Category is { } category ? CharacterCategoryNames.Find(category) : "";
        }
    }

    /// <summary>Whether the tab shows the chosen part's or socket's card in place of a category's.</summary>
    public bool ShowsPart => Parts.Selected is not null;

    public bool IsFiles => Category == CharacterCategory.Files;

    public bool IsSkinning => Category == CharacterCategory.Skinning;

    public bool IsImpulses => Category == CharacterCategory.Impulses;

    public bool IsBounds => Category == CharacterCategory.Bounds;

    public bool IsLods => Category == CharacterCategory.Lods;

    public bool IsIk => Category == CharacterCategory.Ik;

    public bool IsJiggle => Category == CharacterCategory.Jiggle;

    public CharacterFilesViewModel Files { get; }

    public CharacterSkinningViewModel Skinning { get; }

    public CharacterImpulsesViewModel Impulses { get; }

    public CharacterBoundsViewModel Bounds { get; }

    public CharacterLodsViewModel Lods { get; }

    public CharacterIkViewModel Ik { get; }

    public CharacterJiggleViewModel Jiggle { get; }

    /// <summary>The nodes of the setup played beside the tool, by the section each reads.</summary>
    public CharacterSetupNodes Nodes { get; }

    public CharacterPartsViewModel Parts { get; }

    /// <summary>The clip picker every clip field of the tool opens.</summary>
    public ClipPickerViewModel ClipPicker { get; }

    /// <summary>The joint picker every joint list of the tool opens.</summary>
    public JointPickerViewModel JointPicker { get; }

    public CharacterExplorerViewModel Explorer { get; }

    public IReadOnlyList<CharacterExplorerSection> ExplorerSections { get; } = Enum.GetValues<CharacterExplorerSection>();

    /// <summary>What the explorer lists.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnimationsShown), nameof(IsSkeletonShown), nameof(IsPartsShown))]
    public partial CharacterExplorerSection ExplorerSection { get; set; }

    public bool IsAnimationsShown => ExplorerSection == CharacterExplorerSection.Animations;

    public bool IsSkeletonShown => ExplorerSection == CharacterExplorerSection.Skeleton;

    public bool IsPartsShown => ExplorerSection == CharacterExplorerSection.Parts;

    /// <summary>The skeleton's joints as a tree, each under its parent, for the explorer's Skeleton.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CharacterExplorerItem> Joints { get; private set; } = [];

    /// <summary>The joints of the character's skeleton, which the joint lists offer; empty when it can't be read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(JointCount))]
    public partial IReadOnlyList<string> JointNames { get; private set; } = [];

    /// <summary>The Clip tab over the clip chosen in the explorer, or null.</summary>
    [ObservableProperty]
    public partial ClipToolViewModel? Clip { get; private set; }

    /// <summary>The blend space view over the blend space chosen in the explorer, or null.</summary>
    [ObservableProperty]
    public partial BlendSpaceToolViewModel? BlendSpace { get; private set; }

    partial void OnBlendSpaceChanged(BlendSpaceToolViewModel? oldValue, BlendSpaceToolViewModel? newValue) => oldValue?.Dispose();

    /// <summary>The setup chosen in the explorer, whose machine the editor shows beside the character playing it; null for none.</summary>
    [ObservableProperty]
    public partial string? SetupPath { get; private set; }

    /// <summary>Lets go of the blend space view open in the tool.</summary>
    public void Dispose() => BlendSpace = null;

    /// <summary>The playback dock over the chosen clip, or null.</summary>
    [ObservableProperty]
    public partial ClipDockViewModel? ClipDock { get; private set; }

    /// <summary>Why the chosen clip can't be shown, or empty.</summary>
    [ObservableProperty]
    public partial string ClipProblem { get; private set; } = "";

    /// <summary>The clip the viewport plays, or null.</summary>
    [ObservableProperty]
    public partial string? PlayingClip { get; private set; }

    /// <summary>The take of the model that clip plays, or null for the model's first.</summary>
    [ObservableProperty]
    public partial string? PlayingTake { get; private set; }

    /// <summary>Whether the take playing is one the clip picker previews, not the explorer's clip.</summary>
    public bool IsPreviewingTake => !string.Equals(PlayingTake, _chosenTake, StringComparison.Ordinal);

    [RelayCommand]
    private void ChooseCategory(CharacterCategory category) => Category = category;

    private void Refresh()
    {
        _skeleton = FindSkeleton();
        // Kept while the skeleton names the same joints, so the lists offering them keep their choices.
        List<string> names = [.. _skeleton?.Joints.Select(static joint => joint.Name) ?? []];
        if (!names.SequenceEqual(JointNames))
        {
            JointNames = names;
        }
        Joints = ListJoints(_skeleton);
        OnPropertyChanged(nameof(Subtitle));
        JointPicker.Refresh();
        Files.Refresh();
        Skinning.Refresh();
        Impulses.Refresh();
        Bounds.Refresh();
        Lods.Refresh();
        Ik.Refresh();
        Jiggle.Refresh();
        Parts.Refresh();
    }

    partial void OnCategoryChanged(CharacterCategory? value)
    {
        if (value is not null)
        {
            Parts.Selected = null;
        }
    }

    private void HandlePartsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CharacterPartsViewModel.Selected))
        {
            return;
        }

        if (Parts.Selected is not null)
        {
            Category = null;
        }
        else if (Category is null)
        {
            Category = CharacterCategory.Files;
        }

        OnPropertyChanged(nameof(ShowsPart));
        OnPropertyChanged(nameof(PanelTitle));
    }

    private void HandleExplorerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CharacterExplorerViewModel.Selected))
        {
            return;
        }

        if (Explorer.Selected is not { IsFolder: false } item)
        {
            return;
        }

        if (item.Path.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            SetupPath = null;
            OpenBlendSpace(item.Path);
            return;
        }

        if (item.Path.EndsWith(PoseGraphFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            Clip = null;
            ClipDock = null;
            BlendSpace = null;
            ClipProblem = "";
            SetupPath = item.Path;
            return;
        }

        if (!item.Path.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        SetupPath = null;
        BlendSpace = null;
        PlayingClip = item.Path;
        _chosenTake = ReadTake(item.Path);
        PlayingTake = _chosenTake;
        try
        {
            ClipToolViewModel clip = new(_content, item.Path);
            Clip = clip;
            ClipDock = new ClipDockViewModel(clip, () => MakeCompression(clip)) { IsLooping = clip.Loop };
            ClipProblem = "";
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            Clip = null;
            ClipDock = null;
            ClipProblem = exception.Message;
        }
    }

    /// <summary>Opens the blend space's view in place of the clip's tab and dock.</summary>
    private void OpenBlendSpace(string path)
    {
        Clip = null;
        ClipDock = null;
        try
        {
            BlendSpace = new BlendSpaceToolViewModel(_content, path);
            ClipProblem = "";
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            BlendSpace = null;
            ClipProblem = exception.Message;
        }
    }

    private static List<CharacterExplorerItem> ListJoints(SkeletonFile? skeleton)
    {
        List<CharacterExplorerItem> joints = [];
        if (skeleton is null)
        {
            return joints;
        }

        Dictionary<string, int> depths = [];
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            int depth = 0;
            if (joint.Parent is { } parent && depths.TryGetValue(parent, out int parentDepth))
            {
                depth = parentDepth + 1;
            }

            depths[joint.Name] = depth;
            joints.Add(new CharacterExplorerItem(joint.Name, joint.Name, IsFolder: false, depth, "Bone", ""));
        }

        return joints;
    }

    /// <summary>The skeleton the character is posed on: the one it names, else the one its body's import settings name, else one made from the body's rig.</summary>
    private SkeletonFile? FindSkeleton()
    {
        RigProblem = "";
        string named = Document.File.Skeleton;
        if (named.Length > 0)
        {
            return ReadSkeleton(named);
        }

        string body = Document.File.FindBody();
        if (body.Length == 0 || ReadRig(body) is not { } rig)
        {
            return null;
        }

        if (rig.Skeleton.Length > 0)
        {
            return ReadSkeleton(rig.Skeleton);
        }

        return MakeSkeleton(rig);
    }

    private Rig? ReadRig(string model)
    {
        string path = Rig.GetPath(model);
        string fullPath = _content.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(fullPath);
            return RigFile.Read(stream);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or EndOfStreamException)
        {
            RigProblem = $"{path}: {exception.Message}";
            return null;
        }
    }

    private static SkeletonFile MakeSkeleton(Rig rig)
    {
        SkeletonFile skeleton = new();
        for (int joint = 0; joint < rig.JointCount; joint++)
        {
            int parent = rig.Parents[joint];
            JointTransform rest = rig.Rest[joint];
            string? parentName = null;
            if (parent >= 0)
            {
                parentName = rig.Names[parent];
            }

            skeleton.Joints.Add(new SkeletonFileJoint
            {
                Name = rig.Names[joint],
                Parent = parentName,
                Rotation = rest.Rotation,
                Translation = rest.Translation,
                Scale = rest.Scale,
            });
        }

        return skeleton;
    }

    private SkeletonFile? ReadSkeleton(string skeleton)
    {
        if (skeleton.Length == 0)
        {
            return null;
        }

        try
        {
            return _content.Load(skeleton, AnimationJsonContext.Default.SkeletonFile);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Plays the clip under the clip picker's pointer while its preview is on, and the explorer's clip again after.</summary>
    private void HandleClipPickerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ClipPickerViewModel.Hovered) or nameof(ClipPickerViewModel.Preview)))
        {
            return;
        }

        if (ClipPicker is { Preview: true, Hovered: { IsBlend: false } row })
        {
            PlayingTake = ReadTake(row.Path);
            return;
        }

        PlayingTake = _chosenTake;
    }

    /// <summary>The Compression tab over the clip, compressing its source take as the builder reads it.</summary>
    private ClipCompressionViewModel MakeCompression(ClipToolViewModel clip)
    {
        Func<string, IReadOnlyCollection<string>> masks = ClipSource.ReadMasks(_content, clip.Document.File);
        return new ClipCompressionViewModel(_content, clip, () => ClipSource.Read(_content, clip.Document.File), masks);
    }

    private string? ReadTake(string clip)
    {
        try
        {
            ClipFile file = _content.Load(clip, AnimationJsonContext.Default.ClipFile);
            int hash = file.Source.IndexOf('#', StringComparison.Ordinal);
            if (hash < 0)
            {
                return null;
            }

            return file.Source[(hash + 1)..];
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
