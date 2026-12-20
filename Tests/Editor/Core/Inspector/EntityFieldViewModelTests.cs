using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Inspector;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class EntityFieldViewModelTests : IDisposable
{
    private readonly EntityFieldViewModelTestsBuilder _builder = new EntityFieldViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ANewFollowShowsEveryFieldItTakesAndItsTargetIsPickedByName()
    {
        EditorScene scene = _builder.Open();
        Entity camera = scene.Find("Camera")!;
        scene.AddComponent(camera, "follow");
        IReadOnlyList<FieldViewModel> fields = _builder.ShowFollow(scene, camera);

        List<string> labels = new List<string>();
        for (int index = 0; index < fields.Count; index++)
        {
            labels.Add(fields[index].Label);
        }

        labels.Should().Contain(new string[] { "Target", "Offset", "Settle", "Look", "Look Offset" });
        EntityFieldViewModel target = EntityFieldViewModelTestsBuilder.FindTarget(fields);
        target.Name.Should().Be("None");
        target.IsOpen = true;
        EntityChoice? fox = null;
        for (int index = 0; index < target.Matches.Count; index++)
        {
            if (target.Matches[index].Name == "Fox")
            {
                fox = target.Matches[index];
            }
        }

        fox.Should().NotBeNull();
        target.Choose(fox);

        EntityFieldViewModelTestsBuilder.ReadTarget(scene, camera).Should().Be(EntityFieldViewModelTestsBuilder.FoxId);
        IReadOnlyList<FieldViewModel> again = _builder.ShowFollow(scene, camera);
        EntityFieldViewModel shown = EntityFieldViewModelTestsBuilder.FindTarget(again);
        shown.Name.Should().Be("Fox");
    }

    [Fact]
    public void TheEyedropperTakesTheNextEntityClickedAndTheCameraStaysSelected()
    {
        EditorScene scene = _builder.Open();
        Entity camera = scene.Find("Camera")!;
        scene.AddComponent(camera, "follow");
        scene.Selection.Select(camera);
        IReadOnlyList<FieldViewModel> fields = _builder.ShowFollow(scene, camera);
        EntityFieldViewModel target = EntityFieldViewModelTestsBuilder.FindTarget(fields);

        target.Pick();
        target.IsPicking.Should().BeTrue();
        Entity fox = scene.Find("Fox")!;
        scene.Selection.Select(fox);

        target.IsPicking.Should().BeFalse();
        scene.Selection.Selected.Should().BeSameAs(camera);
        EntityFieldViewModelTestsBuilder.ReadTarget(scene, camera).Should().Be(EntityFieldViewModelTestsBuilder.FoxId);
    }
}
