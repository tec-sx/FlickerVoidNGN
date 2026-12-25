using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using AwesomeAssertions;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Graphs.Nodes;
using Straylight.Framework.Animation.Logic;

using Xunit;

namespace Straylight.Editor.Core.Tests.Setups.Files;

public sealed class SetupTypesTests
{
    [Fact]
    public void WritesASetupBackSoThatReadingAndWritingItAgainChangesNothing()
    {
        SetupTypes types = new SetupTypesTestsBuilder().Build();
        byte[] source = SetupTypesTestsBuilder.GetBytes(SetupTypesTestsBuilder.Keeper);

        PoseGraphFile file = types.ReadSetup("Keeper.slanim", source);
        byte[] first = types.Write(file);
        PoseGraphFile again = types.ReadSetup("Keeper.slanim", first);
        byte[] second = types.Write(again);

        second.Should().Equal(first);
    }

    [Fact]
    public void ReadsASetupWithComments()
    {
        SetupTypes types = new SetupTypesTestsBuilder().Build();
        byte[] plain = SetupTypesTestsBuilder.GetBytes(SetupTypesTestsBuilder.Keeper);
        byte[] commented = SetupTypesTestsBuilder.GetBytes("// The keeper.\n" + SetupTypesTestsBuilder.Keeper);

        PoseGraphFile file = types.ReadSetup("Keeper.slanim", commented);

        byte[] written = types.Write(file);
        written.Should().Equal(types.Write(types.ReadSetup("Keeper.slanim", plain)));
    }

    [Fact]
    public void KeepsTheKindsOfPartsWhereAToolDrewThemTheNotesInvertedConditionsAndTheStance()
    {
        JsonNode written = WriteKeeper();

        written["nodes"]![1]!["type"]!.GetValue<string>().Should().Be("feet");
        written["nodes"]![0]!["x"]!.GetValue<float>().Should().Be(40);
        written["comments"]![0]!["text"]!.GetValue<string>().Should().Be("Feet last");
        written["machines"]!["Body"]!["states"]!["Walk"]!["x"]!.GetValue<float>().Should().Be(210);
        written["machines"]!["Body"]!["transitions"]![1]!["conditions"]![0]!["invert"]!.GetValue<bool>().Should().BeTrue();
        written["timelines"]!["Keeper.Bow"]!["stance"]!["distance"]!.GetValue<float>().Should().Be(1.5f);
        written["timelines"]!["Keeper.Bow"]!["lanes"]![1]!["clips"]![0]!["type"]!.GetValue<string>().Should().Be("sound");
    }

    [Fact]
    public void WritesTheGamesRuleConditionsAndEffectsAsTheyWereWritten()
    {
        JsonNode source = JsonNode.Parse(SetupTypesTestsBuilder.Keeper)!;
        JsonNode written = WriteKeeper();

        JsonNode? condition = written["machines"]!["Body"]!["transitions"]![0]!["conditions"]![1];
        JsonNode? effect = written["timelines"]!["Keeper.Bow"]!["lanes"]![2]!["events"]![0]!["effects"]![0];
        JsonNode.DeepEquals(condition, source["machines"]!["Body"]!["transitions"]![0]!["conditions"]![1]).Should().BeTrue();
        JsonNode.DeepEquals(effect, source["timelines"]!["Keeper.Bow"]!["lanes"]![2]!["events"]![0]!["effects"]![0]).Should().BeTrue();
    }

    [Fact]
    public void LeavesOutTheFieldsThatHoldTheirDefaults()
    {
        JsonNode written = WriteKeeper();

        JsonObject speed = written["machines"]!["Body"]!["transitions"]![0]!["conditions"]![0]!.AsObject();
        JsonObject idle = written["machines"]!["Body"]!["states"]!["Idle"]!.AsObject();
        speed.ContainsKey("compare").Should().BeFalse();
        speed.ContainsKey("invert").Should().BeFalse();
        idle.ContainsKey("blendIn").Should().BeFalse();
    }

    [Fact]
    public void CopiesAPartSharingNothingWithItsOriginalAndKeepingItsRules()
    {
        SetupTypes types = new SetupTypesTestsBuilder().Build();
        byte[] source = SetupTypesTestsBuilder.GetBytes(SetupTypesTestsBuilder.Keeper);
        PoseGraphFile file = types.ReadSetup("Keeper.slanim", source);
        SetupMachine body = file.Machines["Body"];

        SetupMachine copy = types.Copy(body);
        copy.States["Walk"].X = 999;

        body.States["Walk"].X.Should().Be(210);
        copy.Transitions[0].Conditions[1].Should().BeOfType<RuleCondition>();
        JsonNode written = types.Writer.Write(copy)!;
        written["transitions"]![0]!["conditions"]![1]!["tag"]!.GetValue<string>().Should().Be("Status.Drunk");
    }

    [Fact]
    public void RefusesAFileTheGameCouldNotRead()
    {
        SetupTypes types = new SetupTypesTestsBuilder().Build();
        byte[] source = SetupTypesTestsBuilder.GetBytes("""{ "nodes": [ { "type": "noSuchNode", "id": "a" } ] }""");

        InvalidDataException? refused = null;
        try
        {
            types.ReadSetup("Broken.slanim", source);
        }
        catch (InvalidDataException exception)
        {
            refused = exception;
        }

        refused.Should().NotBeNull();
    }

    [Fact]
    public void ListsAPartsFieldsByTheirFileNamesWithTheContentFilesTheyName()
    {
        SetupTypes types = new SetupTypesTestsBuilder().Build();

        JsonTypeInfo info = types.Options.GetTypeInfo(typeof(ClipNode));
        JsonPropertyInfo? clip = null;
        foreach (JsonPropertyInfo property in info.Properties)
        {
            if (property.Name == "clip")
            {
                clip = property;
            }
        }

        clip.Should().NotBeNull();
        ICustomAttributeProvider provider = clip!.AttributeProvider!;
        object[] files = provider.GetCustomAttributes(typeof(ContentFileAttribute), false);
        files.Should().ContainSingle();
        ((ContentFileAttribute)files[0]).Extensions.Should().Contain(".slclip");
    }

    private static JsonNode WriteKeeper()
    {
        SetupTypes types = new SetupTypesTestsBuilder().Build();
        byte[] source = SetupTypesTestsBuilder.GetBytes(SetupTypesTestsBuilder.Keeper);
        PoseGraphFile file = types.ReadSetup("Keeper.slanim", source);
        byte[] written = types.Write(file);
        return JsonNode.Parse(written)!;
    }
}
