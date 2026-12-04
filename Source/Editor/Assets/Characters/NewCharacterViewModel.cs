using System.Collections.ObjectModel;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Assets.Characters.Prototypes;
using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Serialization;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Runtime.Content;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// The New character popover (board 16): a kind (Humanoid, Quadruped or Volant) with its settings, a preview of the generated body
/// playing one of its takes, the takes to make and the folder their clips go in; Create writes the character as
/// <see cref="PrototypeCharacter"/> makes it. Each kind keeps its own settings while another is shown.
/// </summary>
public sealed partial class NewCharacterViewModel : ObservableObject
{
    private const float Margin = 0.08f;

    private readonly IContentManager _content;
    private readonly string _folder;
    private readonly Dictionary<PrototypeKind, CharacterPrototype> _settings = new()
    {
        [PrototypeKind.Humanoid] = new CharacterPrototype { Kind = PrototypeKind.Humanoid, Height = 1.78f, Weight = 74 },
        [PrototypeKind.Quadruped] = new CharacterPrototype { Kind = PrototypeKind.Quadruped, Size = 1, Height = 0.55f, TailSegments = 5 },
        [PrototypeKind.Volant] = new CharacterPrototype { Kind = PrototypeKind.Volant, Size = 1, WingSpan = 1.6f, TailSegments = 5 },
    };

    private readonly Dictionary<PrototypeKind, HashSet<string>> _skipped = new()
    {
        [PrototypeKind.Humanoid] = [],
        [PrototypeKind.Quadruped] = [],
        [PrototypeKind.Volant] = [],
    };

    private PrototypeBody _body = null!;
    private IReadOnlyList<PrototypeTake> _takes = [];
    private bool _nameEdited;
    private bool _clipsEdited;
    private bool _naming = true;
    private float _time;
    private Vector2 _low;
    private float _scale = 1;

    public NewCharacterViewModel(IContentManager content, string folder)
    {
        _content = content;
        _folder = folder;
        FolderName = GetName(folder);
        Name = "";
        ClipsIn = "";
        SetName("New Humanoid");
        Make();
    }

    /// <summary>Raised once as the popover closes, with the new character file's path, or null when cancelled.</summary>
    public event Action<string?>? Closed;

