using FlickerVoid.EditorLegacy.Assets;
using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;
using FlickerVoid.EditorLegacy.Core.Cameras;
using FlickerVoid.EditorLegacy.Core.Overlays;
using FlickerVoid.EditorLegacy.Viewports;
using Arch.Core;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Rendering.Extraction;

namespace FlickerVoid.EditorLegacy.Tests;

/// <summary>Prototype characters in the editor's window: opening one, then another, as the viewport draws frames.</summary>
public sealed class MainWindowViewModelPrototypeTests : IDisposable
{
    private readonly MainWindowViewModelTestsBuilder _builder = new();

    [Fact]
    public void OpeningASecondQuadrupedFromTheFirstKeepsDrawing()
    {
        _builder.WriteSkeletons();
        CharacterPrototype settings = new() { Kind = PrototypeKind.Quadruped };
        string first = PrototypeCharacter.Create(_builder.Content, "Characters", "First", settings);
        string second = PrototypeCharacter.Create(_builder.Content, "Characters", "Second", settings);

        _builder.OpenInBrowser(first, AssetTypes.Character);
        Draw(10);
        _builder.OpenInBrowser(second, AssetTypes.Character);
        Draw(10);

        _builder.ViewModel.Character!.Document.Path.Should().Be(second);
    }

    [Fact]
    public void OpeningCharactersOneAfterAnotherKeepsTheLevelSetAside()
    {
        _builder.OpenStreet();
        _builder.WriteSkeletons();
        CharacterPrototype settings = new() { Kind = PrototypeKind.Humanoid };
        World world = _builder.ViewModel.Viewport.Scene.Game.World;
        Entity van = _builder.Find("Van");

        for (int index = 0; index < 4; index++)
        {
            string path = PrototypeCharacter.Create(_builder.Content, "Characters", $"Character{index}", settings);
            _builder.OpenInBrowser(path, AssetTypes.Character);
            Draw(2);

            world.Has<Undrawn>(van).Should().BeTrue($"the level stays aside when character {index} opens");
        }
    }

    [Fact]
    public void OpeningACreationFromACharacterKeepsTheLevelSetAside()
    {
        _builder.OpenStreet();
        _builder.WriteSkeletons();
        CharacterPrototype settings = new() { Kind = PrototypeKind.Humanoid };
        string character = PrototypeCharacter.Create(_builder.Content, "Characters", "Walker", settings);
        World world = _builder.ViewModel.Viewport.Scene.Game.World;
        Entity van = _builder.Find("Van");

        _builder.OpenInBrowser(character, AssetTypes.Character);
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Van, AssetTypes.Vehicle);

        world.Has<Undrawn>(van).Should().BeTrue();
        _builder.ViewModel.Character.Should().BeNull();
    }

    public void Dispose() => _builder.Dispose();

    private void Draw(int frames)
    {
        ViewportViewModel viewport = _builder.ViewModel.Viewport;
        ViewportInput input = default;
        for (int frame = 0; frame < frames; frame++)
        {
            viewport.Update(in input, 1 / 60f, 600);
            viewport.UpdateBuilding(1 / 60f, 800, 600, 1);
            OverlayBuilder overlay = new();
            viewport.BuildOverlay(overlay, 600);
        }
    }
}
