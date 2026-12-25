using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// What the kinds of shapes drawn over the ground share: their rows, and laying each over the ground where its entity stands, anew when
/// it moves and not while it is inactive.
/// </summary>
internal abstract class TerrainShapeKind : ComponentKind
{
    protected const float MostBank = 100;

    protected readonly TerrainModifiers Modifiers;
    protected readonly ComponentTable<TerrainShape> Shapes = new ComponentTable<TerrainShape>();

    // By the modes' numbers.
    private static readonly string[] Modes = new string[] { "lower", "raise", "set" };

    private readonly Game _game;
    private readonly TerrainTable _table;

    protected TerrainShapeKind(string name, Game game, TerrainTable table, TerrainModifiers modifiers)
        : base(name, 4)
    {
        BelongsToWorld = true;
        SetRange("bank", 0, MostBank);
        SetChoices("mode", new string[] { "set", "lower", "raise" });
        _game = game;
        _table = table;
        Modifiers = modifiers;
    }

    public override bool Has(Entity entity)
    {
        return Shapes.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        if (Shapes.Remove(entity))
        {
            Modifiers.Remove(entity);
        }
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (Shapes.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    /// <summary>Lays each shape whose entity moved, came or went since the last call; a call in which none did changes nothing.</summary>
    public void Follow()
    {
        Span<TerrainShape> shapes = Shapes.Rows;
        ReadOnlySpan<Entity> entities = Shapes.Entities;
        for (int row = 0; row < shapes.Length; row++)
        {
            Entity entity = entities[row];
            Matrix4x4 place = default;
            if (_game.Entities.IsActive(entity))
            {
                place = _game.Transforms.GetWorld(entity);
            }

            ref TerrainShape shape = ref shapes[row];
            if (place == shape.Place)
            {
                continue;
            }

            shape.Place = place;
            if (place == default)
            {
                Modifiers.Remove(entity);
                continue;
            }

            Lay(entity, in shape);
        }
    }

    protected abstract void Lay(Entity entity, in TerrainShape shape);

    /// <summary>The bank, mode and layer both kinds have; a layer the ground lacks is told.</summary>
    protected void ReadCommon(FieldReader fields, ref TerrainShape shape)
    {
        shape.Bank = fields.Number("bank"u8, 2);
        shape.Mode = (TerrainModifierModeType)fields.Word("mode"u8, Modes, (int)TerrainModifierModeType.Set);
        shape.Layer = fields.Text("layer"u8, string.Empty);
        if (shape.Layer.Length > 0 && _table.HasGround && _table.LayerNames.IndexOf(shape.Layer) < 0)
        {
            fields.Tell("layer"u8, "names '" + shape.Layer + "', which the ground has no layer of, so nothing is painted.");
        }
    }

    protected static void WriteCommon(Utf8JsonWriter writer, in TerrainShape shape)
    {
        writer.WriteNumber("bank", shape.Bank);
        writer.WriteString("mode", Modes[(int)shape.Mode]);
        writer.WriteString("layer", shape.Layer);
    }
}
