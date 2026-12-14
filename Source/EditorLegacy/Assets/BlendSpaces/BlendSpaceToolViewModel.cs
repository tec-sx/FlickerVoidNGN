using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Assets.BlendSpaces;

/// <summary>
/// The blend space view (board 6) over a <c>.fvblend</c> file: its axes with their parameters and ranges, the examples as the build
/// places them with their rates, the faces joining them, the one played beyond the fastest, a cursor weighing them, how it blends
/// (grid, sync, phases, root motion), the Phases dock, and the edits of the graph (move, add and remove an example, measure them,
/// faces by hand or by triangulation), each one undo step of the file kept unsaved.
/// </summary>
public sealed partial class BlendSpaceToolViewModel : ObservableObject, IDisposable
{
    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly UnsavedContent _content;
    private AnimationLibrary? _library;
    private BlendSpaceFile _file = new();
    private BlendSpace? _built;

    /// <summary>Throws <see cref="InvalidDataException"/> when the file can't be read.</summary>
    public BlendSpaceToolViewModel(UnsavedContent content, string path)
    {
        _content = content;
        Path = path;
        Name = System.IO.Path.GetFileNameWithoutExtension(path);
        PhaseDock = new BlendSpacePhasesViewModel(this);
        Reload();
    }

    public string Path { get; }

    public string Name { get; }

    /// <summary>The blend space as built, or null while it can't be.</summary>
    public BlendSpace? Built => _built;

    /// <summary>The Phases dock under the graph.</summary>
    public BlendSpacePhasesViewModel PhaseDock { get; }

    /// <summary>The parameters an axis can be set by: the axes' own, and the speed the character's mover measures.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> ParameterNames { get; private set; } = [];

    /// <summary>The fastest example played on to the top of its speed axis's range, or null when the range ends at it.</summary>
    [ObservableProperty]
    public partial BlendSpaceExampleRow? Extrapolated { get; private set; }

    /// <summary>What Phases can be: Footsteps, and the starts of the clips' event names.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> PhaseChoices { get; private set; } = [BlendSpaceFile.Footsteps];

