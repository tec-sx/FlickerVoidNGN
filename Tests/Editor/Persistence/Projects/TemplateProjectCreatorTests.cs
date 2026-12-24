using Straylight.Editor.Persistence.Projects;

namespace Straylight.Editor.Tests.Persistence.Projects;

public sealed class TemplateProjectCreatorTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("straylight-projects-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void Create_MakesAProjectTheEditorFinds()
    {
        TemplateProjectCreator creator = new TemplateProjectCreator();

        string file = creator.Create("Harbour", _folder);

        File.Exists(file).Should().BeTrue();
        EditorProject.FindIn(Path.Combine(_folder, "Harbour")).Should().Equal(file);
    }
}
