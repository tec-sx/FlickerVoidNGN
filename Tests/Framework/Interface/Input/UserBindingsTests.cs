using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input.Tests;

public sealed class UserBindingsTests : IDisposable
{
    private static readonly Vector2 Up = new Vector2(0, 1);
    private static readonly Vector2 Left = new Vector2(-1, 0);
    private static readonly Vector2 Once = Vector2.UnitX;

    private ActionManagerTestsBuilder _builder = new ActionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void GivesTheActionsTheProjectsMapWithoutAPlayersFile()
    {
        _builder.Build();

        InputMap map = _builder.Input.Map;

        _builder.Warnings().Should().BeEmpty();
        map.Actions.Count.Should().Be(9);
        map.FindAction(_builder.Tag("Input.Interact"))!.Bindings.Should().Equal(InputBinding.OfKey(Key.E));
        _builder.Input.Bindings.IsChanged(_builder.Tag("Input.Interact")).Should().BeFalse();
    }

    [Fact]
    public void ReadsThePlayersBindingsOverTheProjects()
    {
        _builder.WithPlayersBindings("""
            { "actions": [ { "id": "Input.Interact", "bindings": [ { "key": "G" } ] } ] }
            """);
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");

        _builder.Input.Map.FindAction(interact)!.Bindings.Should().Equal(InputBinding.OfKey(Key.G));
        _builder.Input.Map.FindAction(_builder.Tag("Input.Move"))!.Bindings.Count.Should().Be(5);
        _builder.Input.Bindings.Project.FindAction(interact)!.Bindings.Should().Equal(InputBinding.OfKey(Key.E));
        _builder.Input.Bindings.IsChanged(interact).Should().BeTrue();
        _builder.Input.Bindings.IsChanged(_builder.Tag("Input.Move")).Should().BeFalse();
        _builder.Press(Key.G);
        _builder.Frame();
        _builder.Input.WasPressed(interact).Should().BeTrue();
    }

    [Fact]
    public void SkipsWhatThePlayersFileBindsThatTheProjectLacksAndReadsTheRest()
    {
        _builder.WithPlayersBindings("""
            {
              "actions": [
                { "id": "Input.Fly", "bindings": [ { "key": "Space" } ] },
                { "id": "Input.Interact", "bindings": [ { "key": "G" } ] }
              ]
            }
            """);

        _builder.Build();

        _builder.Warnings().Should().Contain("Input.Fly");
        _builder.Input.Map.FindAction(_builder.Tag("Input.Interact"))!.Bindings[0].Should().Be(InputBinding.OfKey(Key.G));
        _builder.Input.Map.FindAction(_builder.Game.Tags.Get("Input.Fly")).Should().BeNull();
    }

    [Fact]
    public void ReadsTheProjectsMapWhenThePlayersFileIsBroken()
    {
        _builder.WithPlayersBindings("{ not json");

        _builder.Build();

        _builder.Warnings().Should().Contain(ActionManagerTestsBuilder.BindingsPath);
        _builder.Input.Map.FindAction(_builder.Tag("Input.Interact"))!.Bindings[0].Should().Be(InputBinding.OfKey(Key.E));
    }

    [Fact]
    public void BindsAKeyToAWayOfAnActionAndTheActionsFollowAtOnce()
    {
        _builder.Build();
        Tag move = _builder.Tag("Input.Move");
        int version = _builder.Input.MapVersion;

        _builder.Input.Bindings.Bind(move, Up, InputBinding.OfKey(Key.Up));

        List<InputBinding> bindings = _builder.Input.Map.FindAction(move)!.Bindings;
        bindings[0].Should().Be(InputBinding.OfKey(Key.Up, Up));
        bindings[1].Should().Be(InputBinding.OfKey(Key.A, Left));
        bindings.Count.Should().Be(5);
        _builder.Input.MapVersion.Should().BeGreaterThan(version);
        _builder.Input.Bindings.IsChanged(move).Should().BeTrue();
        _builder.Input.Bindings.Project.FindAction(move)!.Bindings[0].Should().Be(InputBinding.OfKey(Key.W, Up), "the project's map stays as the game gave it");
        _builder.Press(Key.Up);
        _builder.Frame();
        _builder.Input.GetVector(move).Should().Be(Up);
    }

    [Fact]
    public void BindsAMouseButtonInPlaceOfAKey()
    {
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");

        _builder.Input.Bindings.Bind(interact, Once, InputBinding.OfMouseButton(MouseButton.Middle));

        _builder.Input.Map.FindAction(interact)!.Bindings.Should().Equal(InputBinding.OfMouseButton(MouseButton.Middle));
    }

