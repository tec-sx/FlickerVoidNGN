using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class ComponentKindsTests
{
    [Fact]
    public void FindsAKindByItsName()
    {
        ComponentKinds kinds = new ComponentKinds();
        TestKind body = new TestKind("rigidBody", 10);
        kinds.Register(body);

        kinds.Find("rigidBody").Should().BeSameAs(body);
        kinds.Find("mover").Should().BeNull();
    }

    [Fact]
    public void ListsKindsInReadingOrder()
    {
        ComponentKinds kinds = new ComponentKinds();
        TestKind late = new TestKind("doorSwing", 100);
        TestKind early = new TestKind("transform", 0);
        TestKind middle = new TestKind("rigidBody", 10);
        TestKind sameAsMiddle = new TestKind("trigger", 10);

        kinds.Register(late);
        kinds.Register(middle);
        kinds.Register(early);
        kinds.Register(sameAsMiddle);

        kinds.All.ToArray().Should().Equal(early, middle, sameAsMiddle, late);
    }

    [Fact]
    public void AKindIsDeclaredOnce()
    {
        ComponentKinds kinds = new ComponentKinds();
        kinds.Register(new TestKind("mover", 0));

        Action again = () => kinds.Register(new TestKind("mover", 5));

        again.Should().Throw<InvalidOperationException>().WithMessage("*mover*");
    }

    private sealed class TestKind : ComponentKind
    {
        public TestKind(string name, int order)
            : base(name, order)
        {
        }

        public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, Straylight.Framework.Scenes.SceneContext context)
        {
        }

        public override void Write(Entity entity, Utf8JsonWriter writer)
        {
        }

        public override bool Has(Entity entity)
        {
            return false;
        }

        public override void Remove(Entity entity)
        {
        }

        public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
        {
        }
    }
}
