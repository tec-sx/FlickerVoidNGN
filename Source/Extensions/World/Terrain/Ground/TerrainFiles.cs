using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>
/// A ground's files: the head, <c>Name.slterrain</c> (JSON), and beside it, in <c>Name.tiles</c>, a small binary file for each tile
/// that is not flat, bare and whole (<c>x07z12.sltile</c>), so hands that worked on different tiles never meet in one file. A wrong
/// value is told and stands at its default; a tile whose file is damaged is told and stays flat.
/// </summary>
internal static class TerrainFiles
{
    public const string TileExtension = ".sltile";

    private const uint TileMark = 0x54544C53;
    private const int TileVersion = 1;
    private const int HeadVersion = 1;
    private const int Kinds = 4;

    /// <summary>How far, in metres, two tiles' files may differ along the edge they share.</summary>
    private const float SeamTolerance = 0.001f;

    /// <summary>
    /// The ground as its files have it, its final ground not yet made; null, and told, when its head can't be read. An empty tile's file
    /// is one an editor took back: its tile is flat.
    /// </summary>
    public static TerrainGrid? Load(ResourceManager resources, string path, TagRegistry tags, List<string> problems)
    {
        TerrainHead? head = LoadHead(resources, path, tags, problems);
        if (head is null)
        {
            return null;
        }

        TerrainGrid grid = new TerrainGrid(head);
        bool[] read = new bool[grid.Flags.Length];
        string[] files = resources.List(GetTileFolder(path), "*" + TileExtension);
        for (int i = 0; i < files.Length; i++)
        {
            try
            {
                byte[] file = resources.ReadBytes(files[i]);
                if (file.Length == 0)
                {
                    continue;
                }

                int tileX;
                int tileZ;
                if (!TryParseTilePath(files[i], out tileX, out tileZ))
                {
                    problems.Add(files[i] + " is no tile's name, such as x07z12.sltile, so it is left out.");
                    continue;
                }

                if (tileX >= grid.TilesX || tileZ >= grid.TilesZ)
                {
                    problems.Add(files[i] + " lies outside a ground of " + grid.TilesX + " by " + grid.TilesZ + " tiles, so it is left out.");
                    continue;
                }

                ReadTile(file, files[i], grid, tileX, tileZ, read, problems);
                read[(tileZ * grid.TilesX) + tileX] = true;
            }
            catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is ResourceException)
            {
                problems.Add(files[i] + " can't be read, so its tile is flat: " + exception.Message);
            }
        }

