using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;


namespace Straylight.Editor.Core.Inspector;

/// <summary>Picks the field for a value from its type and the attributes that refine it.</summary>
public static class FieldFactory
{
    /// <summary>The field for the value; with <paramref name="files"/>, a field naming a content file picks from those it may name.</summary>
    public static FieldViewModel Create(IEditableValue property, FindContentFiles? files = null)
    {
        FieldViewModel field = CreateEmpty(property, files);
        field.Refresh();
        return field;
    }

    private static FieldViewModel CreateEmpty(IEditableValue property, FindContentFiles? files)
    {
        Type type = property.Type;
        JsonFieldValue? json = property as JsonFieldValue;
        if (json is not null)
        {
            FieldViewModel? shaped = CreateFromJson(json, files);
            if (shaped is not null)
            {
                return shaped;
            }
        }

        if (type == typeof(Vector2))
        {
            return new PairFieldViewModel(property);
        }

        if (type == typeof(Vector3))
        {
            ColorAttribute? color = property.GetAttribute<ColorAttribute>();
            if (color is not null)
            {
                return new ColorFieldViewModel(property);
            }

            return new VectorFieldViewModel(property);
        }

        if (type == typeof(Quaternion))
        {
            return new RotationFieldViewModel(property);
        }

        if (type == typeof(bool))
        {
            return new BoolFieldViewModel(property);
        }

        if (type == typeof(string))
        {
            Func<IReadOnlyList<string>>? find = GetFinder(property, files);
            if (find is not null)
            {
                return new AssetFieldViewModel(property, find);
            }

            return new TextFieldViewModel(property);
        }

        if (type == typeof(string[]))
        {
            Func<IReadOnlyList<string>>? find = GetFinder(property, files);
            return new ListFieldViewModel(property, find);
        }

        if (type == typeof(float) || type == typeof(double) || type == typeof(int))
        {
            RangeAttribute? range = property.GetAttribute<RangeAttribute>();
            EditRangeAttribute? edit = property.GetAttribute<EditRangeAttribute>();
            bool bounded = range is not null || (edit is not null && !double.IsInfinity(edit.Minimum) && !double.IsInfinity(edit.Maximum));
            if (bounded)
            {
                return new RangedNumberFieldViewModel(property);
            }

            return new NumberFieldViewModel(property);
        }

        if (type.IsEnum)
        {
            return new EnumFieldViewModel(property);
        }

        if (type == typeof(LocalizedText))
        {
            return new TextFieldViewModel(new LocalizedValue(property));
        }

        if (property.Options is { } options)
        {
            FieldViewModel? ruled = RuleValueRoot.CreateField(property, options, files);
            if (ruled is not null)
            {
                return ruled;
            }

            JsonTypeInfo typeInfo = options.GetTypeInfo(type);
            INamedValues? names = typeInfo.Converter as INamedValues;
            if (names is not null)
            {
                NamedValue named = new NamedValue(property, typeInfo, names);
                return new AssetFieldViewModel(named, named.Find);
            }

            if (typeInfo.Kind == JsonTypeInfoKind.Enumerable && typeInfo.ElementType is not null)
            {
                return new CollectionFieldViewModel(property, files);
            }

            if (typeInfo.Kind == JsonTypeInfoKind.Object)
            {
                return new ObjectFieldViewModel(property, files);
            }
        }

        return new ReadOnlyFieldViewModel(property);
    }

    /// <summary>The fields a JSON value takes that its type alone doesn't say: tags, colours, content files and nested objects.</summary>
    private static FieldViewModel? CreateFromJson(JsonFieldValue json, FindContentFiles? files)
    {
        Type type = json.Type;
        if (type == typeof(string[]) && string.Equals(json.Key, "tags", StringComparison.Ordinal))
        {
            return new TagsFieldViewModel(json);
        }

        if (type == typeof(Vector3) && json.Key.Contains("olor", StringComparison.Ordinal))
        {
            return new ColorFieldViewModel(json);
        }

        if (type == typeof(JsonObject))
        {
            return new ObjectFieldViewModel(json, files);
        }

        string[] words;
        if (json.TryGetChoices(out words))
        {
            return new ChoiceFieldViewModel(json, words);
        }

        EditorScene? scene = json.Scene;
        if (scene is not null && json.NamesEntity())
        {
            return new EntityFieldViewModel(json, scene);
        }

        RuleTypes? rules = json.Rules;
        if (rules is not null && json.NamesTag())
        {
            TagFinder tags = new TagFinder(rules.Tags);
            return new AssetFieldViewModel(json, tags.Find, true);
        }

        if (type == typeof(JsonArray))
        {
            return new JsonListFieldViewModel(json, files);
        }

        string[] named;
        if (files is not null && json.TryGetFiles(out named))
        {
            return new AssetFieldViewModel(json, new ContentFinder(files, named).Find);
        }

        if (type == typeof(string) && files is not null)
        {
            string? text = json.Get() as string;
            string extension = Path.GetExtension(text ?? "");
            if (extension.Length > 1 && text!.Contains('/'))
            {
                string[] extensions = new string[] { extension };
                return new AssetFieldViewModel(json, new ContentFinder(files, extensions).Find);
            }
        }

        return null;
    }

    /// <summary>Lists the content files of the extensions.</summary>
    private sealed class ContentFinder
    {
        private readonly FindContentFiles _files;
        private readonly string[] _extensions;

        public ContentFinder(FindContentFiles files, string[] extensions)
        {
            _files = files;
            _extensions = extensions;
        }

        public IReadOnlyList<string> Find()
        {
            return _files(_extensions);
        }
    }

    /// <summary>Lists the game's tags by name.</summary>
    private sealed class TagFinder
    {
        private readonly TagJsonConverter _tags;

        public TagFinder(TagRegistry tags)
        {
            _tags = new TagJsonConverter(tags);
        }

        public IReadOnlyList<string> Find()
        {
            List<string> names = new List<string>();
            _tags.AddNames(names);
            return names;
        }
    }

    /// <summary>Lists the content files a value may name, when it names one and there are files to list.</summary>
    private static Func<IReadOnlyList<string>>? GetFinder(IEditableValue property, FindContentFiles? files)
    {
        ContentFileAttribute? file = property.GetAttribute<ContentFileAttribute>();
        EditFileAttribute? edit = property.GetAttribute<EditFileAttribute>();
        if (edit is not null && files is not null)
        {
            return new ContentFinder(files, edit.Extensions).Find;
        }

        if (file is null || files is null)
        {
            return null;
        }

        return () => files(file.Extensions, file.DataType, file.Kind);
    }
}
