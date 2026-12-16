using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public sealed class DefinitionLibraryTestsBuilder : IDisposable
{
    public DefinitionLibraryTestsBuilder()
    {
        Resources = new TestResources();
        Tags = new TagRegistry();
        Rules = new RuleTypes(Tags);
        Json = new DefinitionLibraryTestsJson(Rules.CreateJsonOptions());
    }

    public TestResources Resources { get; }

    public TagRegistry Tags { get; }

    public RuleTypes Rules { get; }

    public DefinitionLibraryTestsJson Json { get; }

    public DefinitionLibraryTestsBuilder WithFile(string path, string json)
    {
        Resources.Files.Add(path, json);
        return this;
    }

    public DefinitionLibrary Build()
    {
        DefinitionLibrary library = new DefinitionLibrary(Resources.Resources);
        Rules.Definitions = library;
        library.RegisterKind("item", Json.ItemDefinition);
        return library;
    }

    public void Dispose()
    {
        Resources.Dispose();
    }
}