    [Fact]
    public void BindsAPadsButtonApartFromTheKeysAndMouse()
    {
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");

        _builder.Input.Bindings.Bind(interact, Once, InputBinding.OfGamepadButton(GamepadButton.North));
        _builder.Input.Bindings.Bind(interact, Once, InputBinding.OfGamepadButton(GamepadButton.West));

        _builder.Input.Map.FindAction(interact)!.Bindings.Should().Equal(
            InputBinding.OfKey(Key.E), InputBinding.OfGamepadButton(GamepadButton.West));
    }

    [Fact]
    public void BindsAWayThePlayersBindingsLackSuchAsOneTheGameAddedSince()
    {
        _builder.WithPlayersBindings("""
            { "actions": [ { "id": "Input.Move", "bindings": [ { "key": "I", "value": [0, 1] }, { "key": "K", "value": [0, -1] } ] } ] }
            """);
        _builder.Build();
        Tag move = _builder.Tag("Input.Move");

        _builder.Input.Bindings.Bind(move, Left, InputBinding.OfKey(Key.J));

        _builder.Input.Map.FindAction(move)!.Bindings.Should().Equal(
            InputBinding.OfKey(Key.I, Up), InputBinding.OfKey(Key.K, new Vector2(0, -1)), InputBinding.OfKey(Key.J, Left));
    }

    [Fact]
    public void PutsAnActionBackToTheProjectsKeys()
    {
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");
        _builder.Input.Bindings.Bind(interact, Once, InputBinding.OfKey(Key.G));

        _builder.Input.Bindings.Reset(interact);

        _builder.Input.Map.FindAction(interact)!.Bindings.Should().Equal(InputBinding.OfKey(Key.E));
        _builder.Input.Bindings.IsChanged(interact).Should().BeFalse();
    }

    [Fact]
    public void FindsTheActionAKeyWouldClashWithInTheBindingsAsTheyAre()
    {
        _builder.Build();
        Tag hub = _builder.Tag("Input.Hub");

        Tag before = _builder.Input.Bindings.FindClash(hub, InputBinding.OfKey(Key.G));
        _builder.Input.Bindings.Bind(_builder.Tag("Input.Interact"), Once, InputBinding.OfKey(Key.G));
        Tag after = _builder.Input.Bindings.FindClash(hub, InputBinding.OfKey(Key.G));

        before.IsNone.Should().BeTrue();
        after.Should().Be(_builder.Tag("Input.Interact"));
    }

    [Fact]
    public void SavesOnlyTheActionsBoundApartFromTheProjectAndReadsThemBack()
    {
        _builder.Build();
        Tag move = _builder.Tag("Input.Move");
        Tag interact = _builder.Tag("Input.Interact");
        _builder.Input.Bindings.Bind(move, Up, InputBinding.OfKey(Key.Up));
        _builder.Input.Bindings.Bind(interact, Once, InputBinding.OfKey(Key.G));
        _builder.Input.Bindings.Reset(interact);

        string? problem = _builder.Input.Bindings.Save();
        string saved = _builder.Game.Engine.Resources.ReadText(ActionManagerTestsBuilder.BindingsPath);
        _builder.Dispose();
        _builder = new ActionManagerTestsBuilder();
        _builder.WithPlayersBindings(saved);
        _builder.Build();

        problem.Should().BeNull();
        saved.Should().Contain("Input.Move").And.NotContain("Input.Interact").And.NotContain("contexts");
        _builder.Input.Map.FindAction(_builder.Tag("Input.Move"))!.Bindings[0].Should().Be(InputBinding.OfKey(Key.Up, Up));
    }

    [Fact]
    public void RemovesThePlayersFileWhenNothingIsBoundApart()
    {
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");
        _builder.Input.Bindings.Bind(interact, Once, InputBinding.OfKey(Key.G));
        _builder.Input.Bindings.Save();
        bool written = _builder.Files.Exists(ActionManagerTestsBuilder.BindingsPath);
        _builder.Input.Bindings.Reset(interact);

        _builder.Input.Bindings.Save();

        written.Should().BeTrue();
        _builder.Files.Exists(ActionManagerTestsBuilder.BindingsPath).Should().BeFalse();
    }

    [Fact]
    public void WithoutAFileTheBindingsLastAsLongAsTheGameAndSavingSaysWhy()
    {
        _builder.WithoutBindingsFile();
        _builder.Build();
        _builder.Input.Bindings.Bind(_builder.Tag("Input.Interact"), Once, InputBinding.OfKey(Key.G));

        string? problem = _builder.Input.Bindings.Save();

        problem.Should().NotBeNull();
        _builder.Input.Map.FindAction(_builder.Tag("Input.Interact"))!.Bindings[0].Should().Be(InputBinding.OfKey(Key.G));
    }
}
