using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Extensions.Props.Matter;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Props.Files;

/// <summary>
/// Writes a <c>.slprop</c> as a person would: only what is not the default, each look, variant, part and helper on a line of its own.
/// What it writes is read as the same prop.
/// </summary>
public static class PropFileWriter
{
    public static string Write(PropFile file, PropMatterTable matter)
    {
        StringBuilder text = new StringBuilder();
        text.Append("{\n");
        text.Append("  \"matter\": ").Append(Quote(matter.Get(file.Matter).Name));
        if (file.Body != PropBodyType.Still)
        {
            AddWord(text, "body", PropFileReader.BodyNames[(int)file.Body]);
        }

        if (file.Mass > 0)
        {
            AddRaw(text, "mass", Number(file.Mass));
        }

        if (file.Loosens > 0)
        {
            AddRaw(text, "loosens", Number(file.Loosens));
        }

        if (file.Handle != PropHandleType.Auto)
        {
            AddWord(text, "handle", PropFileReader.HandleNames[(int)file.Handle]);
        }

        if (!file.IsObstacle)
        {
            AddRaw(text, "obstacle", "false");
        }

        if (!file.Burns)
        {
            AddRaw(text, "burns", "false");
        }

        if (!file.Marks)
        {
            AddRaw(text, "marks", "false");
        }

        string[] looks = new string[file.Looks.Length];
        for (int i = 0; i < looks.Length; i++)
        {
            looks[i] = WriteLook(in file.Looks[i]);
        }

        string[] variants = new string[file.Variants.Length];
        for (int i = 0; i < variants.Length; i++)
        {
            variants[i] = WriteVariant(file, in file.Variants[i]);
        }

        string[] parts = new string[file.Parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i] = WritePart(file, in file.Parts[i], matter);
        }

        string[] helpers = new string[file.Helpers.Length];
        for (int i = 0; i < helpers.Length; i++)
        {
            helpers[i] = WriteHelper(file, in file.Helpers[i]);
        }

        AddList(text, "looks", looks);
        AddList(text, "variants", variants);
        AddList(text, "parts", parts);
        AddList(text, "helpers", helpers);
        if (file.Break is not null)
        {
            AddRaw(text, "break", WriteBreak(file, file.Break));
        }

