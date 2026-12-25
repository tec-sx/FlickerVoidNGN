using Straylight.Editor.Assets.Setups;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Tests.Setups.Files;

namespace Straylight.Editor.Assets.Tests.Setups;

public sealed class SetupDocumentTests : IDisposable
{
    private const string Path = "Animations/Keeper.slanim";

    private readonly UnsavedContentTestsBuilder _files = new UnsavedContentTestsBuilder();

    public void Dispose()
    {
        _files.Dispose();
    }

    [Fact]
    public void PutsOnlyWhatIsEditedInTheFileAndKeepsTheDefaultsWrittenByHand()
    {
        const string file = "// Bows at the bar.\n" + SetupTypesTestsBuilder.Keeper;
        UnsavedContent content = _files.WithFile(Path, file).Build();
        SetupTypes types = new SetupTypesTestsBuilder().Build();
        SetupDocument document = new SetupDocument(content, types, Path);

        document.Setup.Comments[0].Text = "Feet first";
        document.Setup.Timelines["Keeper.Bow"].Lanes[0].Clips[0].BlendIn = 0.4f;
        document.Hold();
        content.Save(Path);

        _files.ReadFile(Path).Should().Be(file.Replace("Feet last", "Feet first").Replace("\"blendIn\": 0.2", "\"blendIn\": 0.4"));
    }
}
