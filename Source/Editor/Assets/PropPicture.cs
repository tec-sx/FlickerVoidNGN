using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

using Straylight.Editor.Assets.Materials;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Editor.Assets;

/// <summary>A tile's picture of a prop, its solids in their materials' colours, drawn as a model's is with no GPU.</summary>
public static class PropPicture
{
    /// <summary>A menu's picture as the bitmap its row shows.</summary>
    public static FuncValueConverter<uint[]?, Bitmap?> ToBitmap { get; } = new FuncValueConverter<uint[]?, Bitmap?>(ThumbnailSource.CreateBitmap);

    private const int Width = ThumbnailSource.Width;
    private const int Height = ThumbnailSource.Height;
    private const int Margin = 10;

    // Of a paint that can't be read, and of one that shines by itself.
    private static readonly Vector3 Unknown = new Vector3(0.5f, 0.45f, 0.4f);

    public static uint[] Draw(PropFile file, ResourceManager resources)
    {
        Matrix4x4 view = Matrix4x4.CreateFromYawPitchRoll(-0.62f, 0.4f, 0);
        List<Vector3> corners = new List<Vector3>();
        List<int> looks = new List<int>();
        for (int i = 0; i < file.Parts.Length; i++)
        {
            Matrix4x4 place = file.Parts[i].Place * view;
            AddFaces(file.Parts[i].Shape, in place, corners);
            while (looks.Count < corners.Count / 3)
            {
                looks.Add(file.Parts[i].Look);
            }
        }

        Vector3 least = new Vector3(float.PositiveInfinity);
        Vector3 most = new Vector3(float.NegativeInfinity);
        for (int i = 0; i < corners.Count; i++)
        {
            least = Vector3.Min(least, corners[i]);
            most = Vector3.Max(most, corners[i]);
        }

        Vector3 size = most - least;
        float scale = MathF.Min((Width - Margin) / size.X, (Height - Margin) / size.Y);
        Vector3 middle = (least + most) / 2;
        Vector3 screen = new Vector3(Width / 2, Height / 2, 0);
        Vector3 sizes = new Vector3(scale, -scale, scale);
        Vector3[] tints = new Vector3[file.Looks.Length];
        for (int i = 0; i < tints.Length; i++)
        {
            tints[i] = FindTint(file.Looks[i].File, resources);
        }

        uint[] pixels = new uint[Width * Height];
        float[] depth = new float[pixels.Length];
        Array.Fill(depth, float.NegativeInfinity);
        for (int i = 0; i < looks.Count; i++)
        {
            Vector3 a = ((corners[i * 3] - middle) * sizes) + screen;
            Vector3 b = ((corners[(i * 3) + 1] - middle) * sizes) + screen;
            Vector3 c = ((corners[(i * 3) + 2] - middle) * sizes) + screen;
            ModelThumbnail.Triangle(a, b, c, tints[looks[i]], pixels, depth);
        }

        return pixels;
    }

    // Each face as a fan from its first corner.
    private static void AddFaces(Solid shape, in Matrix4x4 place, List<Vector3> corners)
    {
        ReadOnlySpan<Vector3> points = shape.Points;
        for (int face = 0; face < shape.FaceCount; face++)
        {
            ReadOnlySpan<int> around = shape.GetFace(face);
            Vector3 first = Vector3.Transform(points[around[0]], place);
            for (int i = 1; i < around.Length - 1; i++)
            {
                Vector3 second = Vector3.Transform(points[around[i]], place);
                Vector3 third = Vector3.Transform(points[around[i + 1]], place);
                corners.Add(first);
                corners.Add(second);
                corners.Add(third);
            }
        }
    }

    private static Vector3 FindTint(string path, ResourceManager resources)
    {
        if (path.Length == 0 || !resources.Exists(path))
        {
            return Unknown;
        }

        try
        {
            using Stream stream = resources.Open(path);
            using MemoryStream copy = new MemoryStream();
            stream.CopyTo(copy);
            MaterialFile material = MaterialFiles.ReadMaterial(copy.ToArray(), path);
            JsonElement tint;
            if (material.Parameters.TryGetValue("tint", out tint) && tint.ValueKind == JsonValueKind.Array)
            {
                return new Vector3(tint[0].GetSingle(), tint[1].GetSingle(), tint[2].GetSingle());
            }
        }
        catch (Exception exception) when (exception is IOException || exception is JsonException || exception is InvalidDataException)
        {
            return Unknown;
        }

        return Unknown;
    }
}
