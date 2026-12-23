using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>A read-only field over one key of a JSON object held in memory.</summary>
internal static class ReadOnlyFieldViewModelTestsBuilder
{
    public static ReadOnlyFieldViewModel Build(string json, string key)
    {
        HeldRoot root = new HeldRoot(JsonNode.Parse(json));
        JsonFieldValue value = new JsonFieldValue(root, "solid", new string[] { key }, null);
        ReadOnlyFieldViewModel field = new ReadOnlyFieldViewModel(value);
        field.Refresh();
        return field;
    }

    private sealed class HeldRoot : IJsonRoot
    {
        private JsonNode? _held;

        public HeldRoot(JsonNode? held)
        {
            _held = held;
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
            words = System.Array.Empty<string>();
            return false;
        }

        public bool TryGetFiles(string key, out string[] extensions)
        {
            extensions = System.Array.Empty<string>();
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
            return false;
        }
    }
}
