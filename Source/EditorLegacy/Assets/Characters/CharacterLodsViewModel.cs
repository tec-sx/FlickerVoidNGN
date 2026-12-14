using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// The Character tab's LODs (board 4): the levels from the whole character down, and the chosen one's switch size, the skeleton's
/// masks it drops and joints it keeps, its most weights and each part's mesh there.
/// </summary>
public sealed partial class CharacterLodsViewModel : ObservableObject
{
    private const float FirstSwitch = 0.35f;
    private const float NextSwitch = 1 / 3f;
    private const float Percent = 100;

    private readonly CharacterDocument _document;
    private readonly Func<SkeletonFile?> _skeleton;
    private bool _showing;
    private int _meshesLevel = -1;

    public CharacterLodsViewModel(CharacterDocument document, Func<SkeletonFile?> skeleton)
    {
        _document = document;
        _skeleton = skeleton;
        WeightChoices = [new(1), new(2), new(4), new(8)];
    }

    [ObservableProperty]
    public partial IReadOnlyList<CharacterLodRow> Rows { get; private set; } = [];

    /// <summary>The level whose settings show; the whole character, LOD 0, has none of its own.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLevel), nameof(SwitchBelowPercent), nameof(Drop), nameof(Keep))]
    public partial CharacterLodRow? Selected { get; set; }

    public bool HasLevel => Lod is not null;

    /// <summary>The skeleton's masks, which a level drops.</summary>
    public IReadOnlyList<string> MaskNames
    {
        get
        {
            if (_skeleton() is not { } skeleton)
            {
                return [];
            }

            return [.. skeleton.Masks.Keys];
        }
    }

    public IReadOnlyList<string> Drop => Lod?.Drop ?? [];

    /// <summary>The joints the chosen level keeps though its masks drop them, as their field sets them.</summary>
    public IReadOnlyList<string> Keep
    {
        get => Lod?.Keep ?? [];
        set
        {
            if (value.SequenceEqual(Keep))
            {
                return;
            }

            EditLod(lod =>
            {
                lod.Keep.Clear();
                lod.Keep.AddRange(value);
            });
        }
    }

    /// <summary>The share of the screen's height, in percent, the chosen level switches below.</summary>
    public float SwitchBelowPercent
    {
        get => (Lod?.SwitchBelow ?? 1) * Percent;
        set => EditLod(lod => lod.SwitchBelow = value / Percent);
    }

    public IReadOnlyList<CharacterWeightChoice> WeightChoices { get; }

    public ObservableCollection<CharacterLodMeshRow> Meshes { get; } = [];

    private CharacterLod? Lod
    {
        get
        {
            if (Selected is not { Level: > 0 } row || row.Level > _document.File.Lods.Count)
            {
                return null;
            }

            return _document.File.Lods[row.Level - 1];
        }
    }

    /// <summary>Shows the file as it is now, keeping the level chosen where it still is.</summary>
    public void Refresh()
    {
        int chosen = Selected?.Level ?? -1;
        CharacterFile file = _document.File;
        List<CharacterLodRow> rows = [];
        rows.Add(new CharacterLodRow(0, "LOD 0", CountJoints(0), file.Skinning.MaxWeights, "100 %"));
        for (int level = 1; level <= file.Lods.Count; level++)
        {
            CharacterLod lod = file.Lods[level - 1];
            string screen = string.Create(CultureInfo.InvariantCulture, $"{MathF.Round(lod.SwitchBelow * Percent):0} %");
            rows.Add(new CharacterLodRow(level, $"LOD {level}", CountJoints(level), lod.MaxWeights, screen));
        }

        Rows = rows;
        Selected = rows.FirstOrDefault(row => row.Level == chosen);

        // The row chosen may read the same while its level's lists changed.
        OnPropertyChanged(nameof(HasLevel));
        OnPropertyChanged(nameof(SwitchBelowPercent));
        OnPropertyChanged(nameof(Drop));
        OnPropertyChanged(nameof(Keep));
        OnPropertyChanged(nameof(MaskNames));
        ShowLevel();
    }

    public void DropMask(string mask) => EditLod(lod => AddOnce(lod.Drop, mask));

    [RelayCommand]
    private void RemoveDrop(string mask) => EditLod(lod => lod.Drop.Remove(mask));

    /// <summary>Adds a level past the last, switching at a third of its size with half its weights, and chooses it.</summary>
    [RelayCommand]
    private void AddLevel()
    {
        CharacterFile file = _document.File;
        CharacterLod lod = new() { SwitchBelow = FirstSwitch, MaxWeights = Math.Max(file.Skinning.MaxWeights / 2, 1) };
        if (file.Lods.Count > 0)
        {
            CharacterLod last = file.Lods[^1];
            lod.SwitchBelow = last.SwitchBelow * NextSwitch;
            lod.MaxWeights = Math.Max(last.MaxWeights / 2, 1);
        }

        List<CharacterLod> lods = [.. file.Lods, lod];
        int level = lods.Count;
        Write(lods);
        Selected = Rows.FirstOrDefault(row => row.Level == level);
    }

