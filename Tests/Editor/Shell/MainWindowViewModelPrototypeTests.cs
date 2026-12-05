using FlickerVoid.Editor.Assets;
using FlickerVoid.Editor.Assets.Characters.Prototypes;
using FlickerVoid.Editor.Core.Cameras;
using FlickerVoid.Editor.Core.Overlays;
using FlickerVoid.Editor.Viewports;
using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Editor.Tests;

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
