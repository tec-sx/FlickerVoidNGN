using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Rules;

/// <summary>
/// An act as a rule or a tree names it and who takes which role: <c>"act": "Acts/Dance.slact", "cast": { "Third": "target", "Crate":
/// "00000000000000a1" }</c>, by <c>instigator</c>, <c>target</c> or an id; roles left out are cast as the act's file says.
/// </summary>
internal sealed class ActCast
{
    public readonly string Act;

    private readonly EntityNames _names;
    private readonly string[] _roles;
    private readonly string[] _whom;
    private readonly Dictionary<string, Entity> _given = new Dictionary<string, Entity>(StringComparer.Ordinal);

    public ActCast(FieldReader fields, EntityNames names)
    {
        Act = fields.Text("act"u8, string.Empty);
        _names = names;
        List<string> roles = new List<string>();
        List<string> whom = new List<string>();
        JsonElement cast;
        if (fields.TryGet("cast"u8, out cast) && cast.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in cast.EnumerateObject())
            {
                string text = string.Empty;
                if (property.Value.ValueKind == JsonValueKind.String)
                {
                    text = property.Value.GetString()!;
                }

                EntityId id;
                if (text != "instigator" && text != "target" && !EntityId.TryParse(text, out id))
                {
                    fields.Tell("cast"u8, "gives " + property.Name + " to nobody: say instigator, target or an id.");
                    continue;
                }

                roles.Add(property.Name);
                whom.Add(text);
            }
        }

        _roles = roles.ToArray();
        _whom = whom.ToArray();
    }

    /// <summary>Who is given to the act by their roles' names, good until the next time it is asked.</summary>
    public IReadOnlyDictionary<string, Entity> Find(in RuleContext context)
    {
        _given.Clear();
        for (int i = 0; i < _roles.Length; i++)
        {
            Entity who = context.Target;
            EntityId id;
            if (_whom[i] == "instigator")
            {
                who = context.Instigator;
            }
            else if (EntityId.TryParse(_whom[i], out id))
            {
                who = _names.Find(id);
            }

            _given[_roles[i]] = who;
        }

        return _given;
    }
}
