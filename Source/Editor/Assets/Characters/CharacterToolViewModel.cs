using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Assets.Characters.Prototypes;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Serialization;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// The Character Tool over a character file (the animation mockups' board 1): the Character tab's categories on its rail and their
/// cards, and the explorer of its animations, whose chosen clip the viewport plays.
/// </summary>
public sealed partial class CharacterToolViewModel : ObservableObject
{
    private readonly UnsavedContent _content;
    private SkeletonFile? _skeleton;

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
        string clips = document.File.Prototype?.Clips ?? "";
        if (clips.Length == 0)
        {
            clips = PrototypeCharacter.GetDefaultClips(Name);
        }

        Explorer = new CharacterExplorerViewModel(content, clips);
        Explorer.PropertyChanged += HandleExplorerChanged;
        document.Changed += Refresh;
        Refresh();
    }

    public CharacterDocument Document { get; }

    /// <summary>The character's name, as the explorer's heading shows it: Protagonist.</summary>
    public string Name { get; }

    public IReadOnlyList<CharacterCategory> Categories { get; } = Enum.GetValues<CharacterCategory>();

    /// <summary>The category whose cards the tab shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiles), nameof(IsSkinning), nameof(IsImpulses), nameof(IsBounds), nameof(IsLods), nameof(IsIk), nameof(IsJiggle))]
    public partial CharacterCategory Category { get; set; } = CharacterCategory.Files;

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

    public CharacterExplorerViewModel Explorer { get; }

    /// <summary>The joints of the character's skeleton, which the joint lists offer; empty when it can't be read.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> JointNames { get; private set; } = [];

    /// <summary>The clip the viewport plays, or null.</summary>
    [ObservableProperty]
    public partial string? PlayingClip { get; private set; }

    /// <summary>The take of the model that clip plays, or null for the model's first.</summary>
    [ObservableProperty]
    public partial string? PlayingTake { get; private set; }

    [RelayCommand]
    private void ChooseCategory(CharacterCategory category) => Category = category;

    private void Refresh()
    {
        _skeleton = ReadSkeleton(Document.File.Skeleton);
        JointNames = [.. _skeleton?.Joints.Select(static joint => joint.Name) ?? []];
        Files.Refresh();
        Skinning.Refresh();
        Impulses.Refresh();
        Bounds.Refresh();
        Lods.Refresh();
        Ik.Refresh();
        Jiggle.Refresh();
    }

    private void HandleExplorerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CharacterExplorerViewModel.Selected))
        {
            return;
        }

        if (Explorer.Selected is not { IsFolder: false } item || !item.Path.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        PlayingClip = item.Path;
        PlayingTake = ReadTake(item.Path);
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
