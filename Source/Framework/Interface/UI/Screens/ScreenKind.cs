using System;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.UI.Screens;

/// <summary>
/// Screens in scene files: <c>"screen": { "view": "Signs/Open.slview", "size": [2, 1], "density": 200, "material": "Materials/Sign.slmat",
/// "laid": 0.3, "pointer": true }</c>, everything but the view and the size left out at will.
/// </summary>
internal sealed class ScreenKind : ComponentKind
{
    public const string Key = "screen";

    private const double LeastSize = 0.01;
    private const double MostLaid = 10;

    private readonly WorldScreens _screens;
    private readonly float[] _size = new float[2];

    public ScreenKind(WorldScreens screens)
        : base(Key, 95)
    {
        Exclude("meshLook");
        Exclude("solid");
        Exclude("decal");
        SetFiles("view", new string[] { ".slview" });
        SetFiles("material", new string[] { ".slmat" });
        SetRange("size", LeastSize, WorldScreens.MostPixels);
        SetRange("density", 1, WorldScreens.MostPixels);
        SetRange("laid", 0, MostLaid);
        SetDefaults("{ \"view\": \"\", \"size\": [2, 1], \"density\": 200, \"material\": \"\", \"laid\": 0, \"pointer\": false }");
        SetStart("{ \"view\": \"\", \"size\": [2, 1] }");
        _screens = screens;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            ScreenDescription description = new ScreenDescription(fields.Text("view"u8, string.Empty), default);
            if (fields.Numbers("size"u8, _size))
            {
                description.Size.X = _size[0];
                description.Size.Y = _size[1];
            }

            description.Density = fields.Number("density"u8, ScreenDescription.UsualDensity);
            description.Material = fields.Text("material"u8, string.Empty);
            description.Laid = fields.Number("laid"u8, 0);
            description.TakesPointer = fields.Switch("pointer"u8, false);
            try
            {
                _screens.Add(entities[i], in description);
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
            catch (ResourceException exception)
            {
                context.Problem(i, exception.Message);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ScreenDescription description = _screens.Get(entity)!.Description;
        writer.WriteStartObject();
        writer.WriteString("view", description.View);
        writer.WriteStartArray("size");
        writer.WriteNumberValue(description.Size.X);
        writer.WriteNumberValue(description.Size.Y);
        writer.WriteEndArray();
        FieldWriter.Unless(writer, "density", description.Density, ScreenDescription.UsualDensity);
        if (description.Material.Length > 0)
        {
            writer.WriteString("material", description.Material);
        }

        FieldWriter.Unless(writer, "laid", description.Laid, 0);
        if (description.TakesPointer)
        {
            writer.WriteBoolean("pointer", true);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _screens.Get(entity) != null;
    }

    public override void Remove(Entity entity)
    {
        _screens.Remove(entity);
    }

    // The UI Manager forgets destroyed entities itself.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }
}
