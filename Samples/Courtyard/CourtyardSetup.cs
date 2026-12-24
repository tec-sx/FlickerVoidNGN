using System;
using System.IO;

using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Acts;
using Straylight.Extensions.Atmosphere;
using Straylight.Extensions.Boids;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Character;
using Straylight.Extensions.Debug;
using Straylight.Extensions.Music;
using Straylight.Extensions.Senses;
using Straylight.Extensions.Props;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Creatures;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Driving;
using Straylight.Kits.Handling;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Kits.Story;

namespace Straylight.Samples.Courtyard;

/// <summary>The courtyard as a game: its extensions, the Interaction, Driving, Handling, Inventory, Attributes, Abilities, Map, Dialogue, Story and Interface kits and its own kit, its content folder and the keepers' bodies and looks made in memory.</summary>
public sealed class CourtyardSetup : GameSetup
{
    /// <summary>Whether the debug page shows from the start.</summary>
    public bool ShowsDebugPage;

    private FolderSource? _files;

    public override void Configure(GameOptions options, string contentFolder)
    {
        _files = new FolderSource(contentFolder);
        MemoryFileSource made = new MemoryFileSource("made", false);
        Skeleton keeper = KeeperBody.ReadSkeleton(contentFolder);
        float[] reach = CourtyardLooks.Add(keeper, made);
        KeeperBody.Add(keeper, reach, made);
        options.Engine.Resources.Sources = new IFileSource[] { _files, made };
        options.TagsFile = "Tags.sltags";
        options.Modules = new GameModule[] { new MusicExtension(), new CameraExtension(), new AtmosphereExtension(), new CharacterExtension(), new ActsExtension(), new BoidsExtension(), new SensesExtension(), new PropsExtension(), new VehiclesExtension(), new CreaturesKit(), new DebugExtension(ShowsDebugPage), new InteractionKit(), new DrivingKit(), new HandlingKit(), new InventoryKit(), new AttributesKit(), new AbilitiesKit(), new MapKit(), new DialogueKit(), new StoryKit(), new InterfaceKit(), new CourtyardKit() };
        options.DataFolder = "Data";
        options.InputMap = "Input/Courtyard.slinput";
        options.Seed = 1;
    }

    public override void Dispose()
    {
        if (_files is not null)
        {
            _files.Dispose();
            _files = null;
        }
    }
}
