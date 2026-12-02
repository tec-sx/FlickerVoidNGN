using FlickerVoid.Engine.Ui.Xaml;

namespace FlickerVoid.Engine.Ui.Tests.Xaml;

public sealed class AssemblyResourcesTests : IDisposable
{
    private readonly AssemblyResourcesTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ShowsAPictureFromAFileOnDisk()
    {
        string picture = _builder.WritePicture("Picture.png", 3, 2);

        (float Width, float Height) shown = _builder.Show(picture);

        shown.Should().Be((3f, 2f));
    }

    [Fact]
    public void ShowsAPictureWrittenAgainUnderANewQuery()
    {
        string first = _builder.WritePicture("Picture.png", 3, 2, "?1");
        (float Width, float Height) before = _builder.Show(first);
        string second = _builder.WritePicture("Picture.png", 5, 4, "?2");

        (float Width, float Height) after = _builder.Show(second);

        before.Should().Be((3f, 2f));
        after.Should().Be((5f, 4f));
    }

    [Fact]
    public void ReadsADrivesPathWithAQueryAsTheFileWithoutIt()
    {
        Uri picture = new("C:/Users/Player/Saves/Picture.png?2", UriKind.RelativeOrAbsolute);

        string path = AssemblyResources.FilePathOf(picture);

        path.Should().Be(@"C:\Users\Player\Saves\Picture.png");
    }
}
