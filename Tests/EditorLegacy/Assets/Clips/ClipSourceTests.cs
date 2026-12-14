using FlickerVoid.EditorLegacy.Assets.Clips;
using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Clips;

public sealed class ClipSourceTests : IDisposable
{
    private readonly ClipSourceTestsBuilder _builder = new();

    [Fact]
    public void AModelsImportSettingsThatCantBeReadGiveTheMasksNoJoints()
    {
        _builder.WithFile("Models/Hero.glb", "").WithFile("Models/Hero.glb.fvimport", "{ \"skeleton\": [1, 2] }");
        ClipFile file = new() { Source = "Models/Hero.glb#Walk" };

        Func<string, IReadOnlyCollection<string>> masks = ClipSource.ReadMasks(_builder.Content, file);
        RawClip? take = ClipSource.Read(_builder.Content, file);

        masks("Hands").Should().BeEmpty();
        take.Should().BeNull();
    }

    public void Dispose() => _builder.Dispose();
}
