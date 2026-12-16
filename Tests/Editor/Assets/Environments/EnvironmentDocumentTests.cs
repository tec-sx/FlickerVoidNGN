using System;
using System.IO;
using System.Text;

using Straylight.Editor.Assets.Environments;
using Straylight.Editor.Core.Curves;

namespace Straylight.Editor.Assets.Tests.Environments;

public sealed class EnvironmentDocumentTests : IDisposable
{
    private const string Path = "Environments/Yard.slenv";

    private const string Yard = "{ \"values\": { \"ambient\": { \"keys\": [ { \"time\": 0, \"value\": 0.1 } ] } } }";

    private readonly string _folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.IO.Path.GetRandomFileName());
    private readonly UnsavedContent _content;

    public EnvironmentDocumentTests()
    {
        string environments = System.IO.Path.Combine(_folder, "Environments");
        Directory.CreateDirectory(environments);
        File.WriteAllText(System.IO.Path.Combine(environments, "Yard.slenv"), Yard);
        ContentManager manager = new ContentManager(_folder);
        _content = new UnsavedContent(manager);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void ReadsTheFilesCurves()
    {
        EnvironmentDocument document = new EnvironmentDocument(_content, Path);

        document.Environment.Numbers["ambient"].Keys.Should().ContainSingle().Which.Value.Should().BeApproximately(0.1f, 1e-5f);
    }

    [Fact]
    public void HoldsAnEditUnsavedAsOneUndoStep()
    {
        EnvironmentDocument document = new EnvironmentDocument(_content, Path);
        CurveKey key = new CurveKey();
        key.Time = 12;
        key.Value = 0.4f;
        document.Environment.Numbers["exposure"] = new Curve(new CurveKey[] { key });

        document.Hold();

        _content.IsUnsaved(Path).Should().BeTrue();
        string held = Encoding.UTF8.GetString(_content.Read(Path));
        held.Should().Contain("\"exposure\": { \"keys\": [ { \"time\": 12, \"value\": 0.4 } ] }");
        File.ReadAllText(System.IO.Path.Combine(_folder, Path)).Should().Be(Yard);
        _content.GetHistory(Path).Undo().Should().BeTrue();
        _content.IsUnsaved(Path).Should().BeFalse();
    }
}
