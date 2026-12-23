using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class NamedValueTests
{
    private readonly NamedValueTestsBuilder _builder = new NamedValueTestsBuilder();

    [Fact]
    public void ATagIsPickedFromTheGamesTagsAndTakenAwayByNone()
    {
        AssetFieldViewModel taste = _builder.Field<AssetFieldViewModel>("Taste");
        taste.Picker.IsOpen = true;
        IReadOnlyList<string> offered = taste.Picker.Matches;

        taste.Picker.Choose("Taste.Bitter");
        string picked = _builder.Tags.GetName(_builder.Mug.Taste);
        taste.Picker.Choose(null);

        offered.Should().Contain("Taste.Bitter").And.BeInAscendingOrder(StringComparer.Ordinal);
        picked.Should().Be("Taste.Bitter");
        _builder.Mug.Taste.IsNone.Should().BeTrue();
        _builder.Edits.Should().Be(2);
    }

    [Fact]
    public void AReferenceIsPickedFromTheDefinitionsOfItsKindAlone()
    {
        AssetFieldViewModel from = _builder.Field<AssetFieldViewModel>("From");
        string? shown = from.Picker.Current;
        from.Picker.IsOpen = true;
        IReadOnlyList<string> offered = from.Picker.Matches;

        from.Picker.Choose("Cask.Cider");

        shown.Should().Be("Cask.Ale");
        offered.Should().Equal("Cask.Ale", "Cask.Cider");
        _builder.Mug.From.Value!.Id.Should().Be(_builder.Tags.Get("Cask.Cider"));
    }

    [Fact]
    public void ATextIsEditedByItsWordsAndKeepsItsKeyAndNote()
    {
        TextFieldViewModel name = _builder.Field<TextFieldViewModel>("Name");
        string shown = name.Value;

        name.Value = "Pewter mug";

        shown.Should().Be("Tin mug");
        _builder.Mug.Name.Text.Should().Be("Pewter mug");
        _builder.Mug.Name.Key.Should().Be("Mug.Tin.Name");
        _builder.Mug.Name.Note.Should().Be("A cheap one");
    }

    [Fact]
    public void AListOfTagsHasAPickerForEach()
    {
        CollectionFieldViewModel tastes = _builder.Field<CollectionFieldViewModel>("Tastes");

        tastes.Add();
        ((AssetFieldViewModel)tastes.Items[1]).Picker.Choose("Mug.Tin");

        tastes.Items.Should().HaveCount(2).And.AllBeOfType<AssetFieldViewModel>();
        _builder.Mug.Tastes.Should().Equal(_builder.Tags.Get("Taste.Bitter"), _builder.Tags.Get("Mug.Tin"));
    }
}
