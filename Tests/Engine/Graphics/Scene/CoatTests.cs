using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Scene;

public sealed class CoatTests
{
    [Fact]
    public void AKeyTellsItsSideAndPlace()
    {
        foreach ((int side, int across, int up, int deep) in new (int, int, int, int)[] { (0, 0, 0, 0), (5, -1, -1, -1), (3, 255, -256, 1023), (2, -256, 255, -1024), (4, 17, -9, 300) })
        {
            uint key = Coat.KeyOf(side, across, up, deep);

            Coat.ReadKey(key, out int readSide, out int readAcross, out int readUp, out int readDeep);

            (readSide, readAcross, readUp, readDeep).Should().Be((side, across, up, deep));
        }
    }

    [Fact]
    public void FindsEveryBrickAndNoOther()
    {
        Coat coat = new Coat();
        for (int number = 0; number < 1200; number++)
        {
            coat.Add(CoatTestsBuilder.KeyOf(number)).Should().Be(number);
            coat.GetSamples(number)[Coat.BrickBytes - 1] = (byte)number;
        }

        coat.Count.Should().Be(1200);
        for (int number = 0; number < 1200; number++)
        {
            coat.Find(CoatTestsBuilder.KeyOf(number)).Should().Be(number);
            coat.GetSamples(number)[Coat.BrickBytes - 1].Should().Be((byte)number);
            coat.GetSamples(number)[0].Should().Be(0, "a new brick has no paint");
        }

        coat.Find(CoatTestsBuilder.KeyOf(1200)).Should().Be(-1);
        coat.Find(Coat.KeyOf(0, 100, 100, 100)).Should().Be(-1);
    }

    [Fact]
    public void KeepsTheOthersWhenSomeGo()
    {
        Coat coat = new Coat();
        for (int number = 0; number < 300; number++)
        {
            int brick = coat.Add(CoatTestsBuilder.KeyOf(number));
            coat.AddLayer(brick, (number % 15) + 1);
            coat.GetSamples(brick)[4] = (byte)number;
        }

        for (int number = 0; number < 300; number += 3)
        {
            int brick = coat.Find(CoatTestsBuilder.KeyOf(number));
            coat.Remove(brick);
        }

        coat.Count.Should().Be(200);
        for (int number = 0; number < 300; number++)
        {
            int brick = coat.Find(CoatTestsBuilder.KeyOf(number));
            if (number % 3 == 0)
            {
                brick.Should().Be(-1);
                continue;
            }

            coat.GetKey(brick).Should().Be(CoatTestsBuilder.KeyOf(number));
            coat.FindChannel(brick, (number % 15) + 1).Should().Be(0);
            coat.GetSamples(brick)[4].Should().Be((byte)number);
        }
    }

    [Fact]
    public void ABrickKeepsItsLayersInTheOrderTheyLieIn()
    {
        Coat coat = new Coat();
        int brick = coat.Add(Coat.KeyOf(0, 0, 0, 0));

        coat.AddLayer(brick, 7).Should().Be(0);
        coat.GetSamples(brick)[0] = 70;
        coat.AddLayer(brick, 3).Should().Be(0, "it lies under the seventh");
        coat.GetSamples(brick)[0] = 30;
        coat.AddLayer(brick, 15).Should().Be(2);
        coat.GetSamples(brick)[2] = 150;
        coat.AddLayer(brick, 5).Should().Be(1);
        coat.GetSamples(brick)[1] = 50;

        coat.GetSamples(brick).Slice(0, 4).ToArray().Should().Equal(30, 50, 70, 150);
        coat.AddLayer(brick, 9).Should().Be(-1, "four layers have room at a place");
        coat.AddLayer(brick, 5).Should().Be(1, "it has that one");
        coat.FindChannel(brick, 15).Should().Be(3);
        coat.FindChannel(brick, 9).Should().Be(-1);

        coat.RemoveLayer(brick, 5);

        coat.GetSamples(brick).Slice(0, 4).ToArray().Should().Equal(30, 70, 150, 0);
        coat.AddLayer(brick, 9).Should().Be(2);
        coat.GetSamples(brick)[2].Should().Be(0);
    }

