using System;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Rules;
using Straylight.Extensions.Character;
using Straylight.Framework;

namespace Straylight.Extensions.Acts;

/// <summary>
/// What two to eight people do together, as an extension a game lists after Character: a <c>.slact</c> file says who takes part, where
/// they stand and what each does in which circumstance; <see cref="Acts"/> brings them there, plays it in step and lets them go. It
/// starts nothing by itself: a rule, a flow, a state tree or the game does. Pattern: Plugin.
/// </summary>
public sealed class ActsExtension : GameModule
{
    /// <summary>The tag everybody in an act carries while it lasts; it is held, so no save keeps it.</summary>
    public const string Engaged = "Act.Engaged";

    private ActLibrary? _library;
    private ActTable? _acts;

    public override string Name
    {
        get
        {
            return "Acts";
        }
    }

    /// <summary>The act files, once loaded.</summary>
    public ActLibrary Library
    {
        get
        {
            return _library!;
        }
    }

    /// <summary>The acts that take place, once loaded.</summary>
    public ActTable Acts
    {
        get
        {
            return _acts!;
        }
    }

    public override void Load(Game game)
    {
        CharacterExtension character = CharacterExtension.Require(game, Name);
        _library = new ActLibrary(game.Engine.Resources, game.Animation.Library, game.Rules, game.Engine.Log.Category("Acts"));
        _acts = new ActTable(game, _library, character.Stances!, game.Engine.Log.Category("Acts"));
        game.Animation.Timelines.AddFinder(_acts.Finder);
        game.Saves.Register(new ActSection(game, _acts, _library));
        ActRules rules = new ActRules(game, _acts);
        rules.Register();
        game.Frame.Add(FramePhaseType.Simulated, new ActSystem(_acts), 20);
    }

    public override bool Check(Game game, string path)
    {
        if (!path.EndsWith(ActFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        _library!.Check(path);
        return true;
    }

    public override void Unload(Game game)
    {
        if (_acts is not null)
        {
            game.Animation.Timelines.RemoveFinder(_acts.Finder);
        }

        if (_library is not null)
        {
            _library.Dispose();
        }
    }
}