    /// <summary>The folder's name the header shows: New character in Characters.</summary>
    public string FolderName { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHumanoid), nameof(IsQuadruped), nameof(IsVolant), nameof(KindName))]
    public partial PrototypeKind Kind { get; private set; }

    public bool IsHumanoid => Kind == PrototypeKind.Humanoid;

    public bool IsQuadruped => Kind == PrototypeKind.Quadruped;

    public bool IsVolant => Kind == PrototypeKind.Volant;

    public string KindName => Kind.ToString();

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string ClipsIn { get; set; }

    public CharacterPrototype Settings => _settings[Kind];

    public bool IsFemale
    {
        get => Settings.Gender == PrototypeGender.Female;
        set => Change(() => Settings.Gender = value ? PrototypeGender.Female : PrototypeGender.Male);
    }

    public float Height
    {
        get => Settings.Height;
        set => Change(() => Settings.Height = Math.Clamp(value, 0.1f, 20));
    }

    public float Weight
    {
        get => Settings.Weight;
        set => Change(() => Settings.Weight = Math.Clamp(value, 10, 1000));
    }

    public float Size
    {
        get => Settings.Size;
        set => Change(() => Settings.Size = Math.Clamp(value, 0.05f, 20));
    }

    public bool Tail
    {
        get => Settings.Tail;
        set => Change(() => Settings.Tail = value);
    }

    public int TailSegments
    {
        get => Settings.TailSegments;
        set => Change(() => Settings.TailSegments = Math.Clamp(value, 1, 12));
    }

    public float WingSpan
    {
        get => Settings.WingSpan;
        set => Change(() => Settings.WingSpan = Math.Clamp(value, 0.1f, 50));
    }

    public bool HasFourLegs
    {
        get => Settings.Legs >= 4;
        set => Change(() => Settings.Legs = value ? 4 : 2);
    }

    /// <summary>The generated takes, each made or left out.</summary>
    public ObservableCollection<NewCharacterTakeRow> Takes { get; } = [];

    public int TakeCount => Takes.Count(static take => take.IsIncluded);

    /// <summary>The skeleton the character is posed on and how many joints its body has: Humanoid, 89 joints.</summary>
    public string SkeletonSummary => $"{Kind}, {_body.JointCount} joints";

    public string JointCount => $"{_body.JointCount} joints";

    /// <summary>The take the preview plays.</summary>
    [ObservableProperty]
    public partial NewCharacterTakeRow? PreviewTake { get; set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; set; } = true;

    /// <summary>The body as the preview draws it now, its bones from 0 to 1 across and down, framed to the whole take.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SketchBone> Sketch { get; private set; } = [];

    /// <summary>Shows the kind's settings and body.</summary>
    [RelayCommand]
    public void ChooseKind(PrototypeKind kind)
    {
        if (Kind == kind)
        {
            return;
        }

        Kind = kind;
        if (!_nameEdited)
        {
            SetName($"New {kind}");
        }

        OnPropertyChanged(nameof(Settings));
        Make();
    }

    /// <summary>Plays the preview on by the seconds while it plays.</summary>
    public void Tick(float seconds)
    {
        if (IsPlaying)
        {
            _time += seconds;
        }

        Draw();
    }

    [RelayCommand]
    public void TogglePlaying() => IsPlaying = !IsPlaying;

    /// <summary>Writes the character with the takes chosen and closes, telling <see cref="Closed"/> its file's path.</summary>
    [RelayCommand]
    public void Create()
    {
        CharacterPrototype settings = Settings;
        settings.Skipped = [.. _skipped[Kind]];
        settings.Clips = ClipsIn.Trim().Trim('/');
        string name = FindFreeName(Name.Trim());
        string path = PrototypeCharacter.Create(_content, _folder, name, settings);
        Closed?.Invoke(path);
    }

    [RelayCommand]
    public void Cancel() => Closed?.Invoke(null);

    partial void OnNameChanged(string value)
    {
        if (_naming)
        {
            return;
        }

        _nameEdited = true;
        if (!_clipsEdited)
        {
            SetClips(PrototypeCharacter.GetDefaultClips(value.Trim()));
        }
    }

    partial void OnClipsInChanged(string value)
    {
        if (!_naming)
        {
            _clipsEdited = true;
        }
    }

    partial void OnPreviewTakeChanged(NewCharacterTakeRow? value)
    {
        _time = 0;
        Frame();
        Draw();
    }

    private void SetName(string name)
    {
        _naming = true;
        Name = name;
        if (!_clipsEdited)
        {
            ClipsIn = PrototypeCharacter.GetDefaultClips(name);
        }

        _naming = false;
    }

    private void SetClips(string clips)
    {
        _naming = true;
        ClipsIn = clips;
        _naming = false;
    }

    private void Change(Action change)
    {
        change();
        OnPropertyChanged(string.Empty);
        Make();
    }

    // Makes the body and its takes again from the kind's settings, keeping the take the preview plays where it can.
    private void Make()
    {
        CharacterPrototype settings = Settings;
        SkeletonFile skeleton = _content.Load(PrototypeCharacter.GetSkeleton(settings.Kind), AnimationJsonContext.Default.SkeletonFile);
        _body = PrototypeBody.Build(settings, skeleton);
        _takes = PrototypeGait.Make(_body);
        string? shown = PreviewTake?.Name;
        Takes.Clear();
        foreach (PrototypeTake take in _takes)
        {
            string name = take.Name;
            bool included = !_skipped[settings.Kind].Contains(name);
            NewCharacterTakeRow row = null!;
            row = new NewCharacterTakeRow(take, included, () => Include(name, row.IsIncluded));
            Takes.Add(row);
        }

        NewCharacterTakeRow? preview = Takes.FirstOrDefault(row => row.Name == shown) ?? Takes.FirstOrDefault(static row => row.Name == "Walk");
        if (preview == PreviewTake)
        {
            Frame();
            Draw();
        }

        PreviewTake = preview;
        OnPropertyChanged(nameof(TakeCount));
        OnPropertyChanged(nameof(SkeletonSummary));
        OnPropertyChanged(nameof(JointCount));
    }

    private void Include(string take, bool included)
    {
        if (included)
        {
            _skipped[Kind].Remove(take);
        }
        else
        {
            _skipped[Kind].Add(take);
        }

        OnPropertyChanged(nameof(TakeCount));
    }

    private PrototypeTake? FindShownTake()
    {
        if (PreviewTake is not { } row)
        {
            return null;
        }

        return _takes.FirstOrDefault(take => take.Name == row.Name);
    }

    // Frames the preview to everything the take does, so the body never leaves it and the frame holds still as it plays.
    private void Frame()
    {
        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        foreach (JointTransform[] frame in FramesShown())
        {
            Vector3[] places = Place(frame);
            for (int joint = 0; joint < places.Length; joint++)
            {
                float radius = _body.Radii[joint];
                Vector2 point = Project(places[joint]);
                low = Vector2.Min(low, point - new Vector2(radius));
                high = Vector2.Max(high, point + new Vector2(radius));
            }
        }

        Vector2 size = high - low;
        float largest = MathF.Max(MathF.Max(size.X, size.Y), 1e-3f);
        _scale = (1 - (2 * Margin)) / largest;
        Vector2 centre = (low + high) / 2;
        _low = centre - new Vector2(0.5f / _scale);
    }

    private IEnumerable<JointTransform[]> FramesShown()
    {
        if (FindShownTake() is { } take)
        {
            return take.Frames;
        }

        JointTransform[] rest = new JointTransform[_body.JointCount];
        for (int joint = 0; joint < rest.Length; joint++)
        {
            rest[joint] = new JointTransform(Quaternion.Identity, _body.Rest[joint], Vector3.One);
        }

        return [rest];
    }

    private void Draw()
    {
        JointTransform[] frame = FramesShown().First();
        if (FindShownTake() is { } take)
        {
            int count = take.Frames.Count - 1;
            float frames = _time * take.FrameRate;
            int index = (int)frames;
            if (take.Loop)
            {
                index %= Math.Max(count, 1);
            }
            else
            {
                index = Math.Min(index, count);
            }

            frame = take.Frames[index];
        }

        Vector3[] places = Place(frame);
        List<SketchBone> bones = [];
        for (int joint = 0; joint < _body.JointCount; joint++)
        {
            float radius = _body.Radii[joint];
            int child = _body.FindMainChild(joint);
            if (radius <= 0 || child < 0)
            {
                continue;
            }

            Vector2 from = ToPreview(Project(places[joint]));
            Vector2 to = ToPreview(Project(places[child]));
            bones.Add(new SketchBone(from, to, radius * _scale));
        }

        Sketch = bones;
    }

    private Vector3[] Place(JointTransform[] frame)
    {
        JointTransform[] model = new JointTransform[frame.Length];
        Vector3[] places = new Vector3[frame.Length];
        for (int joint = 0; joint < frame.Length; joint++)
        {
            int parent = _body.Parents[joint];
            model[joint] = frame[joint];
            if (parent >= 0)
            {
                model[joint] = JointTransform.Combine(model[parent], frame[joint]);
            }

            places[joint] = model[joint].Translation;
        }

        return places;
    }

    // Humanoids and volants are seen from the front, their left on the right; quadrupeds from their left side, head to the right.
    private Vector2 Project(Vector3 place)
    {
        if (Kind == PrototypeKind.Quadruped)
        {
            return new Vector2(place.Z, -place.Y);
        }

        return new Vector2(place.X, -place.Y);
    }

    private Vector2 ToPreview(Vector2 point) => (point - _low) * _scale;

    private string FindFreeName(string name)
    {
        string wanted = name;
        if (wanted.Length == 0)
        {
            wanted = $"New {Kind}";
        }

        string candidate = wanted;
        for (int number = 2; File.Exists(_content.GetFullPath(Combine(candidate + CharacterFile.Extension))); number++)
        {
            candidate = $"{wanted} {number}";
        }

        return candidate;
    }

    private string Combine(string file)
    {
        if (_folder.Length == 0)
        {
            return file;
        }

        return _folder.TrimEnd('/') + "/" + file;
    }

    private static string GetName(string folder)
    {
        string trimmed = folder.TrimEnd('/');
        if (trimmed.Length == 0)
        {
            return "Content";
        }

        int slash = trimmed.LastIndexOf('/');
        return trimmed[(slash + 1)..];
    }
}
