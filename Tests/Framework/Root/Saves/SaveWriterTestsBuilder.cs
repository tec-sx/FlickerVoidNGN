using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Tests.Saves;

public sealed class SaveWriterTestsBuilder
{
    public SaveWriterTestsBuilder()
    {
        Tags = new TagRegistry();
    }

    public TagRegistry Tags { get; }

    public SaveWriter Build()
    {
        return new SaveWriter(Tags);
    }
}
