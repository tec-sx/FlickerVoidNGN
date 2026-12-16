using System;
using System.IO;

using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Gameplay.Biped;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Extensions.Gameplay.Quadruped;
using Straylight.Extensions.Gameplay.Volant;
using Straylight.Extensions.Interface.Debug;
using Straylight.Extensions.Presentation.Camera;
using Straylight.Extensions.Presentation.Environment;
using Straylight.Extensions.Presentation.Music;
using Straylight.Framework;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Kits.Story;

namespace Straylight.Samples.Courtyard;

/// <summary>The courtyard as a game: its extensions, the Interaction, Inventory, Map, Dialogue, Story and Interface kits and its own kit, its content folder and the keepers' bodies and looks made in memory.</summary>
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
        options.Engine.Workers = 0;
        options.Engine.Resources.Sources = new IFileSource[] { _files, made };
        options.TagsFile = "Tags.sltags";
        options.Modules = new GameModule[] { new MusicExtension(), new CameraExtension(), new EnvironmentExtension(), new CharacterExtension(), new BipedExtension(), new QuadrupedExtension(), new VolantExtension(), new DebugExtension(ShowsDebugPage), new InteractionKit(), new InventoryKit(), new MapKit(), new DialogueKit(), new StoryKit(), new InterfaceKit(), new CourtyardKit() };
        options.DataFolder = "Data";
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
