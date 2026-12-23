using System.IO;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Atmosphere;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Character;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Props;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Kits.Creatures;

namespace Straylight.Samples.Showcase;

/// <summary>The showcase as a game: the extensions its levels are made with, its content folder and the hand that goes through them.</summary>
public sealed class ShowcaseSetup : GameSetup
{
    private FolderSource? _files;

    public override void Configure(GameOptions options, string contentFolder)
    {
        _files = new FolderSource(contentFolder);
        options.Engine.Resources.Sources = new IFileSource[] { _files };
        options.TagsFile = "Tags.sltags";
        options.InputMap = "Input/Showcase.slinput";
        options.Modules = new GameModule[] { new CameraExtension(), new CharacterExtension(), new CreaturesKit(), new AtmosphereExtension(), new TerrainExtension(), new WaterExtension(), new FoliageExtension(), new VehiclesExtension(), new PropsExtension(), new ArchitectExtension(), new LevelsModule() };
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
