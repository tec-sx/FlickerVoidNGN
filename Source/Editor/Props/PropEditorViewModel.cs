using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Props;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Creations;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Matter;

namespace Straylight.Editor.Props;

/// <summary>
/// The panel of the prop creator: what is chosen of the prop, the props to start from, what it is made of, its colours, and how it
/// breaks and burns. How heavy it is and how it floats are read from the prop as the stage has it.
/// </summary>
public sealed partial class PropEditorViewModel : CreationViewModel, IPropEditing
{
    private readonly EditorScene _scene;
    private readonly PropMatterTable _matter;
    private readonly List<string> _problems = new List<string>();
    private PropFile _file;
    private PropStage? _stage;
    private string _refused = string.Empty;

    public PropEditorViewModel(UnsavedContent content, EditorScene scene, PropMatterTable matter, string path)
        : base(content, path, LucideIcons.Prop, "Prop")
    {
        _scene = scene;
        _matter = matter;
        PropPresetChoice[] presets = new PropPresetChoice[PropPresets.Count];
        for (int i = 0; i < presets.Length; i++)
        {
            presets[i] = new PropPresetChoice(this, i);
        }

        Presets = presets;
        string[] matters = new string[matter.Count];
        for (int i = 0; i < matters.Length; i++)
        {
            matters[i] = matter.Get(i).Name;
        }

        Matters = matters;
        string[] partMatters = new string[matters.Length + 1];
        partMatters[0] = "As the prop";
        matters.CopyTo(partMatters, 1);
        PartMatters = partMatters;
        _file = new PropFile(path);
        ListPaints();
        Read();
    }

    public IReadOnlyList<PropPresetChoice> Presets { get; }

    /// <summary>The prop as edited; another after each edit.</summary>
    public PropFile File
    {
        get { return _file; }
    }

    public ResourceManager Resources
    {
        get { return _scene.Game.Engine.Resources; }
    }

    public string Problems
    {
        get
        {
            string problems = string.Join("\n", _problems);
            return (problems + "\n" + _refused).Trim();
        }
    }

    public bool HasProblems
    {
        get { return Problems.Length > 0; }
    }

    /// <summary>The stage the prop stands on: it shows a part open when that is changed here, and tells what the prop weighs.</summary>
    public void Attach(PropStage stage)
    {
        _stage = stage;
        stage.Made += HandleMade;
    }

    public override void Dispose()
    {
        if (_stage is not null)
        {
            _stage.Made -= HandleMade;
        }

        base.Dispose();
    }

    /// <summary>Begins again from one of the presets, whole; one undo step brings back what was there.</summary>
    public void Start(int preset)
    {
        Part = null;
        _refused = string.Empty;
        _variant = string.Empty;
        JsonObject fields = PropPresets.Read(preset, Resources);
        Hold(fields);
        _stage?.ShowVariant();
    }

    /// <summary>The prop of a preset, for its picture; null when it can't be read.</summary>
    public PropFile? ReadPreset(int preset)
    {
        JsonObject fields = PropPresets.Read(preset, Resources);
        List<string> problems = new List<string>();
        string text = fields.ToJsonString();
        using JsonDocument document = JsonDocument.Parse(text);
        return PropFile.Read(document.RootElement, Path, _matter, problems);
    }

    public void Keep()
    {
        _refused = string.Empty;
        if (_file.Parts.Length > PropFile.MostParts)
        {
            _refused = "A prop has " + PropFile.MostParts + " parts at most, so this was left out.";
            Read();
            return;
        }

        PropCarpenter.DropLooks(_file);
        string text = PropFileWriter.Write(_file, _matter);
        JsonNode file = JsonNode.Parse(text)!;
        JsonObject fields = file.AsObject();
        Hold(fields);
    }

    protected override void Read()
    {
        string text = Fields.ToJsonString();
        _problems.Clear();
        using (JsonDocument document = JsonDocument.Parse(text))
        {
            PropFile? file = PropFile.Read(document.RootElement, Path, _matter, _problems);
            if (file is not null)
            {
                _file = file;
            }
        }

        if (_variant.Length > 0 && _file.FindVariant(_variant) < 0)
        {
            _variant = string.Empty;
        }

        ListParts();
        ReadColors();
        ShowPaint();
        OnPropertyChanged(string.Empty);
    }

    protected override void ShowPart()
    {
        ShowPaint();
        OnPropertyChanged(string.Empty);
    }

    private static Vector3 ReadVector(JsonArray? numbers, Vector3 otherwise)
    {
        if (numbers is null || numbers.Count < 3)
        {
            return otherwise;
        }

        return new Vector3((float)numbers[0]!, (float)numbers[1]!, (float)numbers[2]!);
    }

    private void HandleMade()
    {
        Measure();
        OnPropertyChanged(string.Empty);
    }
}
