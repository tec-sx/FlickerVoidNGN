using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class ComponentKindTests
{
    [Fact]
    public void ReadsAllItsRowsAtOnce()
    {
        ComponentTable<Swing> table = new ComponentTable<Swing>();
        ComponentKind<Swing> kind = new ComponentKind<Swing>("doorSwing", ComponentKindTestsJson.Default.Swing, table);
        Entity[] entities = new Entity[] { new Entity(1, 1), new Entity(2, 1) };
        using JsonDocument document = JsonDocument.Parse("[{\"angle\":90,\"locked\":true},{\"angle\":-45}]");
        JsonElement[] data = new JsonElement[] { document.RootElement[0], document.RootElement[1] };

        kind.Read(entities, data, null!);

        table.Count.Should().Be(2);
        table.Get(entities[0]).Angle.Should().Be(90);
        table.Get(entities[0]).Locked.Should().BeTrue();
        table.Get(entities[1]).Angle.Should().Be(-45);
        table.Get(entities[1]).Locked.Should().BeFalse();
        kind.Has(entities[1]).Should().BeTrue();
    }

    [Fact]
    public void ARowMayHoldCommentsAndTrailingCommas()
    {
        ComponentTable<Swing> table = new ComponentTable<Swing>();
        ComponentKind<Swing> kind = new ComponentKind<Swing>("doorSwing", ComponentKindTestsJson.Default.Swing, table);
        Entity[] entities = new Entity[] { new Entity(1, 1) };
        using JsonDocument document = JsonDocument.Parse("{\n  // Half open.\n  \"angle\": 45,\n}", JsonFiles.DocumentOptions);
        JsonElement[] data = new JsonElement[] { document.RootElement };

        kind.Read(entities, data, null!);

        table.Get(entities[0]).Angle.Should().Be(45);
    }

    [Fact]
    public void FindsAFieldsRangeByItsNameInUtf8WithoutAllocating()
    {
        ComponentTable<Swing> table = new ComponentTable<Swing>();
        ComponentKind<Swing> kind = new ComponentKind<Swing>("doorSwing", ComponentKindTestsJson.Default.Swing, table);
        kind.SetRange("angle", -180, 180);
        kind.TryGetRange("angle"u8, out double warm, out double _);

        bool found = false;
        bool other = true;
        double least = 0;
        double most = 0;
        long allocated = Allocations.Least(() =>
        {
            found = kind.TryGetRange("angle"u8, out least, out most);
            other = kind.TryGetRange("locked"u8, out double _, out double _);
        });

        found.Should().BeTrue();
        least.Should().Be(-180);
        most.Should().Be(180);
        other.Should().BeFalse();
        allocated.Should().Be(0);
    }

    [Fact]
    public void WritesARowBack()
    {
        ComponentTable<Swing> table = new ComponentTable<Swing>();
        ComponentKind<Swing> kind = new ComponentKind<Swing>("doorSwing", ComponentKindTestsJson.Default.Swing, table);
        Entity entity = new Entity(1, 1);
        ref Swing swing = ref table.Add(entity);
        swing.Angle = 30;
        swing.Locked = true;
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            kind.Write(entity, writer);
        }

        string text = Encoding.UTF8.GetString(stream.ToArray());

        text.Should().Be("{\"angle\":30,\"locked\":true}");
    }

    [Fact]
    public void RemovesDestroyedRowsInOnePass()
    {
        ComponentTable<Swing> table = new ComponentTable<Swing>();
        ComponentKind<Swing> kind = new ComponentKind<Swing>("doorSwing", ComponentKindTestsJson.Default.Swing, table);
        Entity a = new Entity(1, 1);
        Entity b = new Entity(2, 1);
        Entity c = new Entity(3, 1);
        table.Add(a);
        table.Add(b);
        table.Add(c);

        kind.RemoveDestroyed(new Entity[] { a, new Entity(9, 1), c });

        table.Entities.ToArray().Should().Equal(b);
    }

    [Fact]
    public void KeepsItsNameAndOrder()
    {
        ComponentKind<Swing> kind = new ComponentKind<Swing>("doorSwing", ComponentKindTestsJson.Default.Swing, new ComponentTable<Swing>(), 20);

        kind.Name.Should().Be("doorSwing");
        kind.Order.Should().Be(20);
    }

    public struct Swing
    {
        public float Angle;
        public bool Locked;
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(ComponentKindTests.Swing))]
internal sealed partial class ComponentKindTestsJson : JsonSerializerContext
{
}
