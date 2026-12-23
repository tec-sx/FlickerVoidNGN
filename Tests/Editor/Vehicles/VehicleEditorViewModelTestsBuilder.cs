using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Vehicles;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Tests.Vehicles;

/// <summary>The vehicle creator opened from the content drawer on one of the extension's vehicles, over a project in a temporary folder.</summary>
internal sealed class VehicleEditorViewModelTestsBuilder : IDisposable
{
    public const string Path = "Vehicles/Mine.slvehicle";

    private readonly MainWindowViewModelTestsBuilder _main = new MainWindowViewModelTestsBuilder();

    public MainWindowViewModel Main
    {
        get { return _main.ViewModel; }
    }

    public UnsavedContent Content
    {
        get { return _main.Content; }
    }

    public VehicleStage Stage
    {
        get { return (VehicleStage)Main.Viewport.Creation!; }
    }

    public VehicleEditorViewModel Build(string preset)
    {
        string text = ReadPreset(preset);
        return BuildFrom(text);
    }

    public VehicleEditorViewModel BuildFrom(string text)
    {
        _main.WithFile(Path, text);
        _main.OpenInBrowser(Path, AssetTypes.Vehicle);
        return (VehicleEditorViewModel)Main.Creation!;
    }

    public static string ReadPreset(string name)
    {
        string file = System.IO.Path.Combine(AppContext.BaseDirectory, "Content/Extensions/Vehicles", name + ".slvehicle");
        return File.ReadAllText(file);
    }

    public JsonObject ReadFile()
    {
        return ReadFile(Path);
    }

    public JsonObject ReadFile(string path)
    {
        return (JsonObject)JsonNode.Parse(Content.Read(path))!;
    }

    public VehicleFile ReadVehicle()
    {
        string text = Encoding.UTF8.GetString(Content.Read(Path));
        List<string> problems = new List<string>();
        using JsonDocument document = JsonDocument.Parse(text);
        return VehicleFile.Read(document.RootElement, Path, problems)!;
    }

    public void Undo()
    {
        Content.GetHistory(Path).Undo();
    }

    public void Dispose()
    {
        _main.Dispose();
    }
}
