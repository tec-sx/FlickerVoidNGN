using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>The optional camera module's nested transition fields, including a game-defined extra.</summary>
internal sealed class StartCameraViewModelTestsBuilder
{
    public StartCameraViewModel Build()
    {
        JsonNode? row = JsonNode.Parse("""{ "transition": { "type": "cut", "seconds": 1.25, "inSeconds": 2, "extra": true } }""");
        IJsonRoot root = Substitute.For<IJsonRoot>();
        root.Read().Returns(row);
        JsonFieldValue transition = new JsonFieldValue(root, "startCamera", new string[] { "transition" }, null);
        Dictionary<string, FieldViewModel> fields = new Dictionary<string, FieldViewModel>();
        foreach (JsonFieldValue child in transition.GetChildren())
        {
            FieldViewModel field;
            if (child.Key == "type")
            {
                string[] choices = new string[] { "cut", "blend", "fade", "dissolve" };
                field = new ChoiceFieldViewModel(child, choices);
                field.Refresh();
            }
            else
            {
                field = FieldFactory.Create(child);
            }

            fields.Add("transition." + child.Key, field);
        }

        return StartCameraViewModel.Create(fields)!;
    }
}
