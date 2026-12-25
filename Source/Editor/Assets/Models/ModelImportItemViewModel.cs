using System.Globalization;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets.Buildings.Rows;
using Straylight.Editor.Persistence.Json;
using Straylight.Tools.Builder.Formats;

using SharpGLTF.Validation;

namespace Straylight.Editor.Assets.Models;

/// <summary>
/// One model in the import popup: its import settings (<see cref="ModelImportSettings"/>, the hidden <c>.slimport</c> beside it),
/// written as they change so the content build makes the model again for the preview; what its file holds; the skeletons its
/// characters may be posed on; and its takes, each kept with a clip written for it on confirming, or left out of its rig.
/// Cancelling puts its settings back as they were.
/// </summary>
public sealed partial class ModelImportItemViewModel : ObservableObject
{
    private const string OwnRig = "Own rig";

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true };

    private static readonly char[] UnsafeInNames = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];

    private static readonly ModelImportSettings Defaults = new();

    private readonly ModelImportContext _context;
    private readonly string _settingsPath;
    private readonly byte[]? _saved;
    private readonly bool _loading;
    private bool _written;
    private string _readProblem = "";
    private string _buildProblem = "";

    internal ModelImportItemViewModel(ModelImportContext context, string path)
    {
        _loading = true;
        _context = context;
        Path = path;
        FileName = path[(path.LastIndexOf('/') + 1)..];
        _settingsPath = ModelImportSettings.GetPath(path);
        string fullPath = context.Content.GetSourcePath(path);
        Facts = ReadFacts(fullPath);
        _saved = ReadSaved();
        ModelImportSettings settings = Parse(_saved) ?? new ModelImportSettings();
        NormalsOptions =
        [
            new ChoiceOption("Import", () => Normals = ModelNormals.Import),
            new ChoiceOption("Flat", () => Normals = ModelNormals.Flat),
            new ChoiceOption("Smooth", () => Normals = ModelNormals.Smooth),
        ];
        Normals = settings.Normals;
        ShowNormals();
        SmoothingAngle = settings.SmoothingAngle;
        Scale = settings.Scale;
        Skeletons = CreateSkeletons(settings.Skeleton);
        Skeleton = Skeletons.First(choice => choice.Path == settings.Skeleton);
        Takes = [.. Facts.Takes.Select(take => new ModelTakeRow(take, WriteSettings) { IsKept = !settings.SkippedTakes.Contains(take.Name) })];
        ClipsFolder = settings.Clips;
        if (_saved is null && Takes.Count > 0)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(FileName);
            ClipsFolder = $"Animations/{name}";
        }

        PreviewTake = Takes.FirstOrDefault();
        Materials = [.. Facts.Materials.Select(DescribeRow)];
        Levels = [.. Facts.Levels.Select(CountRow)];
        _loading = false;
    }

    /// <summary>The model, by its content path.</summary>
    public string Path { get; }

    public string FileName { get; }

    public ModelFacts Facts { get; }

    /// <summary>Why the file can't be read, or why its last build failed; else empty.</summary>
    public string Problem
    {
        get
        {
            if (_readProblem.Length > 0)
            {
                return _readProblem;
            }

            return _buildProblem;
        }
    }

    /// <summary>What the preview says while the model has no build to draw: how far the build is, or that it has none yet.</summary>
    [ObservableProperty]
    public partial string BuildNote { get; private set; } = "";

    /// <summary>Follows the content build: the preview's note while this model builds or waits to, and why its build failed.</summary>
    public void ShowBuild(ContentBuildStatus status)
    {
        string problem = "";
        if (status.FindProblem(Path) is { } failure)
        {
            problem = $"{FileName} failed to build: {failure.Message}";
        }

        if (problem != _buildProblem)
        {
            _buildProblem = problem;
            OnPropertyChanged(nameof(Problem));
        }

        if (problem.Length > 0)
        {
            BuildNote = "";
        }
        else if (string.Equals(status.Building, Path, StringComparison.OrdinalIgnoreCase))
        {
            int number = status.Done + 1;
            BuildNote = $"Building · {number} of {status.Total}";
        }
        else if (!IsBuilt())
        {
            BuildNote = "Not built yet";
        }
        else
        {
            BuildNote = "";
        }
    }

    /// <summary>What the preview's corner says: the triangles drawn close up and the joints.</summary>
    public string Caption
    {
        get
        {
            string triangles = Count(Facts.Triangles, "triangle");
            if (Facts.Joints.Count == 0)
            {
                return triangles;
            }

            string joints = Count(Facts.Joints.Count, "joint");
            return $"{triangles} · {joints}";
        }
    }

    /// <summary>Import, Flat and Smooth, side by side, the chosen one lit.</summary>
    public IReadOnlyList<ChoiceOption> NormalsOptions { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNormalsChanged), nameof(IsSmoothing))]
    public partial ModelNormals Normals { get; set; }

    /// <summary>Whether the normals are other than the file's own, which the row marks.</summary>
    public bool IsNormalsChanged => Normals != ModelNormals.Import;

    /// <summary>Whether the smoothing angle counts: only for smooth normals.</summary>
    public bool IsSmoothing => Normals == ModelNormals.Smooth;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSmoothingAngleChanged))]
    public partial float SmoothingAngle { get; set; }

    public bool IsSmoothingAngleChanged => SmoothingAngle != Defaults.SmoothingAngle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsScaleChanged))]
    public partial float Scale { get; set; }

    public bool IsScaleChanged => Scale != Defaults.Scale;

    /// <summary>Whether the file's parts carry normals: None, Yes, or how many of them do.</summary>
    public string NormalsInFile
    {
        get
        {
            if (Facts.PartsWithNormals == 0)
            {
                return "None";
            }

            if (Facts.PartsWithNormals == Facts.Parts)
            {
                return "Yes";
            }

            return $"{Facts.PartsWithNormals} of {Facts.Parts} parts";
        }
    }

    /// <summary>Whether the model has joints, so the Skeleton card shows.</summary>
    public bool HasSkeleton => Facts.Joints.Count > 0;

    /// <summary>The model's own rig, then each skeleton file of the content with how many of its joints the model has.</summary>
    public IReadOnlyList<SkeletonChoice> Skeletons { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSkeletonChanged))]
    public partial SkeletonChoice Skeleton { get; set; }

    /// <summary>Whether the model's characters are posed on a skeleton file rather than its own rig.</summary>
    public bool IsSkeletonChanged => Skeleton.Path.Length > 0;

    /// <summary>How many joints the model has and its root: 24, from b_Root_00.</summary>
    public string JointsText => HasSkeleton ? $"{Facts.Joints.Count}, from {Facts.Joints[0]}" : "";

    public bool HasTakes => Takes.Count > 0;

    public IReadOnlyList<ModelTakeRow> Takes { get; }

    /// <summary>How many takes the card shows before it offers a search: no list passes 12 rows (R9).</summary>
    public const int MostTakesShown = 12;

    /// <summary>Whether there are more takes than the card lists at once, so it offers a search.</summary>
    public bool HasManyTakes => Takes.Count > MostTakesShown;

    /// <summary>The text the takes' names are searched for; empty shows them all.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownTakes))]
    public partial string TakesSearch { get; set; } = "";

    /// <summary>The takes whose names hold the search.</summary>
    public IReadOnlyList<ModelTakeRow> ShownTakes
    {
        get
        {
            if (TakesSearch.Length == 0)
            {
                return Takes;
            }

            return [.. Takes.Where(take => take.Name.Contains(TakesSearch, StringComparison.OrdinalIgnoreCase))];
        }
    }

    /// <summary>How many takes there are, beside the card's title.</summary>
    public string TakesNote => Takes.Count.ToString(CultureInfo.InvariantCulture);

    /// <summary>The folder a clip is written into for each kept take without one, by content path, empty for none; written on Confirm only, as the build reads none of it.</summary>
    [ObservableProperty]
    public partial string ClipsFolder { get; set; }

    /// <summary>The content's folders, which the clips folder may be chosen from.</summary>
    public IReadOnlyList<string> Folders => _context.Folders;

    public IReadOnlyList<ModelDetailRow> Materials { get; }

    /// <summary>The one material and its picture's size, or how many there are.</summary>
    public string MaterialsSummary
    {
        get
        {
            if (Facts.Materials.Count != 1)
            {
                return Count(Facts.Materials.Count, "material");
            }

            ModelMaterial material = Facts.Materials[0];
            if (material.TextureWidth == 0)
            {
                return material.Name;
            }

            string size = DescribeSize(material);
            return $"{material.Name}, {size} texture";
        }
    }

    /// <summary>The triangles each level of detail the file's nodes name draws.</summary>
    public IReadOnlyList<ModelDetailRow> Levels { get; }

    public string LevelsSummary => Count(Levels.Count, "level");

    /// <summary>The take the preview poses the model by; null for its rest pose.</summary>
    [ObservableProperty]
    public partial ModelTakeRow? PreviewTake { get; set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsSkeleton { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsMesh { get; set; } = true;

    /// <summary>Whether the preview turns the model about, as on a turntable.</summary>
    [ObservableProperty]
    public partial bool Turns { get; set; }

    /// <summary>Writes the settings, and a clip into the clips folder for each kept take that has none.</summary>
    internal void Confirm()
    {
        ModelImportSettings settings = ToSettings();
        Write(settings);
        if (settings.Clips.Length == 0)
        {
            return;
        }

        string model = System.IO.Path.GetFileNameWithoutExtension(FileName);
        foreach (ModelTakeRow take in Takes)
        {
            string source = $"{Path}#{take.Name}";
            if (!take.IsKept || _context.Clips.ContainsKey(source))
            {
                continue;
            }

            string name = MakeSafe($"{model}_{take.Name}");
            string clipPath = $"{settings.Clips}/{name}{ClipFile.Extension}";
            string clipFullPath = _context.Content.GetSourcePath(clipPath);
            if (File.Exists(clipFullPath))
            {
                continue;
            }

            byte[] clip = WriteClip(source);
            _context.Content.Write(clipPath, clip);
        }
    }

    /// <summary>Puts the mesh's settings back to their defaults: the file's own normals, at the file's size.</summary>
    [RelayCommand]
    private void ResetMesh()
    {
        Normals = Defaults.Normals;
        SmoothingAngle = Defaults.SmoothingAngle;
        Scale = Defaults.Scale;
    }

    /// <summary>Poses the model's characters on its own rig again.</summary>
    [RelayCommand]
    private void UseOwnRig() => Skeleton = Skeletons[0];

    [RelayCommand]
    private void KeepAllTakes() => KeepTakes(true);

    [RelayCommand]
    private void LeaveAllTakesOut() => KeepTakes(false);

    /// <summary>Puts the settings file back as it was before the popup opened, deleting one the popup made.</summary>
    internal void Revert()
    {
        if (!_written)
        {
            return;
        }

        if (_saved is null)
        {
            _context.Content.Delete(_settingsPath);
            return;
        }

        _context.Content.Write(_settingsPath, _saved);
    }

    partial void OnNormalsChanged(ModelNormals value)
    {
        ShowNormals();
        WriteSettings();
    }

    partial void OnSmoothingAngleChanged(float value) => WriteSettings();

    partial void OnScaleChanged(float value) => WriteSettings();

    partial void OnSkeletonChanged(SkeletonChoice value) => WriteSettings();

    private static string Count(int count, string noun)
    {
        string number = count.ToString("N0", CultureInfo.InvariantCulture);
        if (count == 1)
        {
            return $"{number} {noun}";
        }

        return $"{number} {noun}s";
    }

    private static ModelDetailRow DescribeRow(ModelMaterial material)
    {
        string description = Describe(material);
        return new ModelDetailRow(material.Name, description);
    }

    private static ModelDetailRow CountRow(int triangles, int level)
    {
        string count = Count(triangles, "triangle");
        return new ModelDetailRow($"Level {level}", count);
    }

    private static string Describe(ModelMaterial material)
    {
        if (material.TextureWidth == 0)
        {
            return "untextured";
        }

        string size = DescribeSize(material);
        return $"base colour, {size}";
    }

    /// <summary>1024² for a square picture, 1024 × 512 for another.</summary>
    private static string DescribeSize(ModelMaterial material)
    {
        if (material.TextureWidth == material.TextureHeight)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{material.TextureWidth}²");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{material.TextureWidth} × {material.TextureHeight}");
    }

    /// <summary>The name with the letters a file name can't hold on Windows or Linux made underscores.</summary>
    private static string MakeSafe(string name)
    {
        char[] letters = name.ToCharArray();
        for (int letter = 0; letter < letters.Length; letter++)
        {
            if (Array.IndexOf(UnsafeInNames, letters[letter]) >= 0)
            {
                letters[letter] = '_';
            }
        }

        return new string(letters);
    }

    private static byte[] WriteClip(string source)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("source", source);
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static ModelImportSettings? Parse(byte[]? saved)
    {
        if (saved is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(saved, FormatsJsonContext.Default.ModelImportSettings);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private ModelFacts ReadFacts(string fullPath)
    {
        try
        {
            return ModelFacts.Read(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ModelException
            or JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            _readProblem = $"{FileName} can't be read: {exception.Message}";
            return ModelFacts.Empty;
        }
    }

    private bool IsBuilt()
    {
        string built = System.IO.Path.ChangeExtension(Path, ".slmodel");
        string fullPath = _context.Content.GetFullPath(built);
        return File.Exists(fullPath);
    }

    /// <summary>The settings file's bytes as they are before the popup changes it; null without one.</summary>
    private byte[]? ReadSaved()
    {
        string fullPath = _context.Content.GetSourcePath(_settingsPath);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        return File.ReadAllBytes(fullPath);
    }

    private List<SkeletonChoice> CreateSkeletons(string saved)
    {
        string ownJoints = Count(Facts.Joints.Count, "joint");
        List<SkeletonChoice> choices = [new SkeletonChoice(OwnRig, "", ownJoints)];
        HashSet<string> joints = new(Facts.Joints, StringComparer.Ordinal);
        foreach ((string path, IReadOnlyList<string> fileJoints) in _context.Skeletons)
        {
            int matched = fileJoints.Count(joints.Contains);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            choices.Add(new SkeletonChoice(name, path, $"{matched} of {fileJoints.Count}"));
        }

        // A skeleton the settings name that the content no longer has stays chosen until another is.
        if (!choices.Any(choice => choice.Path == saved))
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(saved);
            choices.Add(new SkeletonChoice(name, saved, ""));
        }

        return choices;
    }

    private void KeepTakes(bool kept)
    {
        foreach (ModelTakeRow take in Takes)
        {
            take.IsKept = kept;
        }
    }

    private void ShowNormals()
    {
        for (int option = 0; option < NormalsOptions.Count; option++)
        {
            NormalsOptions[option].IsChosen = option == (int)Normals;
        }
    }

    private ModelImportSettings ToSettings()
    {
        string clips = ClipsFolder.Trim().Trim('/');
        return new ModelImportSettings
        {
            Normals = Normals,
            SmoothingAngle = Math.Clamp(SmoothingAngle, 0, 180),
            Scale = Math.Clamp(Scale, 0.0001f, 10000),
            Skeleton = Skeleton.Path,
            SkippedTakes = [.. Takes.Where(static take => !take.IsKept).Select(static take => take.Name)],
            Clips = clips,
        };
    }

    /// <summary>Writes the settings as they change, so the content build makes the model again for the preview.</summary>
    private void WriteSettings()
    {
        if (_loading)
        {
            return;
        }

        ModelImportSettings settings = ToSettings();
        Write(settings);
    }

    private void Write(ModelImportSettings settings)
    {
        byte[] bytes = Serialize(settings);
        if (_saved is not null)
        {
            bytes = JsonText.Update(_saved, bytes, Rewrite);
        }

        _context.Content.Write(_settingsPath, bytes);
        _written = true;
    }

    private static byte[] Serialize(ModelImportSettings settings)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, settings, FormatsJsonContext.Default.ModelImportSettings);
        }

        return stream.ToArray();
    }

    private static byte[] Rewrite(byte[] saved)
    {
        ModelImportSettings read = Parse(saved) ?? new ModelImportSettings();
        return Serialize(read);
    }
}
