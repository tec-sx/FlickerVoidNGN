using System;
using System.IO;
using System.Text;

namespace Straylight.Editor.Assets.Tests;

public sealed class ContentManagerTests : IDisposable
{
    private readonly ContentManagerTestsBuilder _builder = new ContentManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void WritesAGameFileToTheSourceContentAsWellAsTheBuilt()
    {
        ContentManager content = _builder.Build();
        byte[] material = Encoding.UTF8.GetBytes("{ \"parameters\": {} }");

        content.Write("Materials/Brick.slmat", material);

        File.Exists(Path.Combine(_builder.Source, "Materials", "Brick.slmat")).Should().BeTrue("the copied content is lost when the game builds again");
        File.Exists(Path.Combine(_builder.Built, "Materials", "Brick.slmat")).Should().BeTrue();
    }

    [Fact]
    public void LeavesTheEnginesFilesOutOfTheSourceContent()
    {
        ContentManager content = _builder.Build();
        byte[] material = Encoding.UTF8.GetBytes("{ \"parameters\": {} }");

        content.Write("Engine/Rendering/Materials/Brass.slmat", material);

        Directory.Exists(Path.Combine(_builder.Source, "Engine")).Should().BeFalse();
    }

    [Fact]
    public void DeletesAGameFileFromTheSourceContentToo()
    {
        ContentManager content = _builder.Build();
        byte[] material = Encoding.UTF8.GetBytes("{ \"parameters\": {} }");
        content.Write("Brick.slmat", material);

        content.Delete("Brick.slmat");

        File.Exists(Path.Combine(_builder.Source, "Brick.slmat")).Should().BeFalse();
    }
}
