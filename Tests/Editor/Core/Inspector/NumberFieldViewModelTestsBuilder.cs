using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>The field the inspector makes for one number of a fog row held in memory, whose kind keeps density at 0 or more and edge softness within 0 to 1.</summary>
internal sealed class NumberFieldViewModelTestsBuilder
{
    private readonly RangedRoot _root = new RangedRoot("{ \"density\": 0.5, \"edgeSoftness\": 0.3, \"color\": 2 }");

    public FieldViewModel Build(string key)
    {
        JsonFieldValue value = new JsonFieldValue(_root, "fog", new string[] { key }, null);
        FieldViewModel field = FieldFactory.Create(value);
        field.Refresh();
        return field;
    }

    public double Held(string key)
    {
        return _root.Read()![key]!.GetValue<double>();
    }

    private sealed class RangedRoot : IJsonRoot
    {
        private JsonNode? _held;

        public RangedRoot(string json)
        {
            _held = JsonNode.Parse(json);
        }

        public JsonNode? Read()
        {
            return _held;
        }

        public void Write(JsonNode? value)
        {
            _held = value;
        }

        public bool TryGetChoices(string key, out string[] words)
        {
            words = Array.Empty<string>();
            return false;
        }

        public bool TryGetFiles(string key, out string[] extensions)
        {
            extensions = Array.Empty<string>();
            return false;
        }

        public bool NamesTag(string key)
        {
            return false;
        }

        public Straylight.Framework.Rules.RuleTypes? Rules
        {
            get { return null; }
        }

        public bool NamesEntity(string? rule, string key)
        {
            return false;
        }

        public Straylight.Editor.Core.Scenes.EditorScene? Scene
        {
            get { return null; }
        }

        public bool TryGetRange(string key, out double minimum, out double maximum)
        {
            minimum = double.NegativeInfinity;
            maximum = double.PositiveInfinity;
            if (key == "density")
            {
                minimum = 0;
                return true;
            }

            if (key == "edgeSoftness")
            {
                minimum = 0;
                maximum = 1;
                return true;
            }

            return false;
        }
    }
}
