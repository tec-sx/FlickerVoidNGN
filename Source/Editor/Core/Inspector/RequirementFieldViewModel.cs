using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Core.Inspector;

/// <summary>What a choice, an offer or an ability asks: its conditions, the check that is rolled for it, and what it says it needs.</summary>
public sealed class RequirementFieldViewModel : FieldViewModel
{
    private readonly RuleValueRoot _root;

    public RequirementFieldViewModel(JsonFieldValue whole, RuleValueRoot root, FindContentFiles? files)
        : base(whole)
    {
        _root = root;
        JsonFieldValue conditions = whole.GetChild("conditions", new JsonArray());
        JsonFieldValue check = whole.GetChild("check", string.Empty);
        List<FieldViewModel> fields = new List<FieldViewModel>();
        if (conditions.Type == typeof(JsonArray))
        {
            fields.Add(new JsonListFieldViewModel(conditions, files, root));
        }
        else
        {
            fields.Add(FieldFactory.Create(conditions, files));
        }

        fields.Add(FieldFactory.Create(check, files));
        JsonObject? held = root.Read() as JsonObject;
        if (held is not null && held["needs"] is not null)
        {
            JsonFieldValue needs = whole.GetChild("needs", null);
            fields.Add(FieldFactory.Create(needs, files));
        }

        Fields = fields;
    }

    public IReadOnlyList<FieldViewModel> Fields { get; }

    public override bool IsNested
    {
        get { return true; }
    }

    protected override void Show(object? value)
    {
        for (int i = 0; i < Fields.Count; i++)
        {
            Fields[i].Refresh();
        }
    }
}
