using System;
using System.Collections.Generic;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Files;

/// <summary>Reads what a version asks of where everybody stands, each kind with the fields it takes.</summary>
internal sealed class ActNeedReader
{
    private const float MostMetres = 20;

    private static readonly string[] Kinds = new string[] { "distance", "side", "heights", "backed", "beside" };

    private static readonly string[] Sides = new string[] { "front", "right", "behind", "left" };

    private readonly TagRegistry _tags;
    private readonly string[] _people;
    private readonly string[] _roles;
    private ActNeedType _kind;

    public ActNeedReader(ActFile file, TagRegistry tags)
    {
        _tags = tags;
        _roles = new string[file.Roles.Length];
        for (int i = 0; i < _roles.Length; i++)
        {
            _roles[i] = file.Roles[i].Name;
        }

        _people = _roles.AsSpan(0, file.People).ToArray();
    }

    /// <summary>The fields each kind takes, by its name, for tools.</summary>
    public Dictionary<string, RuleForm> ReadForms()
    {
        Dictionary<string, RuleForm> forms = new Dictionary<string, RuleForm>(StringComparer.Ordinal);
        for (int i = 0; i < Kinds.Length; i++)
        {
            _kind = (ActNeedType)i;
            RuleForm form = RuleForm.Of(Kinds[i], ReadKind);
            forms.Add(Kinds[i], form);
        }

        return forms;
    }

    public ActNeed Read(FieldReader fields)
    {
        _kind = (ActNeedType)fields.Word("type"u8, Kinds, 0);
        return ReadKind(fields);
    }

    private ActNeed ReadKind(FieldReader fields)
    {
        ActNeed need = new ActNeed();
        need.Type = _kind;
        switch (need.Type)
        {
            case ActNeedType.Distance:
                need.Role = fields.Word("of"u8, _roles, 0);
                need.Other = fields.Word("against"u8, _roles, 1);
                need.To = fields.Number("to"u8, 2, 0, MostMetres);
                break;
            case ActNeedType.Side:
                need.Role = fields.Word("of"u8, _roles, 0);
                need.Other = fields.Word("against"u8, _roles, 1);
                need.From = 90 * fields.Word("at"u8, Sides, 0);
                need.To = fields.Number("within"u8, 45, 1, 180);
                break;
            case ActNeedType.Heights:
                need.Role = fields.Word("of"u8, _people, 0);
                need.Other = fields.Word("against"u8, _people, 1);
                need.From = fields.Number("from"u8, -MostMetres, -MostMetres, MostMetres);
                need.To = fields.Number("to"u8, MostMetres, -MostMetres, MostMetres);
                break;
            case ActNeedType.Backed:
                need.Role = fields.Word("of"u8, _people, 0);
                need.To = fields.Number("to"u8, 0.6f, 0, MostMetres);
                break;
            default:
                need.Tag = fields.Tag("tag"u8, _tags);
                need.To = fields.Number("to"u8, 2, 0, MostMetres);
                break;
        }

        return need;
    }
}
