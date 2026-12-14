using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlickerVoid.EditorLegacy.Core.Tests.Projects;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Spin))]
internal sealed partial class SpinJsonContext : JsonSerializerContext;
