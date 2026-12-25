using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Creations;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>
/// The panel of the vehicle creator: the vehicles to start from, its colours, its size, its engine, how it holds the road and rides, and
/// what is chosen of it. A number that follows from another is worked out: a longer wheelbase stretches the body, larger wheels lift
/// it, and a heavier vehicle brakes harder.
/// </summary>
public sealed partial class VehicleEditorViewModel : CreationViewModel, IVehicleEditing
{
    private readonly EditorScene _scene;
    private readonly List<string> _problems = new List<string>();
    private readonly List<VehicleFault> _faults = new List<VehicleFault>();
    private VehicleFile _file;

    public VehicleEditorViewModel(UnsavedContent content, EditorScene scene, string path)
        : base(content, path, LucideIcons.Vehicle, "Vehicle")
    {
        _scene = scene;
        VehiclePresetChoice[] presets = new VehiclePresetChoice[VehiclePresets.Count];
        for (int i = 0; i < presets.Length; i++)
        {
            presets[i] = new VehiclePresetChoice(this, i);
        }

        Presets = presets;
        _file = new VehicleFile(path);
        Read();
    }

    public IReadOnlyList<VehiclePresetChoice> Presets { get; }

    /// <summary>The vehicle as edited; another after each edit.</summary>
    public VehicleFile File
    {
        get { return _file; }
    }

    public string ChosenId
    {
        get
        {
            if (Part is null)
            {
                return string.Empty;
            }

            return Part.Id;
        }
    }

    public bool IsBoat
    {
        get { return _file.Boat is not null; }
    }

    public bool HasWheels
    {
        get { return _file.Wheels.Count > 0; }
    }

    /// <summary>What is wrong in the file, what its parts name that is missing, and where one stands to get in, a line each.</summary>
    public string Problems
    {
        get
        {
            string problems = string.Join("\n", _problems);
            string missing = Tell(VehicleFaultType.Material, VehicleFaultType.Sound);
            return (problems + "\n" + missing).Trim();
        }
    }

    public bool HasProblems
    {
        get { return Problems.Length > 0; }
    }

    public string BalanceProblems
    {
        get { return Tell(VehicleFaultType.Balance, VehicleFaultType.Balance); }
    }

    public string PullProblems
    {
        get { return Tell(VehicleFaultType.Pull, VehicleFaultType.Pull); }
    }

    public string SeatProblems
    {
        get { return Tell(VehicleFaultType.Seat, VehicleFaultType.Seat); }
    }

    /// <summary>Begins again from one of the presets, whole; one undo step brings back what was there.</summary>
    public void Start(int preset)
    {
        Part = null;
        JsonObject fields = VehiclePresets.Read(preset);
        Hold(fields);
    }

    public void Keep()
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            _file.Write(writer);
        }

        JsonNode file = JsonNode.Parse(stream.ToArray())!;
        Hold(file.AsObject());
    }

    protected override void Read()
    {
        string text = Fields.ToJsonString();
        _problems.Clear();
        using (JsonDocument document = JsonDocument.Parse(text))
        {
            VehicleFile? file = VehicleFile.Read(document.RootElement, Path, _problems);
            if (file is not null)
            {
                _file = file;
            }
        }

        _faults.Clear();
        VehicleCheck.Find(_file, _scene.Game.Engine.Resources, _faults);
        ListParts();
        ReadColors();
        OnPropertyChanged(string.Empty);
    }

    protected override void ShowPart()
    {
        OnPropertyChanged(string.Empty);
    }

    private string Tell(VehicleFaultType type, VehicleFaultType other)
    {
        string told = string.Empty;
        for (int i = 0; i < _faults.Count; i++)
        {
            if (_faults[i].Type != type && _faults[i].Type != other)
            {
                continue;
            }

            if (told.Length > 0)
            {
                told += "\n";
            }

            string text = _faults[i].Text;
            told += char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        return told;
    }
}
