using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Tests.Saves;

public class SaveWriterTests
{
    [Fact]
    public void ReadsBackWhatWasWrittenInTheSameOrder()
    {
        SaveWriterTestsBuilder builder = new SaveWriterTestsBuilder();
        Tag drunk = builder.Tags.Declare("Status.Drunk");
        SaveWriter writer = builder.Build();

        writer.Write(true);
        writer.Write(-7);
        writer.Write(2.5f);
        writer.Write(0x1234_5678_9abc_def0UL);
        writer.Write(1234.5);
        writer.Write(new Vector3(1, -2, 0.5f));
        writer.Write(new Quaternion(0.1f, 0.2f, 0.3f, 0.9f));
        writer.Write(drunk);
        writer.Write(new EntityId(42));
        writer.Write(FactValue.From(3));
        writer.Write("Cellar door");
        writer.Write(new byte[] { 1, 2, 3 });

        SaveReader reader = new SaveReader(writer.Written, builder.Tags);
        reader.ReadBool().Should().BeTrue();
        reader.ReadInt().Should().Be(-7);
        reader.ReadNumber().Should().Be(2.5f);
        reader.ReadLong().Should().Be(0x1234_5678_9abc_def0UL);
        reader.ReadDouble().Should().Be(1234.5);
        reader.ReadVector().Should().Be(new Vector3(1, -2, 0.5f));
        reader.ReadRotation().Should().Be(new Quaternion(0.1f, 0.2f, 0.3f, 0.9f));
        reader.ReadTag().Should().Be(drunk);
        reader.ReadId().Should().Be(new EntityId(42));
        reader.ReadFact().Should().Be(FactValue.From(3));
        reader.ReadText().Should().Be("Cellar door");
        reader.ReadBytes().ToArray().Should().Equal(1, 2, 3);
        reader.IsAtEnd.Should().BeTrue();
    }

    [Fact]
    public void TagsAreKeptByNameSoANewNumberingStillReadsThem()
    {
        SaveWriterTestsBuilder builder = new SaveWriterTestsBuilder();
        Tag found = builder.Tags.Declare("Found.CellarKey");
        SaveWriter writer = builder.Build();
        writer.Write(found);
        writer.Write(FactValue.From(found));
        TagRegistry later = new TagRegistry();
        later.Declare("Quest.Cellar");
        Tag foundLater = later.Declare("Found.CellarKey");

        SaveReader reader = new SaveReader(writer.Written, later);

        foundLater.Should().NotBe(found);
        reader.ReadTag().Should().Be(foundLater);
        reader.ReadFact().AsTag.Should().Be(foundLater);
    }

    [Fact]
    public void ATagNoLongerDeclaredReadsAsNone()
    {
        SaveWriterTestsBuilder builder = new SaveWriterTestsBuilder();
        Tag gone = builder.Tags.Declare("Status.Gone");
        SaveWriter writer = builder.Build();
        writer.Write(gone);

        SaveReader reader = new SaveReader(writer.Written, new TagRegistry());

        reader.ReadTag().IsNone.Should().BeTrue();
    }

    [Fact]
    public void ABlockIsReadWholeAndCanBeSkipped()
    {
        SaveWriterTestsBuilder builder = new SaveWriterTestsBuilder();
        SaveWriter writer = builder.Build();
        int first = writer.BeginBlock();
        writer.Write(1);
        writer.Write(2);
        writer.EndBlock(first);
        int second = writer.BeginBlock();
        writer.Write("after");
        writer.EndBlock(second);

        SaveReader reader = new SaveReader(writer.Written, builder.Tags);
        SaveReader skipped = reader.ReadBlock();
        SaveReader kept = reader.ReadBlock();

        skipped.ReadInt().Should().Be(1);
        kept.ReadText().Should().Be("after");
        kept.IsAtEnd.Should().BeTrue();
        reader.IsAtEnd.Should().BeTrue();
    }

    [Fact]
    public void JsonCanBeWrittenStraightIntoTheSave()
    {
        SaveWriterTestsBuilder builder = new SaveWriterTestsBuilder();
        SaveWriter writer = builder.Build();
        int block = writer.BeginBlock();
        using (Utf8JsonWriter json = new Utf8JsonWriter(writer))
        {
            json.WriteStartObject();
            json.WriteNumber("angle", 90);
            json.WriteEndObject();
        }

        writer.EndBlock(block);

        SaveReader reader = new SaveReader(writer.Written, builder.Tags);
        SaveReader row = reader.ReadBlock();
        System.Text.Encoding.UTF8.GetString(row.Rest).Should().Be("{\"angle\":90}");
    }

    [Fact]
    public void ReadingPastTheEndFails()
    {
        SaveWriterTestsBuilder builder = new SaveWriterTestsBuilder();
        SaveWriter writer = builder.Build();
        writer.Write(true);
        byte[] written = writer.Written.ToArray();
        TagRegistry tags = builder.Tags;

        Action read = () =>
        {
            SaveReader reader = new SaveReader(written, tags);
            reader.ReadBool();
            reader.ReadInt();
        };

        read.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ResetKeepsTheBufferForTheNextSave()
    {
        SaveWriterTestsBuilder builder = new SaveWriterTestsBuilder();
        SaveWriter writer = builder.Build();
        for (int i = 0; i < 1000; i++)
        {
            writer.Write(i);
        }

        int capacity = writer.Capacity;
        writer.Reset();
        writer.Write(5);

        writer.Written.Length.Should().Be(4);
        writer.Capacity.Should().Be(capacity);
    }
}