    [RelayCommand]
    private void ChooseMaxWeights(int weights) => EditLod(lod => lod.MaxWeights = weights);

    partial void OnSelectedChanged(CharacterLodRow? value) => ShowLevel();

    private void ShowLevel()
    {
        _showing = true;
        foreach (CharacterWeightChoice choice in WeightChoices)
        {
            choice.IsChosen = Lod is { } chosen && choice.Weights == chosen.MaxWeights;
        }

        if (Lod is not { } lod)
        {
            Meshes.Clear();
            _showing = false;
            return;
        }

        // The rows stay while the same parts are listed, so a share being typed keeps its box.
        IEnumerable<string> shown = Meshes.Select(static row => row.Part);
        if (shown.SequenceEqual(_document.File.Parts.Keys) && _meshesLevel == Selected!.Level)
        {
            foreach (CharacterLodMeshRow row in Meshes)
            {
                CharacterLodMesh mesh = lod.Meshes.GetValueOrDefault(row.Part) ?? new CharacterLodMesh();
                row.File = mesh.File;
                row.KeepPercent = mesh.Keep * Percent;
            }

            _showing = false;
            return;
        }

        Meshes.Clear();
        int level = Selected!.Level;
        _meshesLevel = level;
        foreach ((string part, CharacterPart found) in _document.File.Parts)
        {
            CharacterLodMesh mesh = lod.Meshes.GetValueOrDefault(part) ?? new CharacterLodMesh();
            string handMade = $"{Path.ChangeExtension(found.Mesh, null)}_{level}{Path.GetExtension(found.Mesh)}";
            Meshes.Add(new CharacterLodMeshRow(part, mesh.File, mesh.Keep * Percent, handMade, WriteMesh));
        }

        _showing = false;
    }

    private void WriteMesh(CharacterLodMeshRow row)
    {
        if (_showing)
        {
            return;
        }

        EditLod(lod => lod.Meshes[row.Part] = new CharacterLodMesh { File = row.File, Keep = row.KeepPercent / Percent });
    }

    private void EditLod(Action<CharacterLod> change)
    {
        if (Selected is not { Level: > 0 } row || Lod is null)
        {
            return;
        }

        List<CharacterLod> lods = Copy(_document.File.Lods);
        change(lods[row.Level - 1]);
        Write(lods);
    }

    private void Write(List<CharacterLod> lods)
    {
        System.Text.Json.Nodes.JsonNode? json = JsonSerializer.SerializeToNode(lods, AnimationJsonContext.Default.ListCharacterLod);
        _document.Edit(own => own["lods"] = json);
        WriteSimplified(lods);
    }

    /// <summary>
    /// Writes each skin's shares into its model's import settings, level by level, so the builder simplifies the model into the
    /// levels; a model whose shares are already there is left as it is.
    /// </summary>
    private void WriteSimplified(List<CharacterLod> lods)
    {
        foreach ((string name, CharacterPart part) in _document.File.Parts)
        {
            if (part.Kind != CharacterPartKind.Skin || part.Mesh.Length == 0)
            {
                continue;
            }

            System.Text.Json.Nodes.JsonArray shares = [];
            foreach (CharacterLod lod in lods)
            {
                CharacterLodMesh mesh = lod.Meshes.GetValueOrDefault(name) ?? new CharacterLodMesh();
                shares.Add(mesh.Keep);
            }

            string settings = ModelImportSettings.GetPath(part.Mesh);
            _document.EditBeside(settings, own => own["lods"] = shares);
        }
    }

    // The levels as plain copies, so an edit never changes the document's own until it is written.
    private static List<CharacterLod> Copy(List<CharacterLod> lods)
    {
        string text = JsonSerializer.Serialize(lods, AnimationJsonContext.Default.ListCharacterLod);
        return JsonSerializer.Deserialize(text, AnimationJsonContext.Default.ListCharacterLod) ?? [];
    }

    // The joints a level poses: the skeleton's, less those of the masks it and the levels before it drop, with the joints it keeps.
    private int CountJoints(int level)
    {
        if (_skeleton() is not { } skeleton)
        {
            return 0;
        }

        HashSet<string> dropped = new(StringComparer.Ordinal);
        for (int index = 0; index < level; index++)
        {
            foreach (string mask in _document.File.Lods[index].Drop)
            {
                if (skeleton.Masks.TryGetValue(mask, out SkeletonFileMask? found))
                {
                    SkeletonMasks.AddJoints(skeleton, found, dropped);
                }
            }
        }

        if (level > 0)
        {
            dropped.ExceptWith(_document.File.Lods[level - 1].Keep);
        }

        return skeleton.Joints.Count(joint => !dropped.Contains(joint.Name));
    }

    private static void AddOnce(List<string> list, string value)
    {
        if (!list.Contains(value))
        {
            list.Add(value);
        }
    }
}