    /// <summary>Why the blend space can't be built, or empty.</summary>
    [ObservableProperty]
    public partial string Problem { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSecondAxis))]
    [NotifyPropertyChangedFor(nameof(FirstAxis))]
    [NotifyPropertyChangedFor(nameof(SecondAxis))]
    public partial IReadOnlyList<BlendSpaceAxisRow> Axes { get; private set; } = [];

    public bool HasSecondAxis => Axes.Count > 1;

    /// <summary>The first axis, or null for a space with none; the view binds to it rather than to an index a space may not have.</summary>
    public BlendSpaceAxisRow? FirstAxis => Axes.Count > 0 ? Axes[0] : null;

    /// <summary>The second axis, or null for a space of one axis.</summary>
    public BlendSpaceAxisRow? SecondAxis => Axes.Count > 1 ? Axes[1] : null;

    /// <summary>The built examples: the file's, then the copies at the back of a direction axis.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BlendSpaceExampleRow> Examples { get; private set; } = [];

    /// <summary>The faces joining the examples, by their index, one more to a face than the axes.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<int> Faces { get; private set; } = [];

    /// <summary>The example chosen in the graph or the list, which the tab shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedX), nameof(SelectedY), nameof(HasSelected), nameof(SelectedRate), nameof(IsSelectedMeasured))]
    public partial BlendSpaceExampleRow? Selected { get; set; }

    public bool HasSelected => Selected is { IsCopy: false };

    /// <summary>The chosen example's place on the first axis; setting it moves the example.</summary>
    public double SelectedX
    {
        get => Selected?.Position.X ?? 0;
        set
        {
            if (Selected is { IsCopy: false } row)
            {
                MoveExample(row.Index, row.Position with { X = (float)value });
            }
        }
    }

    /// <summary>The chosen example's place on the second axis.</summary>
    public double SelectedY
    {
        get => Selected?.Position.Y ?? 0;
        set
        {
            if (Selected is { IsCopy: false } row)
            {
                MoveExample(row.Index, row.Position with { Y = (float)value });
            }
        }
    }

    /// <summary>The rate the chosen example's clip plays at; setting it writes the file's.</summary>
    public double SelectedRate
    {
        get => FindSelected() is { } example ? example.Rate : 1;
        set
        {
            if (Selected is { IsCopy: false } row && value > 0)
            {
                EditExample(row.Index, example => example["rate"] = (float)value);
            }
        }
    }

    /// <summary>Whether any axis measures its examples' clips.</summary>
    public bool CanMeasure => _file.Axes.Exists(static axis => axis.Measure != BlendSpaceMeasure.None);

    /// <summary>Whether the chosen example's place on the measuring axes is measured from its clip; off writes where it stands.</summary>
    public bool IsSelectedMeasured
    {
        get
        {
            if (!CanMeasure || FindSelected() is not { } example)
            {
                return false;
            }

            for (int axis = 0; axis < _file.Axes.Count; axis++)
            {
                bool measures = _file.Axes[axis].Measure != BlendSpaceMeasure.None;
                if (measures && axis < example.Position.Count && example.Position[axis] is not null)
                {
                    return false;
                }
            }

            return true;
        }

        set
        {
            if (value == IsSelectedMeasured || Selected is not { IsCopy: false } row)
            {
                return;
            }

            Vector2 place = row.Position;
            Edit(json => Place(json, row.Index, value, place));
        }
    }

    /// <summary>The grid's divisions of the first axis, the file's or the default.</summary>
    public int GridX
    {
        get => GetGrid(0);
        set => SetGrid(0, value);
    }

    /// <summary>The grid's divisions of the second axis.</summary>
    public int GridY
    {
        get => GetGrid(1);
        set => SetGrid(1, value);
    }

    /// <summary>Sync as the tab's choice picks it: 0 phase, 1 time, 2 none.</summary>
    public int SyncIndex
    {
        get => _file.Sync switch
        {
            BlendSpaceSync.Phase => 0,
            BlendSpaceSync.None => 2,
            _ => 1,
        };
        set
        {
            string sync = value switch
            {
                0 => "phase",
                2 => "none",
                _ => "time",
            };
            if (value != SyncIndex && value >= 0)
            {
                Edit(json => json["sync"] = sync);
            }
        }
    }

    /// <summary>The phase markers: Footsteps, or the start of the clips' event names.</summary>
    public string PhasesSource
    {
        get => _file.Phases;
        set
        {
            if (!string.IsNullOrEmpty(value) && value != _file.Phases)
            {
                Edit(json => json["phases"] = value);
            }
        }
    }

    /// <summary>Root motion as the tab's choice picks it: 0 mover, 1 animation, 2 none; the clips' own when the file sets none, -1 when they differ.</summary>
    public int RootMotionIndex
    {
        get
        {
            RootMotionMode? mode = _file.RootMotion ?? FindClipsRootMotion();
            return mode switch
            {
                RootMotionMode.Mover => 0,
                RootMotionMode.Animation => 1,
                RootMotionMode.None => 2,
                _ => -1,
            };
        }

        set
        {
            string mode = value switch
            {
                0 => "mover",
                1 => "animation",
                _ => "none",
            };
            if (value >= 0 && value != RootMotionIndex)
            {
                Edit(json => json["rootMotion"] = mode);
            }
        }
    }

    /// <summary>Faces as the tab's choice picks them: 0 triangulated by the build, 1 by hand.</summary>
    public int FacesIndex
    {
        get => IsManualFaces ? 1 : 0;
        set => IsManualFaces = value == 1;
    }

    /// <summary>Where the cursor weighs the examples, a value on each of the first two axes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CursorText))]
    public partial Vector2 Cursor { get; set; }

    /// <summary>Each built example's weight at the cursor; they sum to 1.</summary>
    [ObservableProperty]
    public partial float[] Weights { get; private set; } = [];

    /// <summary>Counts the edits and reloads, so the graph draws again.</summary>
    [ObservableProperty]
    public partial int Revision { get; private set; }

    public int FaceCount => Faces.Count / Math.Max(Axes.Count + 1, 1);

    /// <summary>The cursor's values by axis: "2.20 Move.Speed · 30 Turn.Speed".</summary>
    public string CursorText
    {
        get
        {
            List<string> parts = [];
            for (int axis = 0; axis < Math.Min(Axes.Count, 2); axis++)
            {
                float value = axis == 0 ? Cursor.X : Cursor.Y;
                string format = Math.Abs(value) >= 10 || value == 0 ? "0" : "0.00";
                parts.Add($"{value.ToString(format, CultureInfo.InvariantCulture)} {Axes[axis].Name}");
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>Whether the file names its faces; turning it on writes the faces built now, off lets the build triangulate.</summary>
    public bool IsManualFaces
    {
        get => _file.Faces is not null;
        set
        {
            if (value == IsManualFaces)
            {
                return;
            }

            if (!value)
            {
                Edit(static json => json.Remove("faces"));
                return;
            }

            // A face through a copy of a back example is left out: the file's faces name its own examples, and a blend space with
            // faces makes no copies.
            int size = Axes.Count + 1;
            int own = _file.Examples.Count;
            JsonArray faces = [];
            for (int start = 0; start + size <= Faces.Count; start += size)
            {
                JsonArray face = [];
                bool copied = false;
                for (int corner = 0; corner < size; corner++)
                {
                    int example = Faces[start + corner];
                    copied |= example >= own;
                    face.Add(example);
                }

                if (!copied)
                {
                    faces.Add(face);
                }
            }

            Edit(json => json["faces"] = faces);
        }
    }

    /// <summary>Moves the file's example to the place on the first two axes; a copy can't be moved.</summary>
    public void MoveExample(int index, Vector2 place)
    {
        if (index >= _file.Examples.Count)
        {
            return;
        }

        Edit(json =>
        {
            JsonArray examples = ExampleList(json);
            if (examples[index] is JsonObject example)
            {
                JsonArray? before = example["position"] as JsonArray;
                example["position"] = MakePosition(place, before);
            }
        });
    }

    /// <summary>Adds the clip as an example at the place, as a drop of a clip on the graph does, and chooses it.</summary>
    public void AddExample(string clip, Vector2 place)
    {
        int added = _file.Examples.Count;
        Edit(json =>
        {
            JsonArray position = MakePosition(place, null);
            JsonObject example = new() { ["clip"] = clip, ["position"] = position };
            ExampleList(json).Add(example);
        });
        Selected = Examples.FirstOrDefault(row => !row.IsCopy && row.Index == added);
    }

    /// <summary>Adds the clip as an example at the cursor, as Add example does.</summary>
    public void AddExampleAtCursor(string clip) => AddExample(clip, Cursor);

    /// <summary>Measures every example's place on the measuring axes from its clip.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void MeasureAll()
    {
        if (!CanMeasure)
        {
            return;
        }

        int count = _file.Examples.Count;
        Edit(json =>
        {
            for (int example = 0; example < count; example++)
            {
                Place(json, example, true, Vector2.Zero);
            }
        });
    }

    /// <summary>Lets the build join the examples by Delaunay's triangles again.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Triangulate() => IsManualFaces = false;

    /// <summary>Renames the axis, the parameter that sets it.</summary>
    internal void SetAxisName(int axis, string name) => Edit(json => EditAxis(json, axis, axisJson => axisJson["name"] = name));

    /// <summary>Sets an end of the axis's range: <c>minimum</c> or <c>maximum</c>.</summary>
    internal void SetAxisBound(int axis, string bound, float value) => Edit(json => EditAxis(json, axis, axisJson => axisJson[bound] = value));

    /// <summary>The name of the clip, by its index in the built blend space: its file's name.</summary>
    public string GetClipName(int clip)
    {
        if (_built is not { } space)
        {
            return "";
        }

        for (int example = 0; example < Math.Min(space.ExampleCount, _file.Examples.Count); example++)
        {
            if (space.GetClipIndex(example) == clip)
            {
                return System.IO.Path.GetFileNameWithoutExtension(_file.Examples[example].Clip);
            }
        }

        return "";
    }

    /// <summary>Removes the chosen example.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void RemoveSelected()
    {
        if (Selected is { IsCopy: false } row)
        {
            RemoveExample(row.Index);
        }
    }

    public void RemoveExample(int index)
    {
        if (index >= _file.Examples.Count)
        {
            return;
        }

        int chosen = Selected is { IsCopy: false } row ? row.Index : -1;
        Edit(json =>
        {
            ExampleList(json).RemoveAt(index);
            if (json["faces"] is JsonArray faces)
            {
                RemoveFacesThrough(faces, index);
            }
        });

        // The examples after the one removed move down a place, the chosen one with them.
        if (chosen > index)
        {
            Selected = Examples.FirstOrDefault(example => !example.IsCopy && example.Index == chosen - 1);
        }
        else if (chosen == index)
        {
            Selected = null;
        }
    }

    /// <summary>Drops the listed faces through the example removed and names the examples after it by their new places.</summary>
    private static void RemoveFacesThrough(JsonArray faces, int removed)
    {
        for (int face = faces.Count - 1; face >= 0; face--)
        {
            if (faces[face] is not JsonArray corners)
            {
                continue;
            }

            bool through = false;
            for (int corner = 0; corner < corners.Count; corner++)
            {
                int example = corners[corner] is JsonValue value && value.TryGetValue(out int named) ? named : -1;
                through |= example == removed;
                if (example > removed)
                {
                    corners[corner] = example - 1;
                }
            }

            if (through)
            {
                faces.RemoveAt(face);
            }
        }
    }

    /// <summary>Reads the file again and builds it, after an edit, an undo, a discard or a change on disk.</summary>
    public void Reload()
    {
        JsonObject json = ReadJson();
        _file = Deserialize(json);
        Build();
        int chosen = Selected is { IsCopy: false } row ? row.Index : -1;
        Selected = Examples.FirstOrDefault(example => !example.IsCopy && example.Index == chosen);
        Weigh();
        OnPropertyChanged(nameof(IsManualFaces));
        OnPropertyChanged(nameof(FacesIndex));
        OnPropertyChanged(nameof(FaceCount));
        OnPropertyChanged(nameof(SelectedRate));
        OnPropertyChanged(nameof(IsSelectedMeasured));
        OnPropertyChanged(nameof(CanMeasure));
        OnPropertyChanged(nameof(GridX));
        OnPropertyChanged(nameof(GridY));
        OnPropertyChanged(nameof(SyncIndex));
        OnPropertyChanged(nameof(PhasesSource));
        OnPropertyChanged(nameof(RootMotionIndex));
        OnPropertyChanged(nameof(Built));
        Revision++;
    }

    partial void OnCursorChanged(Vector2 value) => Weigh();

    public void Dispose()
    {
        _library?.Dispose();
        _library = null;
    }

    private void Build()
    {
        try
        {
            // Kept while the view is open, so an edit reads no clip again; it forgets what changes on disk.
            _library ??= new AnimationLibrary(_content, null, NullLogger.Instance);
            _built = BlendSpace.Build(Path, _file, _library);
            Problem = "";
        }
        catch (InvalidDataException exception)
        {
            _built = null;
            Problem = exception.Message;
        }

        ParameterNames = FindParameterNames();
        if (_built is not { } space)
        {
            List<BlendSpaceAxisRow> named = [];
            for (int axis = 0; axis < _file.Axes.Count; axis++)
            {
                BlendSpaceAxis fileAxis = _file.Axes[axis];
                named.Add(new BlendSpaceAxisRow(this, axis, fileAxis.Name, fileAxis.Measure, fileAxis.Minimum ?? 0, fileAxis.Maximum ?? 0));
            }

            Axes = named;
            Examples = [];
            Faces = [];
            Extrapolated = null;
            PhaseChoices = [BlendSpaceFile.Footsteps];
            return;
        }

        List<BlendSpaceAxisRow> axes = [];
        for (int axis = 0; axis < space.Axes.Count; axis++)
        {
            axes.Add(new BlendSpaceAxisRow(this, axis, space.Axes[axis].Name, space.Axes[axis].Measure, space.GetMinimum(axis), space.GetMaximum(axis)));
        }

        List<BlendSpaceExampleRow> examples = [];
        for (int example = 0; example < space.ExampleCount; example++)
        {
            bool isCopy = example >= _file.Examples.Count;
            int fileIndex = isCopy ? FindOriginal(space, example) : example;
            string clip = fileIndex < _file.Examples.Count ? _file.Examples[fileIndex].Clip : "";
            string name = System.IO.Path.GetFileNameWithoutExtension(clip);
            float x = space.GetPosition(example, 0);
            float y = space.Axes.Count > 1 ? space.GetPosition(example, 1) : 0;
            examples.Add(new BlendSpaceExampleRow(example, name, clip, new Vector2(x, y), isCopy));
        }

        Axes = axes;
        Examples = examples;
        Faces = space.Faces;
        Extrapolated = FindExtrapolated(space, examples);
        PhaseChoices = FindPhaseChoices(space);
    }

    /// <summary>The fastest example's place moved to the top of the speed axis's range, while the range reaches past it and the play keeps pace.</summary>
    private static BlendSpaceExampleRow? FindExtrapolated(BlendSpace space, List<BlendSpaceExampleRow> examples)
    {
        int axis = -1;
        for (int index = 0; index < Math.Min(space.Axes.Count, 2); index++)
        {
            if (space.Axes[index].Measure == BlendSpaceMeasure.Speed)
            {
                axis = index;
                break;
            }
        }

        if (axis < 0 || space.RootMotion == RootMotionMode.None || space.GetMaximum(axis) <= space.GetExampleMaximum(axis) + 1e-4f)
        {
            return null;
        }

        BlendSpaceExampleRow? fastest = null;
        foreach (BlendSpaceExampleRow row in examples)
        {
            float speed = axis == 0 ? row.Position.X : row.Position.Y;
            if (!row.IsCopy && speed >= space.GetExampleMaximum(axis) - 1e-4f)
            {
                fastest = row;
                break;
            }
        }

        if (fastest is null)
        {
            return null;
        }

        float top = space.GetMaximum(axis);
        Vector2 place = axis == 0 ? fastest.Position with { X = top } : fastest.Position with { Y = top };
        return fastest with { Index = -1, Position = place, IsCopy = true };
    }

    /// <summary>Footsteps, the file's phases, and the start of each of the clips' event names up to its last dot.</summary>
    private IReadOnlyList<string> FindPhaseChoices(BlendSpace space)
    {
        SortedSet<string> prefixes = new(StringComparer.Ordinal);
        foreach (Clip clip in space.Clips)
        {
            foreach (ClipEvent clipEvent in clip.Events)
            {
                int dot = clipEvent.Name.LastIndexOf('.');
                string prefix = dot > 0 ? clipEvent.Name[..(dot + 1)] : clipEvent.Name;
                prefixes.Add(prefix);
            }
        }

        if (_file.Phases != BlendSpaceFile.Footsteps)
        {
            prefixes.Add(_file.Phases);
        }

        return [BlendSpaceFile.Footsteps, .. prefixes];
    }

    private List<string> FindParameterNames()
    {
        SortedSet<string> names = new(StringComparer.Ordinal) { Animator.SpeedParameter, Animator.DirectionParameter };
        foreach (BlendSpaceAxis axis in _file.Axes)
        {
            if (axis.Name.Length > 0)
            {
                names.Add(axis.Name);
            }
        }

        return [.. names];
    }

    /// <summary>The clips' own root motion when they share one, else null.</summary>
    private RootMotionMode? FindClipsRootMotion()
    {
        if (_built is not { Clips.Count: > 0 } space)
        {
            return null;
        }

        RootMotionMode first = space.Clips[0].RootMotion;
        foreach (Clip clip in space.Clips)
        {
            if (clip.RootMotion != first)
            {
                return null;
            }
        }

        return first;
    }

    private BlendSpaceExample? FindSelected()
    {
        if (Selected is { IsCopy: false } row && row.Index < _file.Examples.Count)
        {
            return _file.Examples[row.Index];
        }

        return null;
    }

    private int GetGrid(int axis)
    {
        if (_file.Grid is { } grid && axis < grid.Count)
        {
            return grid[axis];
        }

        int axes = Math.Max(_file.Axes.Count, 1);
        return BlendSpace.GetDefaultGrid(axes);
    }

    private void SetGrid(int axis, int divisions)
    {
        if (divisions < 1 || axis >= _file.Axes.Count || divisions == GetGrid(axis))
        {
            return;
        }

        JsonArray grid = [];
        for (int index = 0; index < _file.Axes.Count; index++)
        {
            int kept = index == axis ? divisions : GetGrid(index);
            grid.Add(kept);
        }

        Edit(json => json["grid"] = grid);
    }

    /// <summary>Measures the example's place on the measuring axes from its clip, or writes the place it stands at.</summary>
    private void Place(JsonObject json, int index, bool measured, Vector2 place)
    {
        JsonArray examples = ExampleList(json);
        if (index >= examples.Count || examples[index] is not JsonObject example)
        {
            return;
        }

        JsonArray position = [];
        for (int axis = 0; axis < _file.Axes.Count; axis++)
        {
            bool measures = _file.Axes[axis].Measure != BlendSpaceMeasure.None;
            float? value = ReadPlace(example, axis);
            if (measured && measures)
            {
                value = null;
            }
            else if (!measured)
            {
                value = axis switch
                {
                    0 => place.X,
                    1 => place.Y,
                    _ => value,
                };
            }

            position.Add(value);
        }

        while (position.Count > 0 && position[^1] is null)
        {
            position.RemoveAt(position.Count - 1);
        }

        if (position.Count == 0)
        {
            example.Remove("position");
            return;
        }

        example["position"] = position;
    }

    private static float? ReadPlace(JsonObject example, int axis)
    {
        if (example["position"] is JsonArray position && axis < position.Count && position[axis] is JsonValue value && value.TryGetValue(out float place))
        {
            return place;
        }

        return null;
    }

    private void EditExample(int index, Action<JsonObject> change)
    {
        Edit(json =>
        {
            JsonArray examples = ExampleList(json);
            if (index < examples.Count && examples[index] is JsonObject example)
            {
                change(example);
            }
        });
    }

    private static void EditAxis(JsonObject json, int axis, Action<JsonObject> change)
    {
        if (json["axes"] is JsonArray axes && axis < axes.Count && axes[axis] is JsonObject axisJson)
        {
            change(axisJson);
        }
    }

    /// <summary>The file's example a copy at the back of a direction axis was made of: the first playing the same clip.</summary>
    private int FindOriginal(BlendSpace space, int copy)
    {
        int clip = space.GetClipIndex(copy);
        for (int example = 0; example < _file.Examples.Count; example++)
        {
            if (space.GetClipIndex(example) == clip)
            {
                return example;
            }
        }

        return 0;
    }

    private void Weigh()
    {
        if (_built is not { } space)
        {
            Weights = [];
            PhaseDock.Refresh();
            return;
        }

        float[] weights = new float[space.ExampleCount];
        float[] point = [Cursor.X, Cursor.Y, 0];
        ReadOnlySpan<float> place = point.AsSpan(0, space.Axes.Count);
        space.Weigh(place, weights);
        Weights = weights;
        PhaseDock.Refresh();
    }

    /// <summary>The place on the first two axes, keeping the third from <paramref name="before"/>, or its axis's least for a new example.</summary>
    private JsonArray MakePosition(Vector2 place, JsonArray? before)
    {
        JsonArray position = [place.X];
        if (Axes.Count > 1)
        {
            position.Add(place.Y);
        }

        if (Axes.Count > 2)
        {
            float third = Axes[2].Minimum;
            if (before is { Count: > 2 } && before[2] is JsonValue value && value.TryGetValue(out float kept))
            {
                third = kept;
            }

            position.Add(third);
        }

        return position;
    }

    private static JsonArray ExampleList(JsonObject json)
    {
        if (json["examples"] is JsonArray examples)
        {
            return examples;
        }

        JsonArray made = [];
        json["examples"] = made;
        return made;
    }

    private void Edit(Action<JsonObject> change)
    {
        JsonObject json = ReadJson();
        change(json);
        string text = json.ToJsonString(WriteOptions);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        _content.Edit(Path, bytes);
        Reload();
    }

    private BlendSpaceFile Deserialize(JsonObject json)
    {
        try
        {
            return json.Deserialize(AnimationJsonContext.Default.BlendSpaceFile) ?? new BlendSpaceFile();
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{Path} is not a blend space: {exception.Message}", exception);
        }
    }

    private JsonObject ReadJson()
    {
        byte[] bytes = _content.Read(Path);
        try
        {
            JsonNode? node = JsonNode.Parse(bytes, documentOptions: ReadOptions);
            if (node is null)
            {
                return [];
            }

            if (node is not JsonObject json)
            {
                throw new InvalidDataException($"{Path} is not a JSON object.");
            }

            return json;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{Path} is not valid JSON: {exception.Message}", exception);
        }
    }
}
