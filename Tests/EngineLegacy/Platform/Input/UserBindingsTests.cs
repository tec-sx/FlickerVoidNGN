using System.Numerics;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Platform.Input;

using Silk.NET.Input;

namespace FlickerVoid.EngineLegacy.Platform.Tests.Input;

public sealed class UserBindingsTests : IDisposable
{
    private static readonly Tag Move = new("Input.Move");
    private static readonly Tag Use = new("Input.Use");
    private static readonly Tag ScanMode = new("Input.ScanMode");
    private static readonly Vector2 Up = new(0, 1);
    private static readonly Vector2 Left = new(-1, 0);
    private static readonly Vector2 Once = Vector2.UnitX;

    private readonly UserBindingsTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void GivesTheActionsTheProjectsMapWithoutAPlayersFile()
    {
        _builder.Build();

        InputMap map = _builder.Actions.Map;

        _builder.Problems.Should().BeEmpty();
        map.Actions.Select(action => action.Id).Should().Equal(Move, Use, ScanMode);
        map.FindAction(ScanMode)!.Bindings.Should().ContainSingle().Which.Key.Should().Be(Key.F);
        map.World.Should().Be(new Tag("Input.Context.World"));
        map.Contexts.Should().ContainSingle();
    }

    [Fact]
    public void ReadsThePlayersBindingsOverTheProjects()
    {
        _builder.WithPlayerFile("""
            { "type": "inputMap", "actions": [ { "id": "Input.ScanMode", "bindings": [ { "key": "G" } ] } ] }
            """);

        UserBindings bindings = _builder.Build();

        _builder.Actions.Map.FindAction(ScanMode)!.Bindings.Should().ContainSingle().Which.Key.Should().Be(Key.G);
        _builder.Actions.Map.FindAction(Move)!.Bindings.Should().HaveCount(4);
        bindings.Project.FindAction(ScanMode)!.Bindings.Should().ContainSingle().Which.Key.Should().Be(Key.F);
        bindings.IsChanged(ScanMode).Should().BeTrue();
        bindings.IsChanged(Move).Should().BeFalse();
    }

    [Fact]
    public void SkipsWhatThePlayersFileBindsThatTheProjectLacksAndReadsTheRest()
    {
        _builder.WithPlayerFile("""
            {
              "type": "inputMap",
              "actions": [
                { "id": "Input.Fly", "bindings": [ { "key": "Space" } ] },
                { "id": "Input.ScanMode", "bindings": [ { "key": "G" } ] }
              ]
            }
            """);

        _builder.Build();

        _builder.Problems.Should().ContainSingle().Which.Should().Contain("Input.Fly");
        _builder.Actions.Map.FindAction(ScanMode)!.Bindings[0].Key.Should().Be(Key.G);
    }

    [Fact]
    public void ReadsTheProjectsMapWhenThePlayersFileIsBroken()
    {
        _builder.WithPlayerFile("{ not json");

        _builder.Build();

        _builder.Problems.Should().ContainSingle();
        _builder.Actions.Map.FindAction(ScanMode)!.Bindings[0].Key.Should().Be(Key.F);
    }

    [Fact]
    public void BindsAKeyToAWayOfAnActionAndTellsTheActions()
    {
        UserBindings bindings = _builder.Build();
        int changes = 0;
        _builder.Actions.MapChanged += () => changes++;

        bindings.Bind(Move, Up, new InputBinding { Key = Key.Up });

        IReadOnlyList<InputBinding> move = _builder.Actions.Map.FindAction(Move)!.Bindings;
        move.Select(binding => binding.Key).Should().Equal(Key.Up, Key.S, Key.A, Key.D);
        move[0].Value.Should().Be(Up);
        changes.Should().Be(1);
        bindings.IsChanged(Move).Should().BeTrue();
        bindings.Project.FindAction(Move)!.Bindings[0].Key.Should().Be(Key.W, "the project's map stays as the game gave it");
    }

    [Fact]
    public void BindsAMouseButtonInPlaceOfAKey()
    {
        UserBindings bindings = _builder.Build();

        bindings.Bind(ScanMode, Once, new InputBinding { Button = MouseButton.Middle });

        InputBinding scanMode = _builder.Actions.Map.FindAction(ScanMode)!.Bindings[0];
        scanMode.Key.Should().BeNull();
        scanMode.Button.Should().Be(MouseButton.Middle);
    }

    [Fact]
    public void BindsAWayThePlayersBindingsLackSuchAsOneTheGameAddedSince()
    {
        _builder.WithPlayerFile("""
            {
              "type": "inputMap",
              "actions": [ { "id": "Input.Move", "bindings": [ { "key": "I", "value": [0, 1] }, { "key": "K", "value": [0, -1] } ] } ]
            }
            """);
        UserBindings bindings = _builder.Build();

        bindings.Bind(Move, Left, new InputBinding { Key = Key.J });

        IReadOnlyList<InputBinding> move = _builder.Actions.Map.FindAction(Move)!.Bindings;
        move.Select(binding => binding.Key).Should().Equal(Key.I, Key.K, Key.J);
        move[2].Value.Should().Be(Left);
    }

    [Fact]
    public void PutsAnActionBackToTheProjectsKeys()
    {
        UserBindings bindings = _builder.Build();
        bindings.Bind(ScanMode, Once, new InputBinding { Key = Key.G });

        bindings.Reset(ScanMode);

        _builder.Actions.Map.FindAction(ScanMode)!.Bindings[0].Key.Should().Be(Key.F);
        bindings.IsChanged(ScanMode).Should().BeFalse();
    }

    [Fact]
    public void SavesOnlyTheActionsBoundApartFromTheProjectAndReadsThemBack()
    {
        UserBindings bindings = _builder.Build();
        bindings.Bind(Move, Up, new InputBinding { Key = Key.Up });
        bindings.Bind(ScanMode, Once, new InputBinding { Key = Key.G });
        bindings.Reset(ScanMode);

        string? problem = bindings.Save();
        InputMap saved = _builder.ReadPlayerFile();
        _builder.Actions.Map = new InputMap();
        _builder.Build();

        problem.Should().BeNull();
        saved.Actions.Should().ContainSingle().Which.Id.Should().Be(Move);
        saved.Contexts.Should().BeEmpty();
        _builder.Actions.Map.FindAction(Move)!.Bindings[0].Key.Should().Be(Key.Up);
    }

    [Fact]
    public void RemovesThePlayersFileWhenNothingIsBoundApart()
    {
        UserBindings bindings = _builder.Build();
        bindings.Bind(ScanMode, Once, new InputBinding { Key = Key.G });
        bindings.Save();
        bool written = File.Exists(_builder.PlayerFile);
        bindings.Reset(ScanMode);

        bindings.Save();

        written.Should().BeTrue();
        File.Exists(_builder.PlayerFile).Should().BeFalse();
    }
}
