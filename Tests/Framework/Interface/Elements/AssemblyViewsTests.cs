using System.Reflection;

namespace Straylight.Framework.Elements.Tests;

/// <summary>Views from an assembly and from the folder they are written in.</summary>
public sealed class AssemblyViewsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "straylight-views-" + Guid.NewGuid().ToString("N"));
    private readonly AssemblyViews _views = new AssemblyViews();
    private readonly Assembly _assembly = typeof(AssemblyViewsTests).Assembly;

    public AssemblyViewsTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "Parts"));
    }

    [Fact]
    public void AnAssemblysFilesAreFoundByTheirPaths()
    {
        _views.Add(_assembly, null);

        _views.GetViews().Should().Equal("Parts/Shipped.slview");
        _views.ReadText("Parts/Shipped.slview").Should().StartWith("<Box");
        _views.ReadBytes("Parts/Shipped.slview").Should().NotBeEmpty();
        _views.ReadText("Parts/Lost.slview").Should().BeNull();
    }

    [Fact]
    public void TheFolderIsReadBeforeTheAssemblyAndHoldsNewFilesToo()
    {
        Write("Parts/Shipped.slview", "<Row/>");
        Write("Parts/New.slview", "<Column/>");

        _views.Add(_assembly, _folder);

        _views.GetViews().Should().Equal("Parts/New.slview", "Parts/Shipped.slview");
        _views.ReadText("Parts/Shipped.slview").Should().Be("<Row/>");
    }

    [Fact]
    public async Task ASavedFileIsToldOfOnce()
    {
        _views.Add(_assembly, _folder);
        Write("Parts/Shipped.slview", "<Row/>");

        List<string> saved = [];
        for (int i = 0; i < 200 && saved.Count == 0; i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            _views.CollectSaved(saved);
        }

        saved.Should().Equal("Parts/Shipped.slview");
    }

    public void Dispose()
    {
        _views.Dispose();
        Directory.Delete(_folder, true);
    }

    private void Write(string path, string text)
    {
        File.WriteAllText(Path.Combine(_folder, path), text);
    }
}
