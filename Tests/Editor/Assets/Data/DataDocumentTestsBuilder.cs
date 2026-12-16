using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Assets.Data;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Assets.Tests.Data;

/// <summary>Builds a data document over Cellar.sldata in a temporary content folder, with a library that declares barrels.</summary>
internal sealed class DataDocumentTestsBuilder : IDisposable
{
    public const string Cellar = "Cellar.sldata";

    private readonly UnsavedContentTestsBuilder _files = new UnsavedContentTestsBuilder();
    private readonly DefinitionLibrary _definitions;

    public DataDocumentTestsBuilder()
    {
        _files.WithFile(Cellar, """{ "$schema": "../.schemas/data.schema.json", "type": "barrel", "id": "Barrel.Cellar", "litres": 80 }""");
        Content = _files.Build();
        TagRegistry tags = new TagRegistry();
        tags.Declare("Barrel.Cellar");
        RuleTypes rules = new RuleTypes(tags);
        JsonSerializerOptions options = rules.CreateJsonOptions();
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        JsonTypeInfo<Barrel> barrel = (JsonTypeInfo<Barrel>)options.GetTypeInfo(typeof(Barrel));
        _definitions = new DefinitionLibrary(null);
        _definitions.RegisterKind("barrel", barrel);
    }

    public UnsavedContent Content { get; }

    public DataDocumentTestsBuilder WithFile(string path, string text)
    {
        Content.Write(path, System.Text.Encoding.UTF8.GetBytes(text));
        return this;
    }

    public DataDocument Build()
    {
        return Build(Cellar);
    }

    public DataDocument Build(string path)
    {
        return new DataDocument(Content, _definitions, path);
    }

    public string ReadFile()
    {
        return _files.ReadFile(Cellar);
    }

    public void Dispose()
    {
        _files.Dispose();
    }
}
