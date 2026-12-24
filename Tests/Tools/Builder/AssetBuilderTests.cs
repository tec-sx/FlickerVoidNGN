using Straylight.Tools.Builder.Caching;

namespace Straylight.Tools.Builder.Tests;

public sealed class AssetBuilderTests : IDisposable
{
    private readonly AssetBuilderTestsBuilder _files = new();

    public void Dispose()
    {
        _files.Dispose();
    }

    [Fact]
    public void ImportsFilesWithTheImporterForTheirExtension()
    {
        _files.WithSource("Notes/Hello.txt", "hello");
        AssetBuilder builder = _files.Build();

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Equal("Notes/Hello.txt");
        _files.ReadOutput("Notes/Hello.upper").Should().Be("HELLO");
        _files.OutputExists("Notes/Hello.txt").Should().BeFalse();
    }

    [Fact]
    public async Task TwoBuildersOfOneFolderBuildEachFileOnce()
    {
        for (int i = 0; i < 20; i++)
        {
            _files.WithSource("Texts/" + i + ".txt", "text " + i);
        }

        AssetBuilder builder = _files.Build();
        AssetBuilder other = _files.Build();

        BuildReport[] reports = await Task.WhenAll(Task.Run(() => _files.BuildAll(builder)), Task.Run(() => _files.BuildAll(other)));

        reports.Sum(report => report.Built.Count).Should().Be(20);
        reports.Sum(report => report.Skipped.Count).Should().Be(20);
        reports.Sum(report => report.Failed.Count).Should().Be(0);
    }

    [Fact]
    public void ABuildWithNothingToDoLeavesTheCacheAsItIs()
    {
        _files.WithSource("Text.txt", "text");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        string cache = Path.Combine(_files.OutputDirectory, BuildCache.FileName);
        DateTime then = DateTime.UtcNow.AddHours(-1);
        File.SetLastWriteTimeUtc(cache, then);

        _files.BuildAll(builder);

        File.GetLastWriteTimeUtc(cache).Should().BeCloseTo(then, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void TellsEachFileItBuildsAmongTheFilesToBuild()
    {
        _files.WithSource("A.txt", "a").WithSource("B.txt", "b").WithSource("C.txt", "c");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.WriteSource("A.txt", "a again");
        _files.WriteSource("C.txt", "c again");
        List<string> heard = [];

        builder.Build(_files.SourceDirectory, _files.OutputDirectory, (path, done, total) => heard.Add($"{path} {done}/{total}"));

        heard.Should().Equal("A.txt 0/2", "C.txt 1/2");
    }

    [Fact]
    public void LeavesHiddenFilesAndFoldersOut()
    {
        _files.WithSource(".schemas/scene.schema.json", "{}").WithSource(".imports", "A.txt|C:/a.txt").WithSource("A.txt", "a");
        AssetBuilder builder = _files.Build();

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Equal("A.txt");
    }

    [Fact]
    public void LeavesBlenderFilesAndTheirBackupsOut()
    {
        _files.WithSource("Vans/Van.blend", "b").WithSource("Vans/Van.blend1", "b").WithSource("Vans/Van.slvehicle", "{}");
        AssetBuilder builder = _files.Build();

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Equal("Vans/Van.slvehicle");
    }

    [Fact]
    public void CopiesFilesNoImporterTakes()
    {
        _files.WithSource("Scenes/Room.slscene", """{ "entities": [] }""");
        AssetBuilder builder = _files.Build();

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Equal("Scenes/Room.slscene");
        _files.ReadOutput("Scenes/Room.slscene").Should().Be("""{ "entities": [] }""");
    }

    [Fact]
    public void SkipsFilesThatHaveNotChanged()
    {
        _files.WithSource("A.txt", "a").WithSource("B.txt", "b");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.WriteSource("B.txt", "b2");

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Equal("B.txt");
        report.Skipped.Should().Equal("A.txt");
        _files.Importer.Imported.Should().Equal("A.txt", "B.txt", "B.txt");
        _files.ReadOutput("B.upper").Should().Be("B2");
    }

    [Fact]
    public void SkipsUnchangedFilesInANewBuilderFromTheCacheItLeftBehind()
    {
        _files.WithSource("A.txt", "a");
        _files.BuildAll(_files.Build());

        BuildReport report = _files.BuildAll(_files.Build());

        report.Skipped.Should().Equal("A.txt");
    }

    [Fact]
    public void RebuildsAFileWhenAFileItReadsChanges()
    {
        _files.WithSource("Room.txt", "room\ninclude Parts/Door.part").WithSource("Parts/Door.part", "door");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.WriteSource("Parts/Door.part", "red door");

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Contain("Room.txt");
        _files.ReadOutput("Room.upper").Should().Be("ROOM\nRED DOOR");
    }

    [Fact]
    public void RebuildsEverythingAnImporterMadeWhenItsVersionChanges()
    {
        _files.WithSource("A.txt", "a");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.Importer.Version = 2;

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Equal("A.txt");
    }

    [Fact]
    public void RebuildsAFileWhoseOutputWasDeleted()
    {
        _files.WithSource("A.txt", "a");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.DeleteOutput("A.upper");

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Equal("A.txt");
        _files.OutputExists("A.upper").Should().BeTrue();
    }

    [Fact]
    public void RemovesTheOutputsOfDeletedFiles()
    {
        _files.WithSource("A.txt", "a").WithSource("B.json", "{}");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.DeleteSource("A.txt");
        _files.DeleteSource("B.json");

        BuildReport report = _files.BuildAll(builder);

        report.Removed.Should().BeEquivalentTo("A.txt", "B.json");
        _files.OutputExists("A.upper").Should().BeFalse();
        _files.OutputExists("B.json").Should().BeFalse();
    }

    [Fact]
    public void KeepsAnOutputThatADeletedFileAndACurrentOneBothMake()
    {
        _files.WithSource("A.txt", "a");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.DeleteSource("A.txt");
        _files.WithSource("A.upper", "renamed");

        _files.BuildAll(builder);

        _files.ReadOutput("A.upper").Should().Be("renamed", "a renamed source still makes the output its old name made");
    }

    [Fact]
    public void AFailedFileKeepsItsLastOutputAndIsTriedAgainNextBuild()
    {
        _files.WithSource("A.txt", "a").WithSource("B.txt", "b");
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.WriteSource("A.txt", "fail");
        _files.WriteSource("B.txt", "b2");

        BuildReport failed = _files.BuildAll(builder);
        BuildReport again = _files.BuildAll(builder);

        failed.Failed.Should().ContainSingle().Which.Should().Be(new BuildFailure("A.txt", "The file asks to fail."));
        failed.Built.Should().Equal("B.txt");
        _files.ReadOutput("A.upper").Should().Be("A");
        again.Failed.Should().ContainSingle().Which.Path.Should().Be("A.txt");
    }

    [Fact]
    public void AFileReadFromOutsideTheSourceFolderFailsItsImport()
    {
        _files.WithSource("A.txt", "include ../Outside.part");
        AssetBuilder builder = _files.Build();

        BuildReport report = _files.BuildAll(builder);

        report.Failed.Should().ContainSingle().Which.Message.Should().Contain("outside");
    }

    [Fact]
    public void AnOutputFolderInsideTheSourceFolderThrows()
    {
        AssetBuilder builder = _files.Build();
        string output = Path.Combine(_files.SourceDirectory, "Built");

        Action build = () => builder.Build(_files.SourceDirectory, output);

        build.Should().Throw<ArgumentException>();
    }
}
