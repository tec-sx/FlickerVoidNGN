using System.Collections.ObjectModel;
using System.Numerics;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// The New character popover (board 16): a kind (Humanoid, Quadruped or Volant) with its settings, a preview of the generated body
/// playing one of its takes, the takes to make and the folder their clips go in; Create writes the character as
/// <see cref="PrototypeCharacter"/> makes it. Each kind keeps its own settings while another is shown.
/// </summary>
public sealed partial class NewCharacterViewModel : ObservableObject
{
    private const float Margin = 0.08f;

    /// <summary>How fast the preview turns the body while it turns, in radians a second.</summary>
    private const float TurnSpeed = 0.6f;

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

    /// <summary>The characters no file name may hold on Windows or Linux.</summary>
    private static readonly char[] NotInNames = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];

    private PrototypeBody? _body;
    private IReadOnlyList<PrototypeTake> _takes = [];
    private bool _nameEdited;
    private bool _clipsEdited;
    private bool _naming = true;
    private float _time;
    private float _yaw;
    private PrototypeKind? _kindShown;
    private Vector2 _centre;
    private float _middle;
    private float _scale = 1;
    private string _skeletonProblem = "";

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
    [NotifyPropertyChangedFor(nameof(IsHumanoid), nameof(IsQuadruped), nameof(IsVolant), nameof(KindName), nameof(Status))]
    public partial PrototypeKind Kind { get; private set; }

    public bool IsHumanoid => Kind == PrototypeKind.Humanoid;

    public bool IsQuadruped => Kind == PrototypeKind.Quadruped;

    public bool IsVolant => Kind == PrototypeKind.Volant;

    public string KindName => Kind.ToString();

    /// <summary>What the status bar says while the popover is open: Characters: new Humanoid.</summary>
    public string Status => $"{FolderName}: new {Kind}";

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string ClipsIn { get; set; } = "";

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
    public string SkeletonSummary => $"{Kind}, {CountJoints()} joints";

    public string JointCount => $"{CountJoints()} joints";

    /// <summary>The take the preview plays.</summary>
    [ObservableProperty]
    public partial NewCharacterTakeRow? PreviewTake { get; set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; set; } = true;

    /// <summary>The preview's width over its height, which the sketch fills.</summary>
    public float Aspect
    {
        get;
        set
        {
            if (value <= 0 || MathF.Abs(field - value) < 1e-3f)
            {
                return;
            }

            field = value;
            Frame();
            Draw();
        }
    } = 1;

    /// <summary>Whether the preview turns the body about its upright.</summary>
    [ObservableProperty]
    public partial bool Turns { get; set; }

    [ObservableProperty]
    public partial bool ShowsSkeleton { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsMesh { get; set; } = true;

    /// <summary>The body as the preview draws it now, its bones from 0 to 1 across and down the preview, their radii in its heights, framed to the whole take.</summary>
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

        // Every setting shown is the new kind's.
        OnPropertyChanged(string.Empty);
        Make();
    }

    /// <summary>Plays the preview on by the seconds while it plays.</summary>
    public void Tick(float seconds)
    {
        if (IsPlaying)
        {
            _time += seconds;
        }

        if (Turns)
        {
            _yaw += seconds * TurnSpeed;
        }

        Draw();
    }

    [RelayCommand]
    public void TogglePlaying() => IsPlaying = !IsPlaying;

    /// <summary>
    /// Why the character can't be made: its kind's skeleton missing from the content, a name or clips folder that can't be a file's,
    /// or clips folder named holding the takes already; empty when it can.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial string Problem { get; private set; } = "";

    /// <summary>Writes the character with the takes chosen and closes, telling <see cref="Closed"/> its file's path.</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    public void Create()
    {
        CharacterPrototype settings = Settings;
        settings.Skipped = [.. _skipped[Kind]];
        string typed = Name.Trim();
        string name = FindFreeName(typed);
        settings.Clips = _clipsEdited ? ClipsIn.Trim().Trim('/') : PrototypeCharacter.GetDefaultClips(name);
        string path = PrototypeCharacter.Create(_content, _folder, name, settings);
        Closed?.Invoke(path);
    }

    [RelayCommand]
    public void Cancel() => Closed?.Invoke(null);

    private bool CanCreate() => Problem.Length == 0;

    partial void OnNameChanged(string value)
    {
        Check();
        if (_naming)
        {
            return;
        }

        _nameEdited = true;
        if (!_clipsEdited)
        {
            string typed = value.Trim();
            string clips = PrototypeCharacter.GetDefaultClips(typed);
            SetClips(clips);
        }
    }

    partial void OnClipsInChanged(string value)
    {
        if (!_naming)
        {
            _clipsEdited = true;
        }

        Check();
    }

    private void Check()
    {
        if (_skeletonProblem.Length > 0)
        {
            Problem = _skeletonProblem;
            return;
        }

        Problem = FindNameProblem();
    }

    /// <summary>A name that can't be a file's, a clips folder that can't be a folder in the content, or the takes there already.</summary>
    private string FindNameProblem()
    {
        string name = Name.Trim();
        if (name.Length > 0 && !IsFileName(name))
        {
            return $"Not a file name: {name}";
        }

        string clips = ClipsIn.Trim().Trim('/');
        if (clips.Length > 0 && !clips.Split('/').All(IsFileName))
        {
            return $"Not a folder: {clips}";
        }

        if (_clipsEdited && clips.Length > 0 && FindMade(clips) is { } made)
        {
            return $"Already there: {made}";
        }

        return "";
    }

    /// <summary>Whether the text can name a file or folder on every system the editor runs on.</summary>
    private static bool IsFileName(string name)
    {
        if (name.Length == 0 || name.StartsWith('.') || name.EndsWith('.') || name.EndsWith(' '))
        {
            return false;
        }

        return name.All(static character => !char.IsControl(character) && !NotInNames.Contains(character));
    }

    /// <summary>The first file making the character would write in the clips folder that is there already; null when none is.</summary>
    private string? FindMade(string clips)
    {
        List<string> files = [PrototypeCharacter.MoveFile];
        foreach (PrototypeTake take in _takes)
        {
            if (!_skipped[Kind].Contains(take.Name))
            {
                files.Add(take.Name + ClipFile.Extension);
            }
        }

        foreach (string file in files)
        {
            string path = $"{clips}/{file}";
            if (File.Exists(_content.GetFullPath(path)))
            {
                return path;
            }
        }

        return null;
    }

    partial void OnPreviewTakeChanged(NewCharacterTakeRow? oldValue, NewCharacterTakeRow? newValue)
    {
        // A setting changed makes the takes anew; the same take plays on from where it was.
        if (oldValue?.Name != newValue?.Name)
        {
            _time = 0;
        }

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

    // Makes the body and its takes again from the kind's settings, keeping the take the preview plays while the kind stays (a kind
    // first plays its walk, a volant its flight); without the kind's skeleton there is nothing to show or create.
    private void Make()
    {
        CharacterPrototype settings = Settings;
        string skeletonPath = PrototypeCharacter.GetSkeleton(settings.Kind);
        SkeletonFile skeleton;
        try
        {
            skeleton = _content.Load(skeletonPath, AnimationJsonContext.Default.SkeletonFile);
            _skeletonProblem = "";
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException)
        {
            _skeletonProblem = $"No skeleton: {skeletonPath}";
            Problem = _skeletonProblem;
            _body = null;
            _takes = [];
            Takes.Clear();
            PreviewTake = null;
            Sketch = [];
            OnPropertyChanged(nameof(TakeCount));
            OnPropertyChanged(nameof(SkeletonSummary));
            OnPropertyChanged(nameof(JointCount));
            return;
        }

        PrototypeBody body = PrototypeBody.Build(settings, skeleton);
        _body = body;
        _takes = PrototypeGait.Make(body);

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

        string first = "Walk";
        if (settings.Kind == PrototypeKind.Volant)
        {
            first = "Fly";
        }

        if (_kindShown != settings.Kind)
        {
            shown = first;
            _kindShown = settings.Kind;
        }

        NewCharacterTakeRow? preview = Takes.FirstOrDefault(row => row.Name == shown) ?? Takes.FirstOrDefault(row => row.Name == first);
        if (preview == PreviewTake)
        {
            Frame();
            Draw();
        }

        PreviewTake = preview;
        OnPropertyChanged(nameof(TakeCount));
        OnPropertyChanged(nameof(SkeletonSummary));
        OnPropertyChanged(nameof(JointCount));
        Check();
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
        Check();
    }

    private PrototypeTake? FindShownTake()
    {
        if (PreviewTake is not { } row)
        {
            return null;
        }

        return _takes.FirstOrDefault(take => take.Name == row.Name);
    }

    // Frames the preview to everything the take does at any turn about the upright through its middle, so the body never leaves it
    // and the frame holds still as it plays and turns; the body fills the preview's height, or its width when wider.
    private void Frame()
    {
        if (_body is null)
        {
            return;
        }

        Vector3 low = new(float.MaxValue);
        Vector3 high = new(float.MinValue);
        List<Segment> segments = [];
        foreach (JointTransform[] frame in FramesShown())
        {
            List<Segment> bones = Segments(frame);
            segments.AddRange(bones);
        }

        foreach (Segment segment in segments)
        {
            Vector3 radius = new(segment.Radius);
            Vector3 least = Vector3.Min(segment.From, segment.To);
            Vector3 most = Vector3.Max(segment.From, segment.To);
            low = Vector3.Min(low, least - radius);
            high = Vector3.Max(high, most + radius);
        }

        if (segments.Count == 0)
        {
            low = Vector3.Zero;
            high = Vector3.One;
        }

        _centre = new Vector2(low.X + high.X, low.Z + high.Z) / 2;
        float reach = 0;
        foreach (Segment segment in segments)
        {
            Vector2 from = new Vector2(segment.From.X, segment.From.Z) - _centre;
            Vector2 to = new Vector2(segment.To.X, segment.To.Z) - _centre;
            float fromReach = from.Length();
            float toReach = to.Length();
            float across = MathF.Max(fromReach, toReach) + segment.Radius;
            reach = MathF.Max(reach, across);
        }

        float tall = high.Y - low.Y;
        float wide = 2 * reach / Aspect;
        float larger = MathF.Max(wide, tall);
        float largest = MathF.Max(larger, 1e-3f);
        _scale = (1 - (2 * Margin)) / largest;
        _middle = -(low.Y + high.Y) / 2;
    }

    private IEnumerable<JointTransform[]> FramesShown()
    {
        if (_body is null)
        {
            return [];
        }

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
        if (_body is null)
        {
            return;
        }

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

        List<SketchBone> bones = [];
        foreach (Segment segment in Segments(frame))
        {
            Vector2 fromSeen = Project(segment.From);
            Vector2 toSeen = Project(segment.To);
            Vector2 from = ToPreview(fromSeen);
            Vector2 to = ToPreview(toSeen);
            bones.Add(new SketchBone(from, to, segment.Radius * _scale));
        }

        Sketch = bones;
    }

    // The flesh of each joint with some: to its main child, or past a leaf along the way it points (a wing's tip along its bone).
    private List<Segment> Segments(JointTransform[] frame)
    {
        PrototypeBody body = _body!;
        Vector3[] places = Place(frame);
        List<Segment> segments = [];
        for (int joint = 0; joint < body.JointCount; joint++)
        {
            float radius = body.Radii[joint];
            int parent = body.Parents[joint];
            if (radius <= 0)
            {
                continue;
            }

            int child = body.FindMainChild(joint);
            if (child >= 0)
            {
                segments.Add(new Segment(places[joint], places[child], radius));
                continue;
            }

            if (parent < 0)
            {
                continue;
            }

            Vector3 bone = places[joint] - places[parent];
            if (bone.LengthSquared() < 1e-10f)
            {
                continue;
            }

            Vector3 along = Vector3.Normalize(bone);
            float length = radius * 1.5f;
            if (body.Names[joint].StartsWith("wing_tip", StringComparison.Ordinal))
            {
                length = body.Rest[joint].Length() * 0.8f;
            }

            segments.Add(new Segment(places[joint], places[joint] + (along * length), radius));
        }

        return segments;
    }

    private Vector3[] Place(JointTransform[] frame)
    {
        PrototypeBody body = _body!;
        JointTransform[] model = new JointTransform[frame.Length];
        Vector3[] places = new Vector3[frame.Length];
        for (int joint = 0; joint < frame.Length; joint++)
        {
            int parent = body.Parents[joint];
            model[joint] = frame[joint];
            if (parent >= 0)
            {
                model[joint] = JointTransform.Combine(model[parent], frame[joint]);
            }

            places[joint] = model[joint].Translation;
        }

        return places;
    }

    // Humanoids and volants are first seen from the front, their left on the right; quadrupeds from their left side, head to the
    // right; turning turns the view about the upright through the body's middle.
    private Vector2 Project(Vector3 place)
    {
        float yaw = _yaw;
        if (Kind == PrototypeKind.Quadruped)
        {
            yaw += MathF.PI / 2;
        }

        float x = place.X - _centre.X;
        float z = place.Z - _centre.Y;
        float across = (x * MathF.Cos(yaw)) + (z * MathF.Sin(yaw));
        return new Vector2(across, -place.Y);
    }

    private int CountJoints()
    {
        if (_body is null)
        {
            return 0;
        }

        return _body.JointCount;
    }

    private Vector2 ToPreview(Vector2 point) => new((point.X * _scale / Aspect) + 0.5f, ((point.Y - _middle) * _scale) + 0.5f);

    private readonly record struct Segment(Vector3 From, Vector3 To, float Radius);

    private string FindFreeName(string name)
    {
        string wanted = name;
        if (wanted.Length == 0)
        {
            wanted = $"New {Kind}";
        }

        string candidate = wanted;
        for (int number = 2; IsTaken(candidate); number++)
        {
            candidate = $"{wanted} {number}";
        }

        return candidate;
    }

    /// <summary>Whether a character of the name would write over a file there: its character file, model or import settings, or its default clips.</summary>
    private bool IsTaken(string name)
    {
        string model = Combine(name + ".glb");
        string[] paths = [Combine(name + CharacterFile.Extension), model, ModelImportSettings.GetPath(model)];
        foreach (string path in paths)
        {
            if (File.Exists(_content.GetFullPath(path)))
            {
                return true;
            }
        }

        if (_clipsEdited)
        {
            return false;
        }

        string clips = PrototypeCharacter.GetDefaultClips(name);
        return FindMade(clips) is not null;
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
