using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tests.Models;

namespace Straylight.Framework.Elements.Tests.Controls;

/// <summary>A value between two others, shown and changed by its parts.</summary>
public sealed class SliderControlTests
{
    // Its thumb is 20 wide, so it runs along 180 of the 200.
    private const string Amount = """
        <Row holds-focus="true" align="left top">
          <Slider id="slider" width="200" height="20" value="{Volume}" least="0" most="10" step="1">
            <Box id="fill" part="fill" height="4" align="left center" fill="#FFFFFF"/><Box id="thumb" part="thumb" size="20 20" align="left" fill="#FFFFFF"/>
          </Slider>
          <Button id="beside" size="50"/>
        </Row>
        """;

    private const string Choice = """
        <Slider id="slider" size="200 20" align="left top" value="{Volume}" most="{Most}" step="1">
          <Box id="less" part="less" size="20" align="left" fill="#FFFFFF"/><Text text="{Volume}"/><Box id="more" part="more" size="20" align="right" fill="#FFFFFF"/>
        </Slider>
        """;

    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();
    private readonly TestModel _model = new TestModel().With("Volume", 5f).With("Most", 2);

    [Fact]
    public void ItsPartsStandWhereItsValueIs()
    {
        _screen.Build(Amount, _model);
        _screen.Bounds("thumb").Least.Should().Be(new Vector2(90, 0));
        _screen.Bounds("fill").Should().Be((new Vector2(0, 8), new Vector2(100, 12)));

        _model["Volume"] = 10f;
        _screen.Update();

        _screen.Bounds("thumb").Most.X.Should().Be(200);
        _screen.Bounds("fill").Most.X.Should().Be(190);
    }

    [Fact]
    public void TheKeysStepItAndTheFocusStays()
    {
        _model["Volume"] = 8f;
        _screen.Build(Amount, _model);

        _screen.Step(FocusDirectionType.Right).Should().Be("slider");
        _model["Volume"].Should().Be(9f);
        _screen.Step(FocusDirectionType.Right);
        _screen.Step(FocusDirectionType.Right).Should().Be("slider", "it is as far as it goes and still in focus");
        _model["Volume"].Should().Be(10f);
        _screen.Step(FocusDirectionType.Left);
        _model["Volume"].Should().Be(9f);
    }

    [Fact]
    public void APressAlongItTakesItThereAndADragGoesOnPastItsEnds()
    {
        _screen.Build(Amount, _model);

        _screen.Drag(new Vector2(27, 10), new Vector2(65, 300));
        _model["Volume"].Should().Be(3f, "its middle comes under the pointer, a step at a time");
        _screen.Drag(new Vector2(30 + 54, 10), new Vector2(900, 10));
        _model["Volume"].Should().Be(10f);
    }

    [Fact]
    public void TakenByItsThumbItStaysWhereItWasTaken()
    {
        _screen.Build(Amount.Replace("step=\"1\"", ""), _model);

        _screen.Drag(new Vector2(92, 10), new Vector2(92, 11));
        _model["Volume"].Should().Be(5f);
        _screen.Drag(new Vector2(92, 11), new Vector2(110, 11));
        _model["Volume"].Should().Be(6f);
    }

    [Fact]
    public void ItsLessAndMoreStepItAndAreOfNoUseAtItsEnds()
    {
        _model["Volume"] = 0f;
        _screen.Build(Choice, _model);
        _screen.States("less").Should().HaveFlag(ElementStates.Disabled);

        _screen.Click("more");
        _screen.States("less").Should().NotHaveFlag(ElementStates.Disabled);
        _screen.Click("more");
        _screen.Click("more");

        _model["Volume"].Should().Be(2f);
        _screen.States("more").Should().HaveFlag(ElementStates.Disabled);
        _screen.Texts().Should().Equal("2");
        _screen.Drag(new Vector2(100, 10), new Vector2(30, 10));
        _model["Volume"].Should().Be(2f, "between the two there is nothing to drag along");
        _screen.Click("less");
        _model["Volume"].Should().Be(1f);
    }

    [Fact]
    public void HeldItsMoreGoesOn()
    {
        _model.With("Volume", 0f).With("Most", 9);
        _screen.Build(Choice, _model);

        _screen.Point("more");
        _screen.Screen.PressPointer();
        _screen.Play(0.3f);
        _model["Volume"].Should().Be(1f);
        _screen.Play(0.3f);
        _model["Volume"].Should().Be(4f);
        _screen.Screen.ReleasePointer();
        _screen.Play(0.5f);
        _model["Volume"].Should().Be(4f);
    }

    [Fact]
    public void WithoutAModelItKeepsItsOwnValue()
    {
        _screen.Build("""<Slider id="slider" size="100 20" align="left top" value="0.5"><Box id="fill" part="fill" fill="#FFFFFF"/></Slider>""");
        _screen.Bounds("fill").Most.X.Should().Be(50);

        _screen.Point("slider");
        _screen.Step(FocusDirectionType.Right);

        _screen.Bounds("fill").Most.X.Should().BeApproximately(55, 0.01f, "the keys go a twentieth where no step is said");
    }

    [Fact]
    public void AValueCanBeAPartOfTheRoomInAnyStyle()
    {
        _model["Volume"] = 0.25f;
        _screen.Build("""<Box align="left top" size="200 10"><Box id="meter" width="{Volume:0%}" align="left" fill="#FFFFFF"/></Box>""", _model);

        _screen.Bounds("meter").Most.X.Should().Be(50);
    }

    [Theory]
    [InlineData("""<Box><Box part="thumb"/></Box>""", "*a part lies in a Slider, a Scroll or a Field*")]
    [InlineData("""<Slider><Box part="bar"/></Slider>""", "*a Slider's part is its track, fill, thumb, less or more*")]
    [InlineData("""<Scroll><Box><Box part="bar"/></Box></Scroll>""", "*a bar stands in its Scroll itself*")]
    public void APartInTheWrongPlaceIsTold(string view, string told)
    {
        _screen.Build(view);

        _screen.Library.Problems.Messages.Should().ContainSingle().Which.Should().Match(told);
    }
}
