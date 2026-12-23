using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tools;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Props;

/// <summary>
/// Makes one prop of the shapes chosen, and of all under them: a file of parts about the middle of their foot, in the materials they
/// had, and one entity of it in their place, as one undo step. The file stays when the step is undone.
/// </summary>
internal static class PropMaker
{
    private const string Folder = "Props/";

    /// <summary>The prop's entity; null with the reason when nothing chosen is a shape.</summary>
    public static Entity? Make(EditorScene scene, IReadOnlyList<Entity> chosen, out string problem)
    {
        problem = string.Empty;
        PropsExtension? extension;
        if (!scene.Game.Modules.TryGet(out extension))
        {
            problem = "This game has no props: list the Props extension in its setup.";
            return null;
        }

        List<Entity> shapes = new List<Entity>();
        for (int i = 0; i < chosen.Count; i++)
        {
            AddShapes(scene, chosen[i], shapes);
        }

        if (shapes.Count == 0 || shapes.Count > PropFile.MostParts)
        {
            problem = "Choose 1 to " + PropFile.MostParts + " shapes to make a prop of them.";
            return null;
        }

        string name = chosen[0].Name;
        string path = FindPath(scene, name);
        Vector3 foot;
        PropFile file = MakeFile(scene, shapes, path, out foot);
        string text = PropFileWriter.Write(file, extension!.Props.Matter);
        string fullPath = Path.Combine(scene.ContentFolder, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        SafeFile.WriteText(fullPath, text);
        scene.ShowFile(path, text);
        return Replace(scene, chosen, name, path, foot);
    }

    private static void AddShapes(EditorScene scene, Entity entity, List<Entity> shapes)
    {
        if (scene.HasComponent(entity, GreyboxTools.SolidKind) && !shapes.Contains(entity))
        {
            shapes.Add(entity);
        }

        IReadOnlyList<Entity> under = scene.GetDescendants(entity);
        for (int i = 0; i < under.Count; i++)
        {
            if (scene.HasComponent(under[i], GreyboxTools.SolidKind) && !shapes.Contains(under[i]))
            {
                shapes.Add(under[i]);
            }
        }
    }

    private static string FindPath(EditorScene scene, string name)
    {
        string path = Folder + name + PropFile.Extension;
        string full = Path.Combine(scene.ContentFolder, path);
        for (int number = 2; File.Exists(full); number++)
        {
            path = Folder + name + " " + number + PropFile.Extension;
            full = Path.Combine(scene.ContentFolder, path);
        }

        return path;
    }

    private static PropFile MakeFile(EditorScene scene, List<Entity> shapes, string path, out Vector3 foot)
    {
        PropFile file = new PropFile(path);
        List<PropLook> looks = new List<PropLook>();
        PropPart[] parts = new PropPart[shapes.Count];
        Vector3 least = new Vector3(float.PositiveInfinity);
        Vector3 most = new Vector3(float.NegativeInfinity);
        for (int i = 0; i < parts.Length; i++)
        {
            SolidDescription solid = GetSolid(scene, shapes[i]);
            Transform world = scene.GetWorldTransform(shapes[i]);
            PropPart part = new PropPart();
            part.Id = i + 1;
            part.Name = shapes[i].Name;
            part.Parent = -1;
            part.Matter = -1;
            part.IsSolid = true;
            part.Lathe = Array.Empty<Vector2>();
            part.Joint.Leader = -1;
            part.Look = FindLook(looks, solid.Material);
            Matrix4x4 sized = Matrix4x4.CreateScale(world.Scale);
            part.Shape = solid.Shape;
            if (world.Scale != Vector3.One)
            {
                part.Shape = solid.Shape.Transform(in sized);
            }

            if (solid.Box != Vector3.Zero)
            {
                part.ShapeType = PropShapeType.Box;
                part.Size = Vector3.Abs(solid.Box * world.Scale);
            }

            part.Place = Matrix4x4.CreateFromQuaternion(world.Rotation);
            part.Place.Translation = world.Position;
            ReadOnlySpan<Vector3> points = part.Shape.Points;
            for (int point = 0; point < points.Length; point++)
            {
                Vector3 there = Vector3.Transform(points[point], part.Place);
                least = Vector3.Min(least, there);
                most = Vector3.Max(most, there);
            }

            parts[i] = part;
        }

        foot = new Vector3((least.X + most.X) / 2, least.Y, (least.Z + most.Z) / 2);
        for (int i = 0; i < parts.Length; i++)
        {
            Vector3 place = parts[i].Place.Translation - foot;
            parts[i].Place.Translation = Vector3.Round(place * 10000) / 10000;
        }

        file.Parts = parts;
        file.Looks = looks.ToArray();
        return file;
    }

    private static SolidDescription GetSolid(EditorScene scene, Entity entity)
    {
        EntityId id = EntityId.Parse(entity.Id);
        Straylight.Framework.Entities.Entity placed = scene.Game.Names.Find(id);
        return scene.Game.Solids.GetDescription(placed);
    }

    // One look a material, named by its file.
    private static int FindLook(List<PropLook> looks, string material)
    {
        for (int i = 0; i < looks.Count; i++)
        {
            if (looks[i].File == material)
            {
                return i;
            }
        }

        PropLook look = new PropLook();
        look.Name = Path.GetFileNameWithoutExtension(material);
        if (look.Name.Length == 0)
        {
            look.Name = "Plain";
        }

        look.File = material;
        look.Worn = string.Empty;
        look.Burnt = string.Empty;
        looks.Add(look);
        return looks.Count - 1;
    }

    private static Entity Replace(EditorScene scene, IReadOnlyList<Entity> chosen, string name, string path, Vector3 foot)
    {
        JsonObject row = new JsonObject();
        row["file"] = path;
        Transform place = Transform.Identity;
        place.Position = foot;
        JsonObject entry = new JsonObject();
        entry[Entity.NameKey] = name;
        SceneTransforms.Write(entry, in place);
        entry[PropTools.RowKind] = row;
        scene.History.BeginGroup("Make prop " + name);
        for (int i = 0; i < chosen.Count; i++)
        {
            scene.DestroyEntity(chosen[i]);
        }

        Entity made = scene.AddEntity(entry);
        scene.History.EndGroup();
        return made;
    }
}