    [Fact]
    public void ItsBoxHoldsEveryBrick()
    {
        Coat coat = new Coat();
        coat.GetBox().IsEmpty.Should().BeTrue();

        // On what faces +x and stands at x = 1.965: 80 cm along z and up from there, 20 cm deep.
        coat.Add(Coat.KeyOf(0, 2, -1, 9));
        Bounds box = coat.GetBox();

        CoatTestsBuilder.ShouldBeNear(box.Min, new Vector3(1.765f, -0.835f, 1.565f));
        CoatTestsBuilder.ShouldBeNear(box.Max, new Vector3(1.965f, -0.035f, 2.365f));
        coat.ToCells(new Vector3(1.965f, -0.035f, 2.365f)).X.Should().BeApproximately(20, 1e-4f);
    }

    [Fact]
    public void PaintGoesWithAThingMadeLarger()
    {
        // Painted while the thing stood at twice its model's width: a metre of its model is two of paint.
        Coat coat = new Coat(0.1f, new Vector3(2, 1, 1));
        coat.Add(Coat.KeyOf(4, 1, 0, 0));

        Vector3 cells = coat.ToCells(new Vector3(0.5f, 0.5f, 0));

        cells.X.Should().BeApproximately(10.35f, 1e-4f);
        cells.Y.Should().BeApproximately(5.35f, 1e-4f);
        coat.GetBox().Min.X.Should().BeApproximately(0.3825f, 1e-4f);
    }

