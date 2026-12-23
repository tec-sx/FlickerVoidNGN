using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>A definition with conditions, effects and a requirement in the Data tab's form, and the tags Guest and Guest.Welcome.</summary>
internal sealed class JsonListFieldViewModelTestsBuilder
{
    private readonly RuleTypes _rules;
    private readonly JsonSerializerOptions _options;
    private readonly DataObjectViewModel _form;

    public JsonListFieldViewModelTestsBuilder()
    {
        TagRegistry tags = new TagRegistry();
        tags.Declare("Guest.Welcome");
        _rules = new RuleTypes(tags);
        _options = _rules.CreateJsonOptions();
        _options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        Offer = JsonSerializer.Deserialize<Sample>("""
            { "when": [ { "type": "hasTag", "tag": "Guest", "on": "instigator" }, { "type": "hour", "from": 8, "to": 17 } ],
              "then": [], "requires": { "conditions": [ { "type": "hasTag", "tag": "Guest" } ] } }
            """, _options)!;
        _form = new DataObjectViewModel("Offer", Offer, _options.GetTypeInfo(typeof(Sample)), CountEdit);
    }

    public Sample Offer { get; }

    public int Edits { get; private set; }

    public T Field<T>(string label)
        where T : FieldViewModel
    {
        return (T)_form.Fields.Single(field => field.Label == label);
    }

    /// <summary>The definition as its file would be written.</summary>
    public string Write()
    {
        return JsonSerializer.Serialize(Offer, _options);
    }

    private void CountEdit()
    {
        Edits++;
    }

    public sealed class Sample
    {
        public ConditionSet When { get; set; } = ConditionSet.Empty;

        public EffectList Then { get; set; } = EffectList.Empty;

        public Requirement Requires { get; set; } = new Requirement();
    }
}