        return grid;
    }

    public static string GetTilePath(string headPath, int tileX, int tileZ)
    {
        string x = tileX.ToString("00", CultureInfo.InvariantCulture);
        string z = tileZ.ToString("00", CultureInfo.InvariantCulture);
        return GetTileFolder(headPath) + "/x" + x + "z" + z + TileExtension;
    }

    public static string GetTileFolder(string headPath)
    {
        return Path.ChangeExtension(headPath, ".tiles");
    }

    public static bool TryParseTilePath(string path, out int tileX, out int tileZ)
    {
        tileX = 0;
        tileZ = 0;
        ReadOnlySpan<char> name = Path.GetFileNameWithoutExtension(path.AsSpan());
        if (name.Length != 6 || name[0] != 'x' || name[3] != 'z')
        {
            return false;
        }

        ReadOnlySpan<char> x = name.Slice(1, 2);
        ReadOnlySpan<char> z = name.Slice(4, 2);
        return int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out tileX)
            && int.TryParse(z, NumberStyles.None, CultureInfo.InvariantCulture, out tileZ);
    }

    public static byte[] WriteHead(TerrainHead head, TagRegistry tags)
    {
        MemoryStream file = new MemoryStream();
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        using (Utf8JsonWriter writer = new Utf8JsonWriter(file, options))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", HeadVersion);
            writer.WriteNumber("cell", head.Cell);
            writer.WriteStartArray("tiles");
            writer.WriteNumberValue(head.TilesX);
            writer.WriteNumberValue(head.TilesZ);
            writer.WriteEndArray();
            writer.WriteString("material", head.Material);
            writer.WriteStartArray("layers");
            ReadOnlySpan<TerrainLayer> layers = head.Layers;
            for (int i = 0; i < layers.Length; i++)
            {
                writer.WriteStartObject();
                writer.WriteString("name", layers[i].Name);
                if (!layers[i].Surface.IsNone)
                {
                    writer.WriteString("surface", tags.GetName(layers[i].Surface));
                }

                FieldWriter.Vector(writer, "color"u8, layers[i].Color);
                if (layers[i].Autumn != layers[i].Color)
                {
                    FieldWriter.Vector(writer, "autumn"u8, layers[i].Autumn);
                }

                if (layers[i].Winter != layers[i].Autumn)
                {
                    FieldWriter.Vector(writer, "winter"u8, layers[i].Winter);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return file.ToArray();
    }

    /// <summary>The tile's file; null for a tile that is flat, bare and whole, which has none.</summary>
    public static byte[]? WriteTile(TerrainGrid grid, int tileX, int tileZ)
    {
        int parts = 0;
        int length = 3 * sizeof(int);
        for (int kind = 0; kind < Kinds; kind++)
        {
            TerrainDataType data = (TerrainDataType)kind;
            if (!IsDefault(grid, tileX, tileZ, data))
            {
                parts |= 1 << kind;
                length += TerrainGrid.GetTileBytes(data);
            }
        }

        if (parts == 0)
        {
            return null;
        }

        byte[] file = new byte[length];
        Span<byte> rest = file;
        Span<int> start = MemoryMarshal.Cast<byte, int>(rest);
        start[0] = (int)TileMark;
        start[1] = TileVersion;
        start[2] = parts;
        rest = rest.Slice(3 * sizeof(int));
        for (int kind = 0; kind < Kinds; kind++)
        {
            if ((parts & (1 << kind)) == 0)
            {
                continue;
            }

            TerrainDataType data = (TerrainDataType)kind;
            int side = TerrainGrid.GetSide(data);
            for (int row = 0; row < side; row++)
            {
                Span<byte> from = grid.GetRow(data, tileX, tileZ, row);
                from.CopyTo(rest);
                rest = rest.Slice(from.Length);
            }
        }

        return file;
    }

    private static TerrainHead? LoadHead(ResourceManager resources, string path, TagRegistry tags, List<string> problems)
    {
        if (path.Length == 0 || !resources.Exists(path))
        {
            problems.Add("the ground's file '" + path + "' can't be found.");
            return null;
        }

        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        try
        {
            using Stream file = resources.Open(path);
            using JsonDocument document = JsonDocument.Parse(file, options);
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, problems);
            return ReadHead(in fields, path, tags);
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException || exception is ResourceException)
        {
            problems.Add(path + " can't be read: " + exception.Message);
            return null;
        }
    }

    private static TerrainHead? ReadHead(in FieldReader fields, string path, TagRegistry tags)
    {
        int version = fields.Int("version"u8, HeadVersion);
        if (version != HeadVersion)
        {
            fields.Tell("version"u8, version + " is not one this engine reads, which is " + HeadVersion + ", so there is no ground.");
            return null;
        }

        TerrainHead head = new TerrainHead();
        float cell = fields.Number("cell"u8, head.Cell);
        if (TerrainHead.IsCell(cell))
        {
            head.Cell = cell;
        }
        else
        {
            fields.Tell("cell"u8, "is none of 0.25, 0.5, 1 and 2, so 0.5 is used.");
        }

        Span<float> tiles = stackalloc float[2];
        if (fields.Numbers("tiles"u8, tiles))
        {
            head.TilesX = Math.Clamp((int)tiles[0], 1, TerrainHead.MostTiles);
            head.TilesZ = Math.Clamp((int)tiles[1], 1, TerrainHead.MostTiles);
            if (head.TilesX != tiles[0] || head.TilesZ != tiles[1])
            {
                fields.Tell("tiles"u8, "are not two whole numbers from 1 to 32, so " + head.TilesX + " by " + head.TilesZ + " are used.");
            }
        }

        head.Material = fields.Text("material"u8, TerrainHead.DefaultMaterial);
        JsonElement list;
        if (fields.TryGetList("layers"u8, out list))
        {
            List<TerrainLayer> layers = new List<TerrainLayer>();
            foreach (JsonElement item in list.EnumerateArray())
            {
                if (layers.Count == TerrainHead.MostLayers)
                {
                    fields.Tell("layers"u8, "are more than 16, so the rest are left out.");
                    break;
                }

                string where = path + ": layer " + layers.Count;
                FieldReader layer = fields.Over(item, where);
                layers.Add(ReadLayer(in layer, layers, tags));
            }

            if (layers.Count > 0)
            {
                Span<TerrainLayer> read = CollectionsMarshal.AsSpan(layers);
                head.SetLayers(read);
            }
        }

        fields.TellUnread();
        return head;
    }

    private static Vector3 ReadColor(in FieldReader fields, ReadOnlySpan<byte> name, Vector3 otherwise)
    {
        Vector3 color = fields.Vector(name, otherwise);
        Vector3 held = Vector3.Clamp(color, Vector3.Zero, Vector3.One);
        if (held != color)
        {
            fields.Tell(name, "is outside 0 to 1, so it is held inside.");
        }

        return held;
    }

    // A layer's number is its place, so one without a name keeps its place.
    private static TerrainLayer ReadLayer(in FieldReader fields, List<TerrainLayer> before, TagRegistry tags)
    {
        TerrainLayer layer = new TerrainLayer();
        layer.Name = fields.Text("name"u8, string.Empty);
        layer.Surface = fields.KnownTag("surface"u8, tags);
        layer.Color = ReadColor(in fields, "color"u8, new Vector3(0.3f));
        layer.Autumn = ReadColor(in fields, "autumn"u8, layer.Color);
        layer.Winter = ReadColor(in fields, "winter"u8, layer.Autumn);
        if (layer.Name.Length == 0)
        {
            layer.Name = "Layer " + before.Count;
            fields.Tell("name"u8, "is left out, so it is called " + layer.Name + ".");
        }

        for (int i = 0; i < before.Count; i++)
        {
            if (before[i].Name == layer.Name)
            {
                fields.Tell("name"u8, "'" + layer.Name + "' is layer " + i + "'s too, which is the one found by it.");
                break;
            }
        }

        return layer;
    }

    private static void ReadTile(ReadOnlySpan<byte> file, string path, TerrainGrid grid, int tileX, int tileZ, bool[] read, List<string> problems)
    {
        BuiltReader reader = new BuiltReader(file);
        reader.ReadHeader(TileMark, TileVersion, "ground's tile");
        int parts = reader.ReadInt();
        int start = reader.Position;
        for (int kind = 0; kind < Kinds; kind++)
        {
            if ((parts & (1 << kind)) != 0)
            {
                TerrainDataType data = (TerrainDataType)kind;
                ReadOnlySpan<byte> part = reader.ReadBytes(TerrainGrid.GetTileBytes(data));
                CheckPart(data, part);
            }
        }

        if (parts >> Kinds != 0 || reader.Position != file.Length)
        {
            throw new InvalidDataException("The file is damaged: it holds more than a tile does.");
        }

        // Laid down only now that all of it is known to be whole.
        ReadOnlySpan<byte> rest = file.Slice(start);
        for (int kind = 0; kind < Kinds; kind++)
        {
            if ((parts & (1 << kind)) == 0)
            {
                continue;
            }

            TerrainDataType data = (TerrainDataType)kind;
            if (data == TerrainDataType.Heights)
            {
                TellSeams(MemoryMarshal.Cast<byte, float>(rest), path, grid, tileX, tileZ, read, problems);
            }

            int side = TerrainGrid.GetSide(data);
            for (int row = 0; row < side; row++)
            {
                Span<byte> into = grid.GetRow(data, tileX, tileZ, row);
                rest.Slice(0, into.Length).CopyTo(into);
                rest = rest.Slice(into.Length);
            }
        }
    }

    private static void CheckPart(TerrainDataType data, ReadOnlySpan<byte> part)
    {
        if (data == TerrainDataType.Heights)
        {
            ReadOnlySpan<float> heights = MemoryMarshal.Cast<byte, float>(part);
            for (int i = 0; i < heights.Length; i++)
            {
                if (!(heights[i] >= TerrainGrid.LowestHeight && heights[i] <= TerrainGrid.HighestHeight))
                {
                    throw new InvalidDataException("The file is damaged: one of its heights is not from -2000 to 8000 metres.");
                }
            }
        }
        else if (data == TerrainDataType.Control)
        {
            ReadOnlySpan<uint> control = MemoryMarshal.Cast<byte, uint>(part);
            for (int i = 0; i < control.Length; i++)
            {
                if ((control[i] & 255) >= TerrainHead.MostLayers || ((control[i] >> 8) & 255) >= TerrainHead.MostLayers)
                {
                    throw new InvalidDataException("The file is damaged: it is painted with a layer past the sixteenth.");
                }
            }
        }
    }

    // The files come sorted, so of the tiles sharing an edge those to the west and the north were read before.
    private static void TellSeams(ReadOnlySpan<float> heights, string path, TerrainGrid grid, int tileX, int tileZ, bool[] read, List<string> problems)
    {
        int tile = (tileZ * grid.TilesX) + tileX;
        int first = (((tileZ * grid.SamplesX) + tileX) * TerrainGrid.TileCells);
        float west = 0;
        float north = 0;
        for (int i = 0; i < TerrainGrid.TileSamples; i++)
        {
            west = MathF.Max(west, MathF.Abs(heights[i * TerrainGrid.TileSamples] - grid.BaseHeights[first + (i * grid.SamplesX)]));
            north = MathF.Max(north, MathF.Abs(heights[i] - grid.BaseHeights[first + i]));
        }

        if (tileX > 0 && read[tile - 1] && west > SeamTolerance)
        {
            problems.Add(path + " differs from the tile west of it along the edge they share, by up to " + west.ToString("0.###", CultureInfo.InvariantCulture) + " m; its own is taken.");
        }

        if (tileZ > 0 && read[tile - grid.TilesX] && north > SeamTolerance)
        {
            problems.Add(path + " differs from the tile north of it along the edge they share, by up to " + north.ToString("0.###", CultureInfo.InvariantCulture) + " m; its own is taken.");
        }
    }

    private static bool IsDefault(TerrainGrid grid, int tileX, int tileZ, TerrainDataType data)
    {
        int side = TerrainGrid.GetSide(data);
        for (int row = 0; row < side; row++)
        {
            Span<byte> bytes = grid.GetRow(data, tileX, tileZ, row);
            if (data == TerrainDataType.Tone)
            {
                Span<uint> tones = MemoryMarshal.Cast<byte, uint>(bytes);
                if (tones.ContainsAnyExcept(TerrainGrid.NoTone))
                {
                    return false;
                }
            }
            else if (bytes.ContainsAnyExcept((byte)0))
            {
                return false;
            }
        }

        return true;
    }
}
