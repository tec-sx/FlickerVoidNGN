using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Looks;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Graphics.Tests.Looks;

public sealed class OutlineRequestsTests : IDisposable
{
    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheNewestRequestShowsAndTheOneBeforeComesBackWhenItGoes()
    {
        Game game = _builder.Build();
        Entity door = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Door", Vector3.One, 1);
        game.Graphics!.Meshes.Add(door, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        Tag hover = game.Tags.Get("Outline.Hover");
        Tag focus = game.Tags.Get("Outline.Focus");
        OutlineRequests outlines = game.Graphics.Outlines;
        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;

        outlines.Request(door, hover, new Vector3(1, 1, 0));
        outlines.Request(door, focus, new Vector3(0, 1, 1));
        game.Graphics.Update();
        rows.Outline[0].Should().Be(new Vector4(0, 1, 1, 1));

        outlines.Withdraw(door, focus);
        game.Graphics.Update();
        rows.Outline[0].Should().Be(new Vector4(1, 1, 0, 1));

        outlines.Withdraw(door, hover);
        game.Graphics.Update();
        rows.Outline[0].W.Should().Be(0);
        outlines.TryGetColor(door, out Vector3 _).Should().BeFalse();
    }

    [Fact]
    public void AskingAgainForAReasonMovesItToTheTopWithItsNewColour()
    {
        Game game = _builder.Build();
        Entity door = _builder.AddEntity(Vector3.Zero);
        Tag hover = game.Tags.Get("Outline.Hover");
        Tag focus = game.Tags.Get("Outline.Focus");
        OutlineRequests outlines = game.Graphics!.Outlines;

        outlines.Request(door, hover, new Vector3(1, 0, 0));
        outlines.Request(door, focus, new Vector3(0, 1, 0));
        outlines.Request(door, hover, new Vector3(0, 0, 1));

        outlines.TryGetColor(door, out Vector3 color).Should().BeTrue();
        color.Should().Be(new Vector3(0, 0, 1));
        outlines.Withdraw(door, hover);
        outlines.TryGetColor(door, out color).Should().BeTrue();
        color.Should().Be(new Vector3(0, 1, 0));
    }

    [Fact]
    public void ALookAddedLaterTakesTheOutlineAlreadyAskedFor()
    {
        Game game = _builder.Build();
        Entity door = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Door", Vector3.One, 1);
        game.Graphics!.Outlines.Request(door, game.Tags.Get("Outline.Hover"), new Vector3(1, 0.5f, 0));

        game.Graphics.Meshes.Add(door, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);

        game.Graphics.GetScene(RenderLayers.World).Meshes.Outline[0].Should().Be(new Vector4(1, 0.5f, 0, 1));
    }

    [Fact]
    public void ADestroyedEntitysRequestsAreForgotten()
    {
        Game game = _builder.Build();
        Entity door = _builder.AddEntity(Vector3.Zero);
        game.Graphics!.Outlines.Request(door, game.Tags.Get("Outline.Hover"), Vector3.One);

        game.Entities.Destroy(door);
        _builder.Run(1);

        game.Graphics.Outlines.Count.Should().Be(0);
    }
}
