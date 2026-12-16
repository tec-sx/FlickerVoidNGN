using System;
using System.IO;

using Straylight.Editor.Projects;

namespace Straylight.Editor.Tests.Projects;

public sealed class RecentProjectsTests : IDisposable
{
    private readonly EditorProjectTestsBuilder _builder = new EditorProjectTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void KeepsTheNewestFirstAcrossRuns()
    {
        string file = Path.Combine(_builder.Folder, "Editor", "Recent.txt");
        RecentProjects recent = new RecentProjects(file);
        string first = Path.Combine(_builder.Folder, "A.slproject");
        string second = Path.Combine(_builder.Folder, "B.slproject");

        recent.Add(first);
        recent.Add(second);
        recent.Add(first);

        RecentProjects read = new RecentProjects(file);
        read.Paths.Should().Equal(first, second);
    }

    [Fact]
    public void KeepsOnlyTheNewestTen()
    {
        string file = Path.Combine(_builder.Folder, "Recent.txt");
        RecentProjects recent = new RecentProjects(file);

        for (int index = 0; index < RecentProjects.MostKept + 2; index++)
        {
            recent.Add(Path.Combine(_builder.Folder, "P" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".slproject"));
        }

        recent.Paths.Count.Should().Be(RecentProjects.MostKept);
        recent.Paths[0].Should().EndWith("P11.slproject");
    }

    [Fact]
    public void ForgetsAProjectTakenOff()
    {
        string file = Path.Combine(_builder.Folder, "Recent.txt");
        RecentProjects recent = new RecentProjects(file);
        string gone = Path.Combine(_builder.Folder, "Gone.slproject");
        recent.Add(gone);

        recent.Remove(gone);

        new RecentProjects(file).Paths.Should().BeEmpty();
    }
}
