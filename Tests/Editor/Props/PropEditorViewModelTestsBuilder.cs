using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Props;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Props;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Tests.Props;

/// <summary>The prop creator opened from the content drawer on a new prop or on one of the extension's, over a project in a temporary folder.</summary>
internal sealed class PropEditorViewModelTestsBuilder : IDisposable
{
    public const string Path = "Props/Mine.slprop";
    public const int Width = 800;
    public const int Height = 600;

    private readonly MainWindowViewModelTestsBuilder _main = new MainWindowViewModelTestsBuilder();

    public MainWindowViewModel Main
    {
        get { return _main.ViewModel; }
    }

    public UnsavedContent Content
    {
        get { return _main.Content; }
    }

    public PropStage Stage
    {
        get { return (PropStage)Main.Viewport.Creation!; }
    }

    public PropEditorViewModelTestsBuilder WithFile(string path, string text)
    {
        _main.WithFile(path, text);
        return this;
    }

    /// <summary>What New makes.</summary>
    public PropEditorViewModel Build()
    {
        string text = PropPresets.WriteNew();
        return BuildFrom(text);
    }

    public PropEditorViewModel Build(string preset)
    {
        string file = System.IO.Path.Combine(AppContext.BaseDirectory, "Content/Extensions/Props", preset + ".slprop");
        string text = File.ReadAllText(file);
        return BuildFrom(text);
    }

    public PropEditorViewModel BuildFrom(string text)
    {
        _main.WithFile(Path, text);
        _main.OpenInBrowser(Path, AssetTypes.Prop);
        LookFromTheFront();
        return (PropEditorViewModel)Main.Creation!;
    }

    public JsonObject ReadFile(string path)
    {
        return (JsonObject)JsonNode.Parse(Content.Read(path), null, JsonFiles.DocumentOptions)!;
    }

    public string ReadText()
    {
        return Encoding.UTF8.GetString(Content.Read(Path));
    }

    /// <summary>The prop as the file says it, and that it says nothing wrong.</summary>
    public PropFile ReadProp()
    {
        List<string> problems = new List<string>();
        using JsonDocument document = JsonDocument.Parse(Content.Read(Path), JsonFiles.DocumentOptions);
        PropsExtension extension = Main.Viewport.Scene.Game.Modules.Get<PropsExtension>();
        PropFile file = PropFile.Read(document.RootElement, Path, extension.Props.Matter, problems)!;
        problems.Should().BeEmpty();
        return file;
    }

    public void Undo()
    {
        Content.GetHistory(Path).Undo();
    }

    public void LookFromTheFront()
    {
        Main.Viewport.Camera.LookAt(new Vector3(0, 0.45f, 0), 0.35f, -0.35f, 4);
    }

    public void Run(float seconds)
    {
        ViewportInput input = new ViewportInput(ViewportButtons.None, false, new HashSet<ViewportKey>(), Vector2.Zero, 0);
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 60);
        for (float at = 0; at < seconds; at += 1f / 60)
        {
            Stage.Advance(in input, 1f / 60);
            Main.Viewport.Scene.Game.Engine.Time.Advance(step);
            Main.Viewport.Scene.Game.RunFrame();
        }
    }

    /// <summary>What the view does in a frame after an edit: the scene and the prop's file are read again.</summary>
    public void Show()
    {
        Main.Viewport.Scene.ShowChanges();
        Main.Viewport.Scene.Game.RunFrame();
        Stage.Update();
    }

    public Vector2 Find(Vector3 place)
    {
        return Main.Viewport.Camera.Project(place, Width, Height);
    }

    public void Click(Vector3 place)
    {
        Drag(place, place);
    }

    public void Drag(Vector3 from, Vector3 to)
    {
        Vector2 start = Find(from);
        Vector2 end = Find(to);
        Stage.PointerMoved(start, Width, Height);
        Stage.PointerPressed(start, Width, Height);
        for (int i = 1; i <= 8 && start != end; i++)
        {
            Vector2 at = Vector2.Lerp(start, end, i / 8f);
            Stage.PointerMoved(at, Width, Height);
        }

        Stage.PointerReleased();
    }

    public void Dispose()
    {
        _main.Dispose();
    }
}
