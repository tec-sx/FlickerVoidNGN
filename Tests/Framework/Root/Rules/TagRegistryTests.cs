using Straylight.Engine.Services.Resources;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class TagRegistryTests
{
    [Fact]
    public void DeclaringATagDeclaresTheTagsAboveIt()
    {
        TagRegistry tags = new TagRegistry();

        Tag resident = tags.Declare("Kind.Resident.Innkeeper");

        tags.Count.Should().Be(3);
        tags.GetName(resident).Should().Be("Kind.Resident.Innkeeper");
        tags.GetName(tags.GetParent(resident)).Should().Be("Kind.Resident");
        tags.GetParent(tags.Get("Kind")).Should().Be(Tag.None);
    }

    [Fact]
    public void FindsATagByItsNameInCharactersWithoutMakingText()
    {
        TagRegistry tags = new TagRegistry();
        Tag drunk = tags.Declare("Status.Drunk");
        ReadOnlySpan<char> name = "Status.Drunk.Very".AsSpan(0, 12);

        tags.TryGet(name, out Tag found).Should().BeTrue();
        tags.TryGet("Status.Sober".AsSpan(), out Tag missing).Should().BeFalse();

        found.Should().Be(drunk);
        missing.Should().Be(Tag.None);
    }

    [Fact]
    public void DeclaringAgainGivesTheSameTag()
    {
        TagRegistry tags = new TagRegistry();
        Tag first = tags.Declare("Status.Drunk");

        Tag again = tags.Declare("Status.Drunk");

        again.Should().Be(first);
        tags.Count.Should().Be(2);
    }

    [Fact]
    public void ATagIsUnderItselfAndItsAncestorsOnly()
    {
        TagRegistry tags = new TagRegistry();
        Tag innkeeper = tags.Declare("Kind.Resident.Innkeeper");
        Tag door = tags.Declare("Kind.Door");
        Tag kind = tags.Get("Kind");
        Tag resident = tags.Get("Kind.Resident");

        tags.IsA(innkeeper, innkeeper).Should().BeTrue();
        tags.IsA(innkeeper, resident).Should().BeTrue();
        tags.IsA(innkeeper, kind).Should().BeTrue();
        tags.IsA(door, resident).Should().BeFalse();
        tags.IsA(resident, innkeeper).Should().BeFalse();
        tags.IsA(Tag.None, kind).Should().BeFalse();
        tags.IsA(kind, Tag.None).Should().BeFalse();
    }

    [Fact]
    public void ATagDeclaredLaterKeepsItsNumberAndFindsItsPlace()
    {
        TagRegistry tags = new TagRegistry();
        Tag status = tags.Declare("Status");
        Tag drunk = tags.Declare("Status.Drunk");
        tags.Seal();

        Tag kindDoor = tags.Declare("Kind.Door");
        Tag tired = tags.Declare("Status.Tired");

        drunk.Should().Be(tags.Get("Status.Drunk"));
        tags.IsA(tired, status).Should().BeTrue();
        tags.IsA(kindDoor, status).Should().BeFalse();
        tags.IsA(drunk, status).Should().BeTrue();
    }

    [Fact]
    public void ListsChildrenByName()
    {
        TagRegistry tags = new TagRegistry();
        tags.Declare("Kind.Door");
        tags.Declare("Kind.Bench");
        tags.Declare("Status");

        Tag[] children = tags.GetChildren(tags.Get("Kind")).ToArray();
        Tag[] roots = tags.GetChildren(Tag.None).ToArray();

        children.Should().Equal(tags.Get("Kind.Bench"), tags.Get("Kind.Door"));
        roots.Should().Equal(tags.Get("Kind"), tags.Get("Status"));
    }

    [Fact]
    public void AnUndeclaredTagIsNotFound()
    {
        TagRegistry tags = new TagRegistry();

        Action get = () => tags.Get("Nope");

        get.Should().Throw<KeyNotFoundException>().WithMessage("*Nope*");
        tags.TryGet("Nope", out Tag none).Should().BeFalse();
        none.Should().Be(Tag.None);
    }

    [Theory]
    [InlineData("")]
    [InlineData(".Kind")]
    [InlineData("Kind.")]
    [InlineData("Kind..Door")]
    public void RefusesBadNames(string name)
    {
        TagRegistry tags = new TagRegistry();

        Action declare = () => tags.Declare(name);

        declare.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void LoadsTheProjectsTagsFile()
    {
        using TestResources services = new TestResources();
        services.Files.Add("Tags.sltags", "{ \"tags\": [ \"Kind.Door\", \"Status.Drunk\" ] }");
        TagRegistry tags = new TagRegistry(services.Resources);

        tags.Load("Tags.sltags");

        tags.Count.Should().Be(4);
        tags.TryGet("Status.Drunk", out Tag _).Should().BeTrue();
    }

    [Fact]
    public void AManyLevelTreeAnswersEveryPairRight()
    {
        TagRegistry tags = new TagRegistry();
        string[] names = new string[] { "A.B.C", "A.B.D", "A.E", "F.G.H.I", "F.J", "A.B.C.K", "F.G.L" };
        for (int i = 0; i < names.Length; i++)
        {
            tags.Declare(names[i]);
        }

        for (int a = 1; a <= tags.Count; a++)
        {
            for (int b = 1; b <= tags.Count; b++)
            {
                Tag tag = new Tag(a);
                Tag ancestor = new Tag(b);
                string tagName = tags.GetName(tag);
                string ancestorName = tags.GetName(ancestor);
                bool expected = tagName == ancestorName || tagName.StartsWith(ancestorName + ".", StringComparison.Ordinal);
                tags.IsA(tag, ancestor).Should().Be(expected, tagName + " under " + ancestorName);
            }
        }
    }

    [Fact]
    public void ATagsFileWithSomethingElseInItsListIsNamed()
    {
        using TestResources resources = new TestResources();
        resources.Files.Add("Tags.sltags", "{ \"tags\": [ \"Kind.Door\", 5 ] }");
        TagRegistry tags = new TagRegistry(resources.Resources);

        Action load = () => tags.Load("Tags.sltags");

        load.Should().Throw<ResourceException>().WithMessage("Tags.sltags*tags has an item that is not a text*");
    }

    [Fact]
    public void AFileMayHoldCommentsAndTrailingCommas()
    {
        TagRegistry tags = new TagRegistry();

        tags.Read("{\n  // What a door is.\n  \"tags\": [ \"Kind.Door\", ],\n}");

        tags.TryGet("Kind.Door", out Tag _).Should().BeTrue();
    }

    [Fact]
    public void TagsDeclaredAfterTheTreeIsLaidOutAreFoundUnderTheirAncestors()
    {
        TagRegistry tags = new TagRegistry();
        Tag kind = tags.Declare("Kind");
        tags.Seal();
        tags.IsA(kind, kind);
        tags.Declare("Kind.Door");
        long allocated = Allocations.Least(() =>
        {
            for (int i = 0; i < 40; i++)
            {
                tags.Declare("Kind.Door");
            }
        });
        Tag late = tags.Declare("Kind.Late");

        tags.IsA(late, kind).Should().BeTrue();
        allocated.Should().BeLessThan(200);
    }
}
