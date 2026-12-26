using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Framework.Graphics.Tests;
using Straylight.Framework.Painting.Shapes;
using Straylight.Framework.UI.Stages;
using Straylight.Framework.UI.Tests.Drawing;

namespace Straylight.Framework.UI.Tests.Stages;

/// <summary>
/// A game drawing a 64 by 64 main view, its interface a red screen with a stage over its left half (32 by 64 pixels), showing
/// a stage on layer 3: a metre box seen from the front through an orthographic camera 2 m high, so the box fills the stage's width
/// and the middle half of its height.
/// </summary>
public sealed class StageDrawingTestsBuilder : IDisposable
{
    public const string Path = "Stages/Box.slscene";
    public const string Model = "Models/Box.glb";
    public const int Layer = 3;

    private const string Scene = """
        {
          "entities": [
            { "id": "0000000000005901", "name": "Stage Camera", "transform": { "position": [0, 0, 5] },
              "camera": { "projection": "orthographic", "height": 2 } },
            { "id": "0000000000005902", "name": "Box", "meshLook": { "mesh": "Models/Box.glb" } }
          ]
        }
        """;

    public UIPassTestsBuilder Drawing { get; } = new UIPassTestsBuilder();

    public Stage Stage { get; private set; } = null!;

    /// <summary>Says whether the stage is seen and how wide.</summary>
    public StagedModel View { get; private set; } = null!;

    /// <summary>Starts the game, makes the stage and shows it.</summary>
    public Stage Build()
    {
        Drawing.Files.Add(Path, Scene);
        Drawing.Files.Add(MeshTable.GetBuiltPath(Model), BoxBytes());
        Drawing.Build();
        Stage = Drawing.UI.Stages.Create(Path, new StageDescription(Layer));
        View = new StagedModel(Stage, 0, 0, 32, UIPassTestsBuilder.Size, new PaintColor(255, 0, 0, 255));
        Drawing.Show(View);
        return Stage;
    }

    /// <summary>The main view's pixel, 4 bytes, red in the lowest.</summary>
    public uint Pixel(int x, int y)
    {
        uint[] pixels = Drawing.ReadView();
        return pixels[(y * UIPassTestsBuilder.Size) + x];
    }

    /// <summary>Whether the pixel shows the interface's red, give or take a little light from the stage.</summary>
    public static bool IsRed(uint pixel)
    {
        return UIPassTestsBuilder.Red(pixel) > 245 && UIPassTestsBuilder.Green(pixel) < 30 && UIPassTestsBuilder.Blue(pixel) < 30;
    }

    public void Dispose()
    {
        Drawing.Dispose();
    }

    private static byte[] BoxBytes()
    {
        ModelFileWriter model = new ModelFileWriter();
        Vector3[] positions = new Vector3[Boxes.VertexCount];
        Vector3[] normals = new Vector3[Boxes.VertexCount];
        uint[] indices = new uint[Boxes.IndexCount];
        Boxes.Write(Vector3.Zero, Vector3.One, positions, normals, indices, 0);
        ModelFileWriter.Part part = model.Add(positions, indices);
        part.Normals = normals;
        return model.Write();
    }
}
