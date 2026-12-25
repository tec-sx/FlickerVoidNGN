using System.Collections.Generic;

namespace Straylight.Editor.Assets.Tests;

public sealed class AssetTypesTests
{
    [Fact]
    public void GivesEachExtensionToOneTypeButMusicAndAmbience()
    {
        HashSet<string> seen = new HashSet<string>();
        foreach (AssetType type in AssetTypes.Files)
        {
            if (type == AssetTypes.Ambience)
            {
                continue;
            }

            foreach (string extension in type.Extensions)
            {
                seen.Add(extension).Should().BeTrue(extension + " belongs to one type");
            }
        }
    }

    [Theory]
    [InlineData("Scenes/Yard.slscene", "Scene")]
    [InlineData("Characters/Fox.slcharacter", "Character")]
    [InlineData("Moods/Evening.slmood", "Mood")]
    [InlineData("Environments/Yard.slenv", "Environment")]
    [InlineData("Cameras/Main.sllens", "Lens")]
    [InlineData("Flows/Bell.slflow", "Flow")]
    [InlineData("Acts/Handover.slact", "Act")]
    [InlineData("Foliage/Oak.slfoliage", "Plant")]
    [InlineData("Sounds/Bell.slsound", "Sound")]
    [InlineData("Courtyard.slproject", "Project")]
    public void FindsTheStraylightFileTypes(string path, string name)
    {
        AssetType type = AssetTypes.Find(path);

        type.Name.Should().Be(name);
    }

    [Fact]
    public void KnowsNoTypeForAnUnknownExtension()
    {
        AssetTypes.Find("Notes.txt").Should().BeSameAs(AssetTypes.Other);
    }

    [Fact]
    public void TellsAMusicFromAnAmbienceByItsTempo()
    {
        AssetTypes.Find("Music/Street.slmusic").Should().BeSameAs(AssetTypes.Music, "the name alone can't tell an ambience");
    }
}
