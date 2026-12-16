using System;
using System.IO;
using System.Text;

using Straylight.Editor.Assets.Materials;
using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Assets.Tests.Materials;

public sealed class MaterialFilesTests
{
    [Fact]
    public void WritesAMaterialTheEngineReadsBack()
    {
        byte[] file = Encoding.UTF8.GetBytes("""{ "parent": "Engine/Rendering/Masters/Metal.slmaster", "parameters": { "tint": [0.78, 0.6, 0.3], "specular": 1.4 } }""");
        MaterialFile material = MaterialFiles.ReadMaterial(file, "Brass.slmat");

        byte[] written = MaterialFiles.Write(material);
        MaterialFile read = MaterialFiles.ReadMaterial(written, "Brass.slmat");

        read.Parent.Should().Be("Engine/Rendering/Masters/Metal.slmaster");
        read.Parameters["specular"].GetSingle().Should().Be(1.4f);
        read.Parameters["tint"][2].GetSingle().Should().Be(0.3f);
    }

    [Fact]
    public void LeavesOutTheParentOfAMaterialWithoutOne()
    {
        MaterialFile material = new MaterialFile();

        byte[] written = MaterialFiles.Write(material);

        string text = Encoding.UTF8.GetString(written);
        text.Should().NotContain("parent");
        text.Should().Contain("\"parameters\"");
    }

    [Fact]
    public void RefusesANameTheEngineWouldRefuse()
    {
        byte[] file = Encoding.UTF8.GetBytes("""{ "parametres": {} }""");

        Action read = () => MaterialFiles.ReadMaterial(file, "Typo.slmat");

        read.Should().Throw<InvalidDataException>().WithMessage("*parametres*");
    }
}
