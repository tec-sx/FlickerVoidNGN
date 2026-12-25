using Straylight.Framework.Texts;

namespace Straylight.Framework.Tests.Texts;

public sealed class TextManagerTestsBuilder : IDisposable
{
    public TextManagerTestsBuilder()
    {
        Resources = new TestResources();
    }

    public TestResources Resources { get; }

    public TextManagerTestsBuilder WithFile(string path, string json)
    {
        Resources.Files.Add(path, json);
        return this;
    }

    public TextManager Build()
    {
        return new TextManager(Resources.Resources, Resources.Configuration);
    }

    public void Dispose()
    {
        Resources.Dispose();
    }
}
