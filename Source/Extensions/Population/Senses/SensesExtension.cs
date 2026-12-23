using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Hearing;
using Straylight.Extensions.Senses.Probing;
using Straylight.Extensions.Senses.Rules;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Extensions.Terrain;
using Straylight.Framework;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Senses;

/// <summary>
/// What people and animals notice, suspect, remember and tell each other, as an extension a game lists among its modules: it refines
/// the Framework's sight and hearing by light, movement, fog, rooms and doors into a level a player can read, and tells of it in event
/// lists, conditions and state trees. What anyone thinks of what was seen is the game's. Pattern: Plugin.
/// </summary>
public sealed class SensesExtension : GameModule
{
    private readonly string? _settingsPath;
    private SensesSystem? _system;

    /// <summary>With the built-in numbers, and no marks, wear or grounds.</summary>
    public SensesExtension()
    {
    }

    /// <summary>With the numbers of a <c>.slsenses</c> file of the content.</summary>
    public SensesExtension(string settingsPath)
    {
        _settingsPath = settingsPath;
    }

    public override string Name
    {
        get
        {
            return "Senses";
        }
    }

    public SensesSettings Settings { get; } = new SensesSettings();

    /// <summary>What everybody has in mind, once the extension is loaded.</summary>
    public AwarenessTable Awareness
    {
        get
        {
            return _system!.Awareness;
        }
    }

    /// <summary>How those looked at show.</summary>
    public SubjectTable Subjects
    {
        get
        {
            return _system!.Subjects;
        }
    }

    /// <summary>The ways sound takes.</summary>
    public SoundGraph Sounds
    {
        get
        {
            return _system!.Sounds;
        }
    }

    /// <summary>Whose steps are heard.</summary>
    public StepTable Steps
    {
        get
        {
            return _system!.Steps;
        }
    }

    public MarkList Marks
    {
        get
        {
            return _system!.Marks;
        }
    }

    /// <summary>What would be noticed where nobody is.</summary>
    public NoticeProbe Probe { get; private set; } = null!;

    public bool IsHeld
    {
        get
        {
            return _system!.Holds.Count > 0;
        }
    }

    /// <summary>Who holds the senses still, by tag, as a conversation does: nothing rises, calms or is forgotten until no one does.</summary>
    public void Hold(Tag reason, bool held)
    {
        List<Tag> holds = _system!.Holds;
        if (held && !holds.Contains(reason))
        {
            holds.Add(reason);
        }
        else if (!held)
        {
            holds.Remove(reason);
        }
    }

    public override void Load(Game game)
    {
        DeclareTags(game.Tags, Settings);
        _system = new SensesSystem(game, Settings);
        Probe = new NoticeProbe(game, Settings, _system);
        game.Components.Register(new SensesKind(_system.Awareness, _system.Subjects, _system.Marks, game.Navigation.Perception, game.Tags));
        game.Components.Register(new FootstepsKind(_system.Steps));
        game.Components.Register(new SoundPortalKind(_system.Sounds));
        game.Components.Register(new SoundMaskKind(_system.Sounds));
        game.Components.Register(new SightScreenKind(_system.Screens));
        SensesRules rules = new SensesRules(this, game);
        rules.Register();
        game.Saves.Register(new SensesSection(_system.Holds, _system.Marks, game.Names));
        game.Frame.Add(FramePhaseType.Simulated, _system);
    }

    /// <summary>The settings are read here, where every module and the game's file have declared their tags.</summary>
    public override void Start(Game game)
    {
        TerrainExtension? terrain;
        game.Modules.TryGet(out terrain);
        if (terrain is not null)
        {
            _system!.Steps.Terrain = terrain.Table;
        }

        ArchitectExtension? architect;
        game.Modules.TryGet(out architect);
        if (architect is not null)
        {
            _system!.Ways = new BuildingWays(architect.Buildings, _system.Sounds, game.Names);
        }

        if (_settingsPath is not null)
        {
            Read(game, _settingsPath, Settings);
        }
    }

    public override void Tell(Game game, DebugText line)
    {
        SensesSystem system = _system!;
        int records = 0;
        int sure = 0;
        ReadOnlySpan<Framework.Entities.Entity> perceivers = system.Awareness.Entities;
        for (int i = 0; i < perceivers.Length; i++)
        {
            ReadOnlySpan<AwarenessRecord> known = system.Awareness.GetRecords(perceivers[i]);
            records += known.Length;
            for (int r = 0; r < known.Length; r++)
            {
                if (known[r].Stage == AwarenessType.Sure)
                {
                    sure++;
                }
            }
        }

        line.Add("Senses: ").Add(perceivers.Length).Add(" perceivers, ").Add(records).Add(" records (").Add(sure).Add(" sure), ");
        line.Add(system.Sight.Pairs).Add(" in sight, ").Add(system.Subjects.Samples).Add(" sampled, ").Add(system.Hearing.Heard).Add(" heard").End();
    }

    public override bool Check(Game game, string path)
    {
        if (!path.EndsWith(SensesSettings.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        SensesSettings settings = new SensesSettings();
        DeclareTags(game.Tags, settings);
        Read(game, path, settings);
        return true;
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }

    private void Read(Game game, string path, SensesSettings settings)
    {
        List<string> problems = new List<string>();
        SensesFile.Load(game.Engine.Resources, path, game.Tags, settings, problems);
        LogCategory log = game.Engine.Log.Category(Name);
        for (int i = 0; i < problems.Count; i++)
        {
            log.Write(LogLevel.Warning, problems[i]);
        }
    }

    // The tags the built-in numbers go by, and the branches a game's own go under.
    private static void DeclareTags(TagRegistry tags, SensesSettings settings)
    {
        tags.Declare("Mark");
        settings.RoomKind = tags.Declare("Room");
        settings.CrowdKind = tags.Declare("Perceivable.Person");
        AddNoise(tags, settings, "Noise.Step", 0.15f);
        AddNoise(tags, settings, "Noise.Door", 0.3f);
        AddNoise(tags, settings, "Noise.Talk", 0.3f);
        AddNoise(tags, settings, "Noise.Fall", 0.5f);
        AddNoise(tags, settings, "Noise.Shout", 0.8f);
        AddNoise(tags, settings, "Noise.Engine", 0.2f);
    }

    private static void AddNoise(TagRegistry tags, SensesSettings settings, string name, float weight)
    {
        Tag kind = tags.Declare(name);
        settings.Noises.Add(new TagNumber(kind, weight));
    }
}
