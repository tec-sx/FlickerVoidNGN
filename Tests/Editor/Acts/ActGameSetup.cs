using System;

using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Acts;
using Straylight.Extensions.Character;
using Straylight.Extensions.Props;
using Straylight.Framework;

namespace Straylight.Editor.Tests.Acts;

/// <summary>A game that has acts and nobody to do them.</summary>
public sealed class ActGameSetup : GameSetup
{
    private FolderSource? _files;

    public override void Configure(GameOptions options, string contentFolder)
    {
        _files = new FolderSource(contentFolder);
        MemoryFileSource made = new MemoryFileSource("made", false);
        made.Add("Tags.sltags", "{ \"tags\": [ \"Act.New\", \"Role.Porter\" ] }");
        options.Engine.Workers = 0;
        options.Engine.Resources.Sources = new IFileSource[] { _files, made };
        options.TagsFile = "Tags.sltags";
        options.Modules = new GameModule[] { new CharacterExtension(), new ActsExtension(), new PropsExtension() };
    }

    public override void Dispose()
    {
        _files?.Dispose();
        _files = null;
    }
}