    [Fact]
    public void FindsACellFromTheWorldAsFromItsThing()
    {
        Coat coat = new Coat(0.05f, new Vector3(2, 1, 0.5f));
        Matrix4x4 world = Matrix4x4.CreateScale(-2, 1, 0.5f) * Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(3, -1, 8);
        Vector3 place = new Vector3(0.4f, 1.3f, -0.8f);

        Matrix4x4 cells = coat.GetWorldToCells(in world);

        CoatTestsBuilder.ShouldBeNear(Vector3.Transform(Vector3.Transform(place, world), cells), coat.ToCells(place));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void TurnsAPlaceAsASideCountsItAndBack(int side)
    {
        Vector3 place = new Vector3(1, 2, 3);

        Vector3 turned = Coat.Turn(side, place);

        turned.Should().Be(CoatTestsBuilder.TurnTo(side, place));
        Coat.Turn(side, turned).Should().Be(place);
    }

    [Fact]
    public void ReadsBackWhatItSaved()
    {
        Coat coat = CoatTestsBuilder.BuildPainted(40, 1);

        Coat read = CoatTestsBuilder.Read(CoatTestsBuilder.Save(coat));

        read.Cell.Should().Be(coat.Cell);
        read.Scale.Should().Be(coat.Scale);
        read.Count.Should().Be(40);
        for (int number = 0; number < 40; number++)
        {
            int before = coat.Find(CoatTestsBuilder.KeyOf(number));
            int after = read.Find(CoatTestsBuilder.KeyOf(number));
            after.Should().BeGreaterThanOrEqualTo(0);
            read.GetLayers(after).Should().Be(coat.GetLayers(before));
            read.GetSamples(after).SequenceEqual(coat.GetSamples(before)).Should().BeTrue();
        }
    }

    [Fact]
    public void TheSamePaintIsTheSameFileInWhateverOrderItCame()
    {
        Coat forth = CoatTestsBuilder.BuildPainted(40, 1);
        Coat back = CoatTestsBuilder.BuildPainted(40, -1);

        CoatTestsBuilder.Save(back).Should().Equal(CoatTestsBuilder.Save(forth));
    }

    [Fact]
    public void BricksWithNoPaintLeftAreNotSaved()
    {
        Coat coat = CoatTestsBuilder.BuildPainted(6, 1);
        coat.GetSamples(2).Clear();
        int faded = coat.Add(Coat.KeyOf(1, 9, 9, 9));
        coat.AddLayer(faded, 2);
        coat.AddLayer(faded, 4);
        coat.GetSamples(faded)[1] = 200;

        Coat read = CoatTestsBuilder.Read(CoatTestsBuilder.Save(coat));

        read.Count.Should().Be(6);
        read.Find(coat.GetKey(2)).Should().Be(-1);
        int kept = read.Find(Coat.KeyOf(1, 9, 9, 9));
        read.FindChannel(kept, 2).Should().Be(-1, "a layer without paint is left out too");
        read.GetSamples(kept)[read.FindChannel(kept, 4)].Should().Be(200);
    }

    [Fact]
    public void AFileIsSmall()
    {
        // A wall 8 m by 4 with a stain fading from its foot: 50 bricks of 972 bytes.
        Coat coat = CoatTestsBuilder.BuildStain();

        byte[] file = CoatTestsBuilder.Save(coat);

        coat.Count.Should().Be(50);
        file.Length.Should().BeLessThan(50 * Coat.BrickBytes / 10);
    }

    [Theory]
    [InlineData("mark")]
    [InlineData("version")]
    [InlineData("count")]
    [InlineData("negative")]
    [InlineData("short")]
    [InlineData("long")]
    [InlineData("paint")]
    [InlineData("empty")]
    public void RefusesADamagedFile(string damage)
    {
        byte[] file = CoatTestsBuilder.Save(CoatTestsBuilder.BuildPainted(12, 1));
        switch (damage)
        {
            case "mark":
                file[0]++;
                break;
            case "version":
                file[4]++;
                break;
            case "count":
                BitConverter.TryWriteBytes(new Span<byte>(file, 8, 4), 2_000_000_000);
                break;
            case "negative":
                BitConverter.TryWriteBytes(new Span<byte>(file, 8, 4), -1);
                break;
            case "short":
                Array.Resize(ref file, file.Length - 40);
                break;
            case "long":
                BitConverter.TryWriteBytes(new Span<byte>(file, 8, 4), 11);
                break;
            case "paint":
                file[file.Length / 2] ^= 0x55;
                break;
            default:
                file = Array.Empty<byte>();
                break;
        }

        Action read = () => CoatTestsBuilder.Read(file);

        read.Should().Throw<InvalidDataException>();
    }

    [Theory]
    [InlineData(0, 1, 1, 1)]
    [InlineData(float.NaN, 1, 1, 1)]
    [InlineData(0.1f, 0, 1, 1)]
    [InlineData(0.1f, 1, float.PositiveInfinity, 1)]
    [InlineData(0.1f, 1, 1, -1)]
    public void RefusesAFileOfNoSize(float cell, float x, float y, float z)
    {
        Coat odd = new Coat(cell, new Vector3(x, y, z));

        Action read = () => CoatTestsBuilder.Read(CoatTestsBuilder.Save(odd));

        read.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void RefusesLayersOutOfTheirOrder()
    {
        // The shader lays them one after another and stops at the first there is none of.
        Coat coat = CoatTestsBuilder.BuildPainted(2, 1);
        CoatTestsBuilder.BreakLayers(coat, 1, 0x0025);

        Action read = () => CoatTestsBuilder.Read(CoatTestsBuilder.Save(coat));

        read.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ACopyIsApartFromIt()
    {
        Coat coat = CoatTestsBuilder.BuildPainted(200, 1);
        byte[] before = CoatTestsBuilder.Save(coat);

        Coat copy = coat.Copy();
        coat.Remove(3);
        coat.GetSamples(0).Fill(9);
        coat.Add(CoatTestsBuilder.KeyOf(700));

        copy.Cell.Should().Be(coat.Cell);
        copy.Scale.Should().Be(coat.Scale);
        copy.Count.Should().Be(200);
        copy.Find(CoatTestsBuilder.KeyOf(700)).Should().Be(-1);
        CoatTestsBuilder.Save(copy).Should().Equal(before);
        copy.Add(CoatTestsBuilder.KeyOf(701));
        coat.Find(CoatTestsBuilder.KeyOf(701)).Should().Be(-1);
    }

    [Fact]
    public void PutsABrickBackAsItWas()
    {
        Coat coat = CoatTestsBuilder.BuildPainted(30, 1);
        Coat before = coat.Copy();
        byte[] file = CoatTestsBuilder.Save(coat);
        uint painted = CoatTestsBuilder.KeyOf(5);
        uint gone = CoatTestsBuilder.KeyOf(6);
        uint made = CoatTestsBuilder.KeyOf(90);
        int brick = coat.Find(painted);
        coat.AddLayer(brick, 15);
        coat.GetSamples(brick).Fill(80);
        coat.Remove(coat.Find(gone));
        coat.AddLayer(coat.Add(made), 2);
        uint changes = coat.Changes;

        coat.Put(painted, before.GetLayers(before.Find(painted)), before.GetSamples(before.Find(painted))).Should().BeTrue();
        coat.Put(gone, before.GetLayers(before.Find(gone)), before.GetSamples(before.Find(gone))).Should().BeTrue();
        coat.Put(made, 0, default).Should().BeTrue();

        coat.Count.Should().Be(30);
        CoatTestsBuilder.Save(coat).Should().Equal(file);
        coat.Changes.Should().NotBe(changes);
        coat.Put(made, 0, default).Should().BeTrue("there is nothing of it to take away");
    }

    [Fact]
    public void RefusesABrickThatCantBe()
    {
        Coat coat = new Coat();
        byte[] samples = new byte[Coat.BrickBytes];

        Action outOfOrder = () => coat.Put(Coat.KeyOf(0, 0, 0, 0), 0x12, samples);
        Action tooShort = () => coat.Put(Coat.KeyOf(0, 0, 0, 0), 0x1, samples.AsSpan(1));

        outOfOrder.Should().Throw<ArgumentException>();
        tooShort.Should().Throw<ArgumentException>();
        coat.Count.Should().Be(0);
    }

    [Fact]
    public void LayersThatChangePlacesTakeTheirPaintAlong()
    {
        Coat coat = new Coat();
        int brick = coat.Add(Coat.KeyOf(0, 0, 0, 0));
        coat.AddLayer(brick, 1);
        coat.AddLayer(brick, 2);
        coat.AddLayer(brick, 3);
        coat.GetSamples(brick)[0] = 10;
        coat.GetSamples(brick)[1] = 20;
        coat.GetSamples(brick)[2] = 30;
        int other = coat.Add(Coat.KeyOf(1, 0, 0, 0));
        coat.AddLayer(other, 3);
        coat.GetSamples(other)[8] = 99;
        uint changes = coat.Changes;
        byte[] numbers = new byte[] { 0, 3, 1, 2, 4 };

        coat.Renumber(numbers);

        coat.GetLayers(brick).Should().Be(0x321);
        coat.GetSamples(brick).Slice(0, 4).ToArray().Should().Equal(20, 30, 10, 0);
        coat.FindChannel(other, 2).Should().Be(0);
        coat.GetSamples(other)[8].Should().Be(99);
        coat.Changes.Should().NotBe(changes);
        coat.Find(Coat.KeyOf(0, 0, 0, 0)).Should().Be(brick);
        CoatTestsBuilder.Read(CoatTestsBuilder.Save(coat)).Count.Should().Be(2);
    }

    [Fact]
    public void ALayerTakenAwayLeavesTheOthersAndNoEmptyBricks()
    {
        Coat coat = new Coat();
        for (int number = 0; number < 40; number++)
        {
            int brick = coat.Add(CoatTestsBuilder.KeyOf(number));
            coat.AddLayer(brick, 2);
            if (number % 2 == 0)
            {
                coat.AddLayer(brick, 5);
                coat.GetSamples(brick)[1] = (byte)(number + 1);
            }

            coat.GetSamples(brick)[0] = 200;
        }

        byte[] numbers = new byte[] { 0, 1, 0, 2, 3, 4 };

        coat.Renumber(numbers);

        coat.Count.Should().Be(20, "a brick with nothing but the layer goes with it");
        for (int number = 0; number < 40; number += 2)
        {
            int brick = coat.Find(CoatTestsBuilder.KeyOf(number));
            coat.GetLayers(brick).Should().Be(4);
            coat.GetSamples(brick)[0].Should().Be((byte)(number + 1));
        }
    }

    [Fact]
    public void AChangeIsTold()
    {
        Coat coat = CoatTestsBuilder.BuildPainted(3, 1);
        uint before = coat.Changes;

        coat.MarkChanged(1);

        coat.Changes.Should().NotBe(before);
    }
}