        text.Append("\n}\n");
        return text.ToString();
    }

    private static string WriteLook(in PropLook look)
    {
        using MemoryStream stream = new MemoryStream();
        Utf8JsonWriter writer = Begin(stream);
        WriteText(writer, "name", look.Name);
        WriteText(writer, "file", look.File);
        WriteText(writer, "worn", look.Worn);
        WriteText(writer, "burnt", look.Burnt);
        return End(writer, stream);
    }

    private static string WriteVariant(PropFile file, in PropVariant variant)
    {
        using MemoryStream stream = new MemoryStream();
        Utf8JsonWriter writer = Begin(stream);
        WriteText(writer, "name", variant.Name);
        writer.WriteStartObject("looks");
        for (int i = 0; i < variant.Files.Length; i++)
        {
            WriteText(writer, file.Looks[i].Name, variant.Files[i]);
        }

        writer.WriteEndObject();
        return End(writer, stream);
    }

    private static string WritePart(PropFile file, in PropPart part, PropMatterTable matter)
    {
        using MemoryStream stream = new MemoryStream();
        Utf8JsonWriter writer = Begin(stream);
        writer.WriteNumber("id", part.Id);
        if (part.Name != "Part." + part.Id)
        {
            WriteText(writer, "name", part.Name);
        }

        WriteShape(writer, in part);
        WriteVector(writer, "position", part.Place.Translation);
        WriteRotation(writer, Quaternion.CreateFromRotationMatrix(part.Place));
        WriteText(writer, "look", file.Looks[part.Look].Name);
        if (part.Matter >= 0)
        {
            writer.WriteString("matter", matter.Get(part.Matter).Name);
        }

        if (part.Parent >= 0)
        {
            writer.WriteNumber("parent", file.Parts[part.Parent].Id);
        }

        if (!part.IsSolid)
        {
            writer.WriteBoolean("solid", false);
        }

        if (part.Joint.Type != PropJointType.None)
        {
            WriteJoint(writer, file, in part.Joint);
        }

        return End(writer, stream);
    }

    private static void WriteShape(Utf8JsonWriter writer, in PropPart part)
    {
        switch (part.ShapeType)
        {
            case PropShapeType.Box:
                WriteVector(writer, "box", part.Size);
                if (part.Bevel > 0)
                {
                    writer.WriteNumber("bevel", part.Bevel);
                }

                break;
            case PropShapeType.Wedge:
                WriteVector(writer, "wedge", part.Size);
                break;
            case PropShapeType.Cylinder:
                WriteVector(writer, "cylinder", new Vector3(part.Size.X, part.Size.Y, part.Sides));
                break;
            case PropShapeType.Lathe:
                writer.WriteStartArray("lathe");
                for (int i = 0; i < part.Lathe.Length; i++)
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(part.Lathe[i].X);
                    writer.WriteNumberValue(part.Lathe[i].Y);
                    writer.WriteEndArray();
                }

                writer.WriteEndArray();
                writer.WriteNumber("sides", part.Sides);
                if (part.Wall > 0)
                {
                    writer.WriteNumber("wall", part.Wall);
                }

                break;
            default:
                SolidJson.Write(writer, part.Shape);
                break;
        }
    }

    private static void WriteJoint(Utf8JsonWriter writer, PropFile file, in PropJoint joint)
    {
        double unit = 1;
        double most = PropFileReader.MostSize;
        double speed = 0.5;
        writer.WriteStartObject("joint");
        writer.WriteString("type", PropFileReader.JointNames[(int)joint.Type]);
        if (joint.Drive != PropDriveType.Toggle)
        {
            writer.WriteString("drive", PropFileReader.DriveNames[(int)joint.Drive]);
        }

        if (joint.Leader >= 0)
        {
            writer.WriteNumber("leader", file.Parts[joint.Leader].Id);
        }

        WriteVector(writer, "axis", joint.Axis);
        if (joint.Type == PropJointType.Hinge)
        {
            WriteVector(writer, "point", joint.Point);
            unit = 180 / Math.PI;
            most = 180;
            speed = 90;
        }

        double least = Math.Round(joint.Min * unit, 4);
        double farthest = Math.Round(joint.Max * unit, 4);
        double open = Math.Round(joint.Open * unit, 4);
        double pace = Math.Round(joint.Speed * unit, 4);
        if (least > -most || farthest < most)
        {
            WriteUnless(writer, "min", least, 0);
            WriteUnless(writer, "max", farthest, 0);
        }

        double usual = farthest;
        if (farthest == 0)
        {
            usual = least;
        }

        WriteUnless(writer, "open", open, usual);
        WriteUnless(writer, "speed", pace, speed);
        if (joint.Friction >= 0)
        {
            writer.WriteNumber("friction", joint.Friction);
        }

        if (joint.Spring > 0)
        {
            writer.WriteNumber("spring", joint.Spring);
        }

        writer.WriteEndObject();
    }

    private static string WriteHelper(PropFile file, in PropHelper helper)
    {
        using MemoryStream stream = new MemoryStream();
        Utf8JsonWriter writer = Begin(stream);
        WriteText(writer, "name", helper.Name);
        writer.WriteString("type", PropFileReader.HelperNames[(int)helper.Type]);
        if (helper.Part >= 0)
        {
            writer.WriteString("part", file.Parts[helper.Part].Name);
        }

        WriteVector(writer, "position", helper.Position);
        WriteRotation(writer, helper.Rotation);
        if (helper.Type == PropHelperType.Sound)
        {
            WriteText(writer, "sound", helper.Sound);
            writer.WriteString("while", PropFileReader.WhileNames[(int)helper.While]);
        }
        else if (helper.Type == PropHelperType.Seat)
        {
            if (helper.Parameter != PropFileReader.SeatParameter)
            {
                WriteText(writer, "parameter", helper.Parameter);
            }
        }
        else if (helper.Type == PropHelperType.Light)
        {
            WriteLight(writer, file, in helper);
        }

        return End(writer, stream);
    }

    private static void WriteLight(Utf8JsonWriter writer, PropFile file, in PropHelper helper)
    {
        WriteVector(writer, "color", helper.Color);
        writer.WriteNumber("intensity", helper.Intensity);
        writer.WriteNumber("range", helper.Range);
        if (helper.Cone > 0)
        {
            writer.WriteNumber("cone", helper.Cone);
        }

        if (helper.Flicker > 0)
        {
            writer.WriteNumber("flicker", helper.Flicker);
        }

        if (helper.Shadows)
        {
            writer.WriteBoolean("shadows", true);
        }

        if (!helper.IsOn)
        {
            writer.WriteBoolean("on", false);
        }

        if (helper.GlowLook >= 0)
        {
            writer.WriteStartObject("glow");
            writer.WriteString("look", file.Looks[helper.GlowLook].Name);
            writer.WriteString("file", helper.GlowFile);
            writer.WriteEndObject();
        }
    }

    private static string WriteBreak(PropFile file, PropBreak how)
    {
        using MemoryStream stream = new MemoryStream();
        Utf8JsonWriter writer = Begin(stream);
        writer.WriteString("type", PropFileReader.BreakNames[(int)how.Type]);
        WriteUnless(writer, "pieces", how.Pieces, 4);
        WriteUnless(writer, "layers", how.Layers, 2);
        WriteUnless(writer, "seed", how.Seed, 1);
        if (how.Speed > 0)
        {
            writer.WriteNumber("speed", how.Speed);
        }

        if (how.Parts.Length > 0)
        {
            writer.WriteStartArray("parts");
            for (int i = 0; i < how.Parts.Length; i++)
            {
                writer.WriteStringValue(file.Parts[how.Parts[i]].Name);
            }

            writer.WriteEndArray();
        }

        return End(writer, stream);
    }

    private static void WriteText(Utf8JsonWriter writer, string name, string value)
    {
        if (value.Length > 0)
        {
            writer.WriteString(name, value);
        }
    }

    private static void WriteUnless(Utf8JsonWriter writer, string name, double value, double usual)
    {
        if (value != usual)
        {
            writer.WriteNumber(name, value);
        }
    }

    private static void WriteVector(Utf8JsonWriter writer, string name, Vector3 value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    // One that turns nothing is left out; W is written positive, so the same turn is always the same text.
    private static void WriteRotation(Utf8JsonWriter writer, Quaternion value)
    {
        double sign = 1;
        if (value.W < 0)
        {
            sign = -1;
        }

        double x = Math.Round(value.X * sign, 5);
        double y = Math.Round(value.Y * sign, 5);
        double z = Math.Round(value.Z * sign, 5);
        if (x == 0 && y == 0 && z == 0)
        {
            return;
        }

        writer.WriteStartArray("rotation");
        writer.WriteNumberValue(x);
        writer.WriteNumberValue(y);
        writer.WriteNumberValue(z);
        writer.WriteNumberValue(Math.Round(value.W * sign, 5));
        writer.WriteEndArray();
    }

    private static Utf8JsonWriter Begin(MemoryStream stream)
    {
        Utf8JsonWriter writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        return writer;
    }

    // Spaced as the files written by hand are.
    private static string End(Utf8JsonWriter writer, MemoryStream stream)
    {
        writer.WriteEndObject();
        writer.Dispose();
        string packed = Encoding.UTF8.GetString(stream.ToArray());
        StringBuilder spaced = new StringBuilder(packed.Length * 5 / 4);
        bool isText = false;
        for (int i = 0; i < packed.Length; i++)
        {
            char letter = packed[i];
            bool isQuote = letter == '"' && (i == 0 || packed[i - 1] != '\\');
            isText ^= isQuote;
            if (!isText && letter == '}' && packed[i - 1] != '{')
            {
                spaced.Append(' ');
            }

            spaced.Append(letter);
            bool opens = letter == '{' && packed[i + 1] != '}';
            if (!isText && (letter == ',' || letter == ':' || opens))
            {
                spaced.Append(' ');
            }
        }

        return spaced.ToString();
    }

    private static void AddList(StringBuilder text, string name, string[] items)
    {
        if (items.Length == 0)
        {
            return;
        }

        text.Append(",\n  \"").Append(name).Append("\": [");
        for (int i = 0; i < items.Length; i++)
        {
            if (i > 0)
            {
                text.Append(',');
            }

            text.Append("\n    ").Append(items[i]);
        }

        text.Append("\n  ]");
    }

    private static void AddWord(StringBuilder text, string name, string value)
    {
        AddRaw(text, name, Quote(value));
    }

    private static void AddRaw(StringBuilder text, string name, string value)
    {
        text.Append(",\n  \"").Append(name).Append("\": ").Append(value);
    }

    private static string Quote(string value)
    {
        return "\"" + JsonEncodedText.Encode(value).ToString() + "\"";
    }

    private static string Number(float value)
    {
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
