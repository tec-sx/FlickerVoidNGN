using System;
using System.Globalization;
using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Controls;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>The converter turns a bound text and a fixed label's key into the language chosen now.</summary>
public sealed class WordsConverterTests
{
    private static readonly LocalizedText Yes = new LocalizedText("Tests.Words.Yes", "Yes", "A test's fixed label.");
    private static readonly LocalizedText Door = new LocalizedText("Tests.Words.Door", "The door", "A test's bound text.");

    [Fact]
    public void ItReadsABoundTextAndADeclaredKeyInTheLanguageChosenNow()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        TextManager texts = builder.Build().Texts;
        texts.Declare(in Yes);
        texts.Add(StringTable.Read("{ \"culture\": \"pl\", \"texts\": { \"Tests.Words.Yes\": \"Tak\", \"Tests.Words.Door\": \"Drzwi\" } }"));
        WordsConverter converter = new WordsConverter();

        object yes = converter.Convert(null!, typeof(string), Yes.Key, CultureInfo.InvariantCulture);
        object door = converter.Convert(Door, typeof(string), null!, CultureInfo.InvariantCulture);
        builder.Game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!.Set("pl");

        yes.Should().Be("Yes");
        door.Should().Be("The door");
        converter.Convert(null!, typeof(string), Yes.Key, CultureInfo.InvariantCulture).Should().Be("Tak");
        converter.Convert(Door, typeof(string), null!, CultureInfo.InvariantCulture).Should().Be("Drzwi");
        converter.Convert(null!, typeof(string), null!, CultureInfo.InvariantCulture).Should().Be(string.Empty, "nothing is bound");
    }
}
