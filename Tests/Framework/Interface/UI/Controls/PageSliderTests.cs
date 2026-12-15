using System;
using AwesomeAssertions;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>One page of several shows; a new one slides in from the side its place gives while the old one slides out.</summary>
public sealed class PageSliderTests : IDisposable
{
    private readonly PageSliderTestsBuilder _builder = new PageSliderTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ShowsTheSelectedPageAndMakesNoOtherViews()
    {
        _builder.Show(_builder.A);

        _builder.IsShowing(_builder.A).Should().BeTrue();
        _builder.Slider.FindView(_builder.B).Should().BeNull();
        _builder.Slider.FindView(_builder.C).Should().BeNull();
    }

    [Fact]
    public void MakesThePagesViewsFromItsItemTemplate()
    {
        _builder.WithTextPages();

        _builder.Slider.SelectedItem = "Two";
        _builder.Frame();

        _builder.TextOf("Two").Should().Be("Page Two");
    }

    [Fact]
    public void SlidesAPageFurtherOnInFromTheRightAndTheOldOneOutToTheLeft()
    {
        _builder.Show(_builder.A);

        _builder.Show(_builder.B);
        _builder.Frame(0.1f);

        _builder.Slider.IsSliding.Should().BeTrue();
        _builder.OffsetOf(_builder.B).Should().BeInRange(1, 799);
        _builder.OffsetOf(_builder.A).Should().BeInRange(-799, -1);
        _builder.IsShowing(_builder.A).Should().BeTrue();
        _builder.Slider.ClipToBounds.Should().BeTrue("pages are clipped while they slide");
    }

    [Fact]
    public void SlidesAnEarlierPageInFromTheLeft()
    {
        _builder.Show(_builder.C);

        _builder.Show(_builder.A);
        _builder.Frame(0.1f);

        _builder.OffsetOf(_builder.A).Should().BeInRange(-799, -1);
        _builder.OffsetOf(_builder.C).Should().BeInRange(1, 799);
    }

    [Fact]
    public void HidesThePageThatLeftAndClipsNoMoreOnceTheSlideEnds()
    {
        _builder.Show(_builder.A);
        _builder.Show(_builder.B);

        _builder.Frame(0.1f);
        _builder.Frame(0.2f);

        _builder.Slider.IsSliding.Should().BeFalse();
        _builder.IsShowing(_builder.A).Should().BeFalse();
        _builder.OffsetOf(_builder.B).Should().Be(0);
        _builder.Slider.ClipToBounds.Should().BeFalse();
    }

    [Fact]
    public void KeepsEachPagesViewOnceMade()
    {
        _builder.Show(_builder.A);
        Noesis.FrameworkElement first = _builder.Slider.FindView(_builder.A)!;

        _builder.Show(_builder.B);
        _builder.Frame(0.5f);
        _builder.Show(_builder.A);
        _builder.Frame(0.5f);

        _builder.Slider.FindView(_builder.A).Should().BeSameAs(first);
        _builder.IsShowing(_builder.A).Should().BeTrue();
        _builder.IsShowing(_builder.B).Should().BeFalse();
    }

    [Fact]
    public void EndsASlideWhoseFirstFrameIsLongerThanIt()
    {
        _builder.Show(_builder.A);
        _builder.Show(_builder.B);

        _builder.Show(_builder.C, 0.5f);
        _builder.Show(_builder.A, 0.5f);

        _builder.Slider.IsSliding.Should().BeFalse("a slow frame, such as one that builds a page, can pass the whole slide at once");
        _builder.IsShowing(_builder.C).Should().BeFalse();
        _builder.OffsetOf(_builder.A).Should().Be(0);
    }

    [Fact]
    public void EndsARunningSlideWhenThePageChangesAgain()
    {
        _builder.Show(_builder.A);
        _builder.Show(_builder.B);
        _builder.Frame(0.05f);

        _builder.Show(_builder.C);
        _builder.Frame(0.05f);

        _builder.IsShowing(_builder.A).Should().BeFalse();
        _builder.OffsetOf(_builder.B).Should().BeNegative();
        _builder.OffsetOf(_builder.C).Should().BePositive();
    }

    [Fact]
    public void ChangesAtOnceWithoutASlide()
    {
        _builder.WithoutSlide();
        _builder.Show(_builder.A);

        _builder.Show(_builder.B);

        _builder.Slider.IsSliding.Should().BeFalse();
        _builder.IsShowing(_builder.A).Should().BeFalse();
        _builder.IsShowing(_builder.B).Should().BeTrue();
    }

    [Fact]
    public void HidesEveryPageWhenNoneIsSelected()
    {
        _builder.Show(_builder.A);

        _builder.Slider.SelectedItem = null;
        _builder.Frame();

        _builder.IsShowing(_builder.A).Should().BeFalse();
    }

    [Fact]
    public void HandsTheFocusToTheArrivingPageWhenAsked()
    {
        _builder.Slider.FocusArriving = true;
        _builder.Show(_builder.A);

        _builder.Show(_builder.B);

        _builder.ButtonOf(_builder.B).IsKeyboardFocused.Should().BeTrue();
    }
}
