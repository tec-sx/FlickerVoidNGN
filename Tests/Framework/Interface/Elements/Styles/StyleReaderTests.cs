using System.Globalization;
using System.Text;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Tests.Styles;

/// <summary>A style's file is variables, fonts and rules, which may lie inside each other.</summary>
public sealed class StyleReaderTests
{
    [Fact]
    public void WhatStandsAloneIsRead()
    {
        StyleSheet sheet = Read(
            """
            use "Colors.slstyle";
            icons "Icons.slicons";
            font Rajdhani 600 "Fonts/Rajdhani-SemiBold.ttf";
            font "Glitch Goblin" regular "Fonts/GlitchGoblin.ttf";
            $accent: #E8A700; /* yellow */
            $muted: $tint 62%;
            """);

        sheet.Uses.Should().ContainSingle().Which.Value.Should().Be("Colors.slstyle");
        sheet.Icons.Should().ContainSingle().Which.Value.Should().Be("Icons.slicons");
        sheet.Fonts.Should().HaveCount(2);
        sheet.Fonts[0].Weight.Should().Be(600);
        sheet.Fonts[1].Family.Should().Be("Glitch Goblin");
        sheet.Fonts[1].File.Should().Be("Fonts/GlitchGoblin.ttf");
        sheet.Variables.Should().HaveCount(2);
        sheet.Variables[1].Name.Should().Be("muted");
        sheet.Variables[1].Value.Should().Be("$tint 62%");
        sheet.Variables[1].Line.Should().Be(6);
    }

    [Fact]
    public void RulesInsideOthersSpeakOfWhatLiesInThem()
    {
        StyleSheet sheet = Read(
            """
            .big {
              width: 640;
              .slab, .bar { fill: $accent; }
              :focus {
                .slab { visible: true }
                color: $ink;
              }
              &.quiet:hover { opacity: 0.5; }
              height: 100;
            }
            Button.big Text:checked { color: white; }
            """);

        Describe(sheet).Should().Equal(
            ".big { width: 640 }",
            ".big .slab { fill: $accent }",
            ".big .bar { fill: $accent }",
            ".big:Focus .slab { visible: true }",
            ".big:Focus { color: $ink }",
            ".big.quiet:Hover { opacity: 0.5 }",
            ".big { height: 100 }",
            "Button.big Text:Checked { color: white }");
    }

    [Fact]
    public void AListInsideAListIsEveryWayThroughBoth()
    {
        Describe(Read(".a, .b { .c, :focus { x: 1 } }")).Should().Equal(
            ".a .c { x: 1 }",
            ".b .c { x: 1 }",
            ".a:Focus { x: 1 }",
            ".b:Focus { x: 1 }");
    }

    [Fact]
    public void BracesAndSemicolonsInBracketsAndQuotesArePartOfTheValue()
    {
        StyleSheet sheet = Read(".a { fill: picture(\"a;b}.png\", tile 128); width: 2 }");

        sheet.Rules[0].Declarations[0].Value.Should().Be("picture(\"a;b}.png\", tile 128)");
        sheet.Rules[0].Declarations.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(".a {\n  width 640;\n}", 2, "*has no value*")]
    [InlineData(".a {\n  width: ;\n}", 2, "*has no value*")]
    [InlineData(".a {\n  width: 2;\n", 1, "*never closed*")]
    [InlineData("width: 2;", 1, "*belongs in a rule*")]
    [InlineData("\n.a:wild { x: 1 }", 2, "*no state ':wild'*")]
    [InlineData(":focus { x: 1 }", 1, "*the rule around it*")]
    [InlineData("}", 1, "*closes nothing*")]
    [InlineData(".a > .b { x: 1 }", 1, "*is no element*")]
    [InlineData("/* open", 1, "*comment is never closed*")]
    [InlineData("font Rajdhani \"a.ttf\";", 1, "*its name, its weight and its file*")]
    public void WhatIsWrongIsToldWithItsLine(string text, int line, string problem)
    {
        Action reading = () => Read(text);

        MarkupException thrown = reading.Should().Throw<MarkupException>().Which;
        thrown.Line.Should().Be(line);
        thrown.Problem.Should().Match(problem);
    }

    private static StyleSheet Read(string text)
    {
        return StyleReader.Read(text, "Theme.slstyle");
    }

    private static List<string> Describe(StyleSheet sheet)
    {
        List<string> rules = new List<string>();
        foreach (StyleRule rule in sheet.Rules)
        {
            if (rule.Declarations.Count == 0)
            {
                continue;
            }

            StringBuilder words = new StringBuilder();
            foreach (StylePart part in rule.Way)
            {
                words.Append(part.Element);
                foreach (string name in part.Classes)
                {
                    words.Append('.').Append(name);
                }

                if (part.States != ElementStates.None)
                {
                    words.Append(':').Append(part.States);
                }

                words.Append(' ');
            }

            IEnumerable<string> said = rule.Declarations.Select(declaration => declaration.Name + ": " + declaration.Value);
            words.Append(CultureInfo.InvariantCulture, $"{{ {string.Join("; ", said)} }}");
            rules.Add(words.ToString());
        }

        return rules;
    }
}
