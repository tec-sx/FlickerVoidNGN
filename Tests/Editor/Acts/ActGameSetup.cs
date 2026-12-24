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
    public override void Configure(GameOptions options, string contentFolder)
    {
        base.Configure(options, contentFolder);
        MemoryFileSource made = new MemoryFileSource("made", false);
        made.Add("Tags.sltags", "{ \"tags\": [ \"Act.New\", \"Role.Porter\" ] }");
        options.Engine.Workers = 0;
        options.Engine.Resources.Add(made);
        options.TagsFile = "Tags.sltags";
    }

    protected override GameModule[] CreateModules()
    {
        return new GameModule[] { new CharacterExtension(), new ActsExtension(), new PropsExtension() };
    }
}
