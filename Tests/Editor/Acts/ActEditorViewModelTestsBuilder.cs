using System;
using System.IO;
using System.Text.Json.Nodes;

using Straylight.Editor.Acts;
using Straylight.Editor.Assets;
using Straylight.Editor.Core.Projects;

namespace Straylight.Editor.Tests.Acts;

/// <summary>An act opened from the content drawer, over a project in a temporary folder.</summary>
internal sealed class ActEditorViewModelTestsBuilder : IDisposable
{
    public const string Path = "Acts/Mine.slact";

    private readonly MainWindowViewModelTestsBuilder _main = new MainWindowViewModelTestsBuilder();

    public ActEditorViewModelTestsBuilder()
    {
        string built = System.IO.Path.Combine(AppContext.BaseDirectory, "Content");
        GameCode code = GameCode.FromType(typeof(ActGameSetup), built);
        _main.WithGame(code);
    }

    public MainWindowViewModel Main
    {
        get { return _main.ViewModel; }
    }

    /// <summary>What New makes.</summary>
    public ActEditorViewModel Build()
    {
        string text = ActPresets.WriteNew(string.Empty);
        return BuildFrom(text);
    }

    public ActEditorViewModel BuildFrom(string text)
    {
        _main.WithFile(Path, text);
        _main.OpenInBrowser(Path, AssetTypes.Act);
        return (ActEditorViewModel)Main.Creation!;
    }

    /// <summary>The act's file as edited.</summary>
    public JsonObject Read()
    {
        return (JsonObject)JsonNode.Parse(_main.Content.Read(Path))!;
    }

    public JsonObject ReadVersion()
    {
        return (JsonObject)Read()["versions"]![0]!;
    }

    public void Undo()
    {
        _main.Content.GetHistory(Path).Undo();
    }

    public void Dispose()
    {
        _main.Dispose();
    }
}
