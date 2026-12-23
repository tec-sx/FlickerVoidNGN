using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Props;
using Straylight.Extensions.Senses;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Kits.Attributes;

namespace Straylight.Editor.Tests;

/// <summary>A game for the editor's tests: the Architect, the Terrain, the Water, the Foliage, the Props, the Senses, the Vehicles and the Attributes as its modules, the Engine's built content, one person with one skill, and a box model and two plants made in memory.</summary>
public sealed class TestGameSetup : GameSetup
{
    public const string BoxModel = "Models/Box.glb";

    private FolderSource? _files;

    public override void Configure(GameOptions options, string contentFolder)
    {
        _files = new FolderSource(contentFolder);
        MemoryFileSource made = new MemoryFileSource("made", false);
        made.Add("Tags.sltags", "{ \"tags\": [ \"Skill.Persuasion\", \"Skill.Perception\", \"Person.Ada\", \"Perk.SilverTongue\", \"Perk.Manners\" ] }");
        made.Add("Data/Persuasion.sldata", "{ \"type\": \"attribute\", \"id\": \"Skill.Persuasion\", \"name\": { \"key\": \"Skill.Persuasion.Name\", \"text\": \"Persuasion\" }, \"most\": 10 }");
        made.Add("Data/Ada.sldata", "{ \"type\": \"sheet\", \"id\": \"Person.Ada\", \"name\": { \"key\": \"Person.Ada.Name\", \"text\": \"Ada\" }, \"values\": [ { \"attribute\": \"Skill.Persuasion\", \"value\": 3 } ] }");
        string built = MeshTable.GetBuiltPath(BoxModel);
        made.Add(built, MakeBox());
        made.Add("Foliage/Grass.slfoliage", "{ \"habit\": \"grass\", \"seed\": 3 }");
        made.Add("Foliage/Oak.slfoliage", "{ \"habit\": \"round\", \"seed\": 7 }");
        options.Engine.Workers = 0;
        options.Engine.Resources.Sources = new IFileSource[] { _files, made };
        options.TagsFile = "Tags.sltags";
        options.Modules = new GameModule[] { new ArchitectExtension(), new TerrainExtension(), new WaterExtension(), new FoliageExtension(), new PropsExtension(), new SensesExtension(), new VehiclesExtension(), new AttributesKit() };
        options.DataFolder = "Data";
    }

    public override void Dispose()
    {
        if (_files is not null)
        {
            _files.Dispose();
            _files = null;
        }
    }

    // A box of 2 m a side: four corners on each face, so each face has its own normal.
    private static byte[] MakeBox()
    {
        Vector3[] normals = new Vector3[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
        Vector3[] positions = new Vector3[24];
        Vector3[] faceNormals = new Vector3[24];
        uint[] indices = new uint[36];
        for (int face = 0; face < 6; face++)
        {
            Vector3 normal = normals[face];
            Vector3 side = new Vector3(normal.Y, normal.Z, normal.X);
            Vector3 up = Vector3.Cross(normal, side);
            int first = face * 4;
            positions[first] = normal - side - up;
            positions[first + 1] = normal + side - up;
            positions[first + 2] = normal + side + up;
            positions[first + 3] = normal - side + up;
            for (int corner = 0; corner < 4; corner++)
            {
                faceNormals[first + corner] = normal;
            }

            int at = face * 6;
            indices[at] = (uint)first;
            indices[at + 1] = (uint)(first + 1);
            indices[at + 2] = (uint)(first + 2);
            indices[at + 3] = (uint)first;
            indices[at + 4] = (uint)(first + 2);
            indices[at + 5] = (uint)(first + 3);
        }

        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part part = model.Add(positions, indices);
        part.Normals = faceNormals;
        return model.Write();
    }
}
