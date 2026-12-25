using System;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Matter;
using Straylight.Extensions.Props.Rules;
using Straylight.Framework;

namespace Straylight.Extensions.Props;

/// <summary>
/// The things a level is filled with as an extension a game lists: the scene kind <c>prop</c> puts one of a <c>.slprop</c> file in the
/// world, and <see cref="Props"/> opens, lights, breaks, burns and holds them. Hundreds that stand still cost nothing. It knows no key
/// and no player: a kit's hand, a rule and a cutscene go through the same calls. Pattern: Plugin.
/// </summary>
public sealed class PropsExtension : GameModule
{
    /// <summary>Where the content build puts the extension's props.</summary>
    public const string Folder = "Extensions/Props/";

    public const string Crate = Folder + "Crate" + PropFile.Extension;
    public const string Pot = Folder + "Pot" + PropFile.Extension;

    internal const string MatterFile = Folder + "Matter.slmatter";
    internal const string CharMaterial = Folder + "Materials/Char.slmat";
    internal const string FlameMaterial = Folder + "Materials/Flame.slmat";
    internal const string ScorchMaterial = Folder + "Materials/Scorch Mark.slmat";
    internal const string FireSound = Folder + "Sounds/Fire.slsound";

    private readonly PropOptions _options;
    private PropLibrary? _library;
    private PropTable? _props;

    public PropsExtension()
        : this(new PropOptions())
    {
    }

    public PropsExtension(PropOptions options)
    {
        _options = options;
    }

    public override string Name
    {
        get
        {
            return "Props";
        }
    }

    /// <summary>The props of the loaded scenes, once loaded.</summary>
    public PropTable Props
    {
        get
        {
            return _props!;
        }
    }

    /// <summary>The prop files, once loaded.</summary>
    public PropLibrary Library
    {
        get
        {
            return _library!;
        }
    }

    public override void Load(Game game)
    {
        PropMatterTable matter = new PropMatterTable(game.Tags, game.Engine.Log.Category("Props"));
        matter.Read(game.Engine.Resources, MatterFile);
        if (_options.MatterFile.Length > 0)
        {
            matter.Read(game.Engine.Resources, _options.MatterFile);
        }

        _library = new PropLibrary(game.Engine.Resources, matter, game.Engine.Log.Category("Props"));
        _props = new PropTable(game, _library, matter, _options);
        PropKind kind = new PropKind(_props, _library, game.Rules);
        game.Components.Register(kind);
        game.Saves.Register(new PropSection(game, _props));
        PropRules rules = new PropRules(_props, game.Names, game.Transforms, game.Tags);
        rules.Register(game.Rules);
        game.Behaviour.Tasks.Register(SitTask.Name, rules.ReadSitTask);
        PropHoldSystem holds = new PropHoldSystem(_props);
        game.Frame.Add(FramePhaseType.Logic, holds, 30);
        PropStateSystem state = new PropStateSystem(_props);
        game.Frame.Add(FramePhaseType.Simulated, state, 5);
    }

    /// <summary>Reads a prop's file and tells what would look or behave badly.</summary>
    public override bool Check(Game game, string path)
    {
        if (path.EndsWith(".slmatter", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!path.EndsWith(PropFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        PropFile? file = _library!.Find(path);
        if (file is not null)
        {
            PropCheck.Tell(file, _library, _props!.Matter, game.Engine.Resources);
        }

        return true;
    }

    public override void Unload(Game game)
    {
        if (_props is not null)
        {
            _props.Clear();
        }

        if (_library is not null)
        {
            _library.Dispose();
        }
    }
}
