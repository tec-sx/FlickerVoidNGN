using System.Reflection;

using FlickerVoid.EngineLegacy.Ui.Xaml;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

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
    public void ReadsXamlFromTheSourceFolderInPlaceOfTheAssemblysCopy()
    {
        _builder.WriteSource("Views/Shapes.xaml", AssemblyResourcesTestsBuilder.Label("From the folder"));
        _builder.UseSourceFolder();

        string text = AssemblyResourcesTestsBuilder.LoadText("Views/Shapes.xaml");

        text.Should().Be("From the folder");
    }

    [Fact]
    public void ReadsXamlTheSourceFolderLacksFromTheAssembly()
    {
        _builder.UseSourceFolder();

        string text = AssemblyResourcesTestsBuilder.LoadText("Views/Shapes.xaml");

        text.Should().Be("The cellar key");
    }

    [Fact]
    public void MakesAViewAgainInPlaceWhenItsFileIsSavedKeepingItsDataContext()
    {
        _builder.WriteSource("Views/Label.xaml", AssemblyResourcesTestsBuilder.Label("Before"));
        _builder.UseSourceFolder();
        AssemblyResourcesTestsBuilder.ViewModel dataContext = new();
        Noesis.FrameworkElement content = _builder.ShowView("Views/Label.xaml", dataContext);

        _builder.WriteSource("Views/Label.xaml", AssemblyResourcesTestsBuilder.Label("After"));
        string text = _builder.ReloadUntilChanged(TimeSpan.FromSeconds(2));

        text.Should().Be("After");
        _builder.Shown.Should().BeSameAs(content, "Noesis makes the view again inside the same root");
        content.DataContext.Should().BeSameAs(dataContext);
    }

    [Fact]
    public void ReadsTheSourceFolderAnAssemblyNamesInItsMetadata()
    {
        string written = Path.Combine(Path.GetTempPath(), "Game", "Source", "Interface");
        Assembly assembly = AssemblyResourcesTestsBuilder.AssemblyNaming(written);

        string? folder = AssemblyResources.SourceFolderOf(assembly);

        folder.Should().Be(written);
    }

    [Fact]
    public void ReadsNoSourceFolderFromAnAssemblyThatNamesNone()
    {
        Assembly assembly = typeof(AssemblyResourcesTests).Assembly;

        string? folder = AssemblyResources.SourceFolderOf(assembly);

        folder.Should().BeNull();
    }

    [Fact]
    public void ReadsADrivesPathWithAQueryAsTheFileWithoutIt()
    {
        Uri picture = new("C:/Users/Player/Saves/Picture.png?2", UriKind.RelativeOrAbsolute);

        string path = AssemblyResources.FilePathOf(picture);

        path.Should().Be(@"C:\Users\Player\Saves\Picture.png");
    }
}
