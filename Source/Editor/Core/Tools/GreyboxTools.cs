using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tools;

/// <summary>The Greybox base's own tools: the shapes it adds (a box, a cylinder, a wedge and a plane, each a solid of 1 m), shown live as they are edited.</summary>
public static class GreyboxTools
{
    public const string Heading = "Add";
    public const string SolidKind = "solid";
    public const string Section = "Greybox";

    private const int CylinderSides = 16;
    private const float PlaneThickness = 0.05f;
    private const float PlaneSize = 2;

    public static void Register(EditorTools tools)
    {
        tools.AddShapeKind(SolidKind);
        tools.AddLiveKind(SolidKind);
        string box = "{ \"box\": [1, 1, 1] }";
        Solid cylinderShape = Solid.Cylinder(0.5f, 1, CylinderSides);
        string cylinder = WriteSolid(cylinderShape);
        Vector3 one = Vector3.One;
        Solid wedgeShape = Solid.Wedge(one);
        string wedge = WriteSolid(wedgeShape);
        string plane = "{ \"box\": [" + Number(PlaneSize) + ", " + Number(PlaneThickness) + ", " + Number(PlaneSize) + "] }";
        tools.Add(Make("Box", "Cube", box, ViewportKey.B, true), Section);
        tools.Add(Make("Cylinder", "Cylinder", cylinder, null, true), Section);
        tools.Add(Make("Wedge", "Wedge", wedge, null, false), Section);
        tools.Add(Make("Plane", "Plane", plane, null, false), Section);
    }

    private static AddEntry Make(string name, string icon, string row, ViewportKey? key, bool onRail)
    {
        Dictionary<string, string> values = new Dictionary<string, string>();
        values.Add(SolidKind, row);
        List<string> components = new List<string>();
        components.Add("transform");
        components.Add(SolidKind);
        EntityPreset preset = new EntityPreset(name, components, Heading) { Icon = icon, Values = values };
        return new AddEntry(preset, Heading, key, onRail);
    }

    /// <summary>The solid as the scene writes it: its points and faces.</summary>
    public static string WriteSolid(Solid solid)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            SolidJson.Write(writer, solid);
            writer.WriteEndObject();
        }

        byte[] bytes = stream.ToArray();
        return Encoding.UTF8.GetString(bytes);
    }

    private static string Number(float value)
    {
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
