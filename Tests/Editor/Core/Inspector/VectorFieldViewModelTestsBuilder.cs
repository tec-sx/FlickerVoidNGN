using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

internal sealed class VectorFieldViewModelTestsBuilder
{
    public VectorFieldViewModel Build(Vector3 scale)
    {
        JsonArray array = new JsonArray((double)scale.X, (double)scale.Y, (double)scale.Z);
        JsonObject transform = new JsonObject { ["scale"] = array };
        IJsonRoot root = Substitute.For<IJsonRoot>();
        root.Read().Returns(transform);
        JsonFieldValue value = new JsonFieldValue(root, "transform", new string[] { "scale" }, null);
        return (VectorFieldViewModel)FieldFactory.Create(value);
    }
}
