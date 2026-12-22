using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Scenes;

/// <summary>
/// What a kind may ask while it reads its rows, each question about one row of those it was handed: the row's parent, the entity a
/// reference names, and where to tell of a problem. Reading goes on after a problem.
/// </summary>
public sealed class SceneContext
{
    public readonly ResourceManager Resources;
    public readonly TagRegistry Tags;

    /// <summary>What was asked for of the rows being read.</summary>
    internal readonly AskedFields Fields = new AskedFields(default);

    private readonly LogCategory _log;
    private readonly List<string> _unread = new List<string>();
    private SceneBuild? _build;
    private EntityNames _names;
    private bool _apart;
    private int[] _places = Array.Empty<int>();

    internal SceneContext(ResourceManager resources, TagRegistry tags, EntityNames names, LogCategory log)
    {
        Resources = resources;
        Tags = tags;
        _names = names;
        _log = log;
    }

    /// <summary>The file being read: a scene's or, for a spawned copy, its template's.</summary>
    public string Path
    {
        get
        {
            return Build.Path;
        }
    }

    /// <summary>Whether the scene being read is loaded apart from the game's, so nothing of it may stand in the world.</summary>
    public bool IsApart
    {
        get
        {
            return _apart;
        }
    }

    private SceneBuild Build
    {
        get
        {
            if (_build is null)
            {
                throw new InvalidOperationException("No scene is being read.");
            }

            return _build;
        }
    }

    /// <summary>The row's parent, <see cref="Entity.None"/> at the top.</summary>
    public Entity GetParent(int row)
    {
        SceneBuild build = Build;
        int place = _places[row];
        int parent = build.Parents[place];
        if (parent >= 0)
        {
            return build.Entities[parent];
        }

        return build.OuterParents[place];
    }

    /// <summary>
    /// The entity a reference in the row names. Inside a placed template, an id names the part of the same copy; an id found nowhere
    /// there names an entity of any loaded scene, or of the scene alone when it is loaded apart. <see cref="Entity.None"/> when nothing loaded has it.
    /// </summary>
    public Entity Resolve(int row, EntityId id)
    {
        if (id.IsNone)
        {
            return Entity.None;
        }

        SceneBuild build = Build;
        int place = _places[row];
        BuildScope scope = build.ScopeList[build.Scopes[place]];
        EntityId mapped = scope.Map(id);
        Entity found = _names.Find(mapped);
        if (found.IsNone && mapped != id)
        {
            found = _names.Find(id);
        }

        return found;
    }

    /// <summary>Tells of a problem with the row, with the file and the entity's name and id.</summary>
    public void Problem(int row, string text)
    {
        Fields.Refuse(row);
        SceneBuild build = Build;
        int place = _places[row];
        string? name = build.Names[place];
        string label = build.Ids[place].ToString();
        if (name is not null)
        {
            label = name + " (" + label + ")";
        }

        _log.Write(LogLevel.Warning, build.Path + ": " + label + ": " + text);
    }

    /// <summary>The place a spawned copy's root was given, which stands in for its template's own.</summary>
    internal bool TryGetPlace(int row, out Transform place)
    {
        SceneBuild build = Build;
        int at = _places[row];
        if (build.HasPlace[at])
        {
            place = build.Places[at];
            return true;
        }

        place = Transform.Identity;
        return false;
    }

    internal void Begin(SceneBuild build, BuildKind rows, EntityNames names, bool apart)
    {
        _build = build;
        _names = names;
        _apart = apart;
        _places = rows.Places;
        Fields.Begin(rows.Data);
    }

    /// <summary>Tells the fields of the first rows that nothing asked for, as the kind's reader is done with them.</summary>
    internal void TellUnread(string kind, int count)
    {
        for (int row = 0; row < count; row++)
        {
            _unread.Clear();
            Fields.FindUnread(row, _unread);
            for (int i = 0; i < _unread.Count; i++)
            {
                Problem(row, "its " + kind + " has a field '" + _unread[i] + "' that nothing reads.");
            }
        }
    }

    internal void End()
    {
        _build = null;
        _places = Array.Empty<int>();
    }
}
