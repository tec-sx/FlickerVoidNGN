using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>The form of a mug, in a library of two casks and four tags, counting its edits.</summary>
internal sealed class NamedValueTestsBuilder
{
    private readonly RuleTypes _rules;

    public NamedValueTestsBuilder()
    {
        Tags.Declare("Cask.Ale");
        Tags.Declare("Cask.Cider");
        Tags.Declare("Mug.Tin");
        Tags.Declare("Taste.Bitter");
        _rules = new RuleTypes(Tags);
        DefinitionLibrary library = new DefinitionLibrary(null);
        _rules.Definitions = library;
        library.Declare<Cask>();
        JsonSerializerOptions options = _rules.CreateJsonOptions();
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        library.RegisterKind("cask", (JsonTypeInfo<Cask>)options.GetTypeInfo(typeof(Cask)));
        library.RegisterKind("mug", (JsonTypeInfo<Mug>)options.GetTypeInfo(typeof(Mug)));
        library.Read("""{ "type": "cask", "id": "Cask.Ale" }""");
        library.Read("""{ "type": "cask", "id": "Cask.Cider" }""");
        library.Read("""{ "type": "mug", "id": "Mug.Tin", "name": { "key": "Mug.Tin.Name", "text": "Tin mug", "note": "A cheap one" }, "from": "Cask.Ale", "tastes": [ "Taste.Bitter" ] }""");
        library.Resolve();
        Mug = library.Get<Mug>(Tags.Get("Mug.Tin"));
        Form = new DataObjectViewModel("Mug", Mug, options.GetTypeInfo(typeof(Mug)), CountEdit);
    }

    public TagRegistry Tags { get; } = new TagRegistry();

    public Mug Mug { get; }

    public DataObjectViewModel Form { get; }

    public int Edits { get; private set; }

    public T Field<T>(string label)
        where T : FieldViewModel
    {
        return (T)Form.Fields.Single(field => field.Label == label);
    }

    private void CountEdit()
    {
        Edits++;
    }
}

public sealed class Cask : Definition
{
}

public sealed class Mug : Definition
{
    public Tag Taste;
    public DefinitionRef<Cask> From = new DefinitionRef<Cask>();
    public Tag[] Tastes = Array.Empty<Tag>();
}
