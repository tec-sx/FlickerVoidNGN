using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Maps.Definitions;
using FlickerVoid.EngineLegacy.Maps.Markers;
using FlickerVoid.EngineLegacy.Maps.Navigation;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Maps.Serialization;

/// <summary>Source-generated JSON for map and marker definitions, their fragments, the components scenes hold and what saves keep.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true,
    Converters = [typeof(TagJsonConverter), typeof(Vector2JsonConverter), typeof(Vector3JsonConverter)])]
[JsonSerializable(typeof(MapDefinition))]
[JsonSerializable(typeof(MarkerDefinition))]
[JsonSerializable(typeof(SavedMarker))]
[JsonSerializable(typeof(SavedNavigation))]
[JsonSerializable(typeof(MinimapFragment))]
[JsonSerializable(typeof(CompassFragment))]
[JsonSerializable(typeof(WorldMapFragment))]
[JsonSerializable(typeof(DiscoveryFragment))]
[JsonSerializable(typeof(MapMarker))]
[JsonSerializable(typeof(Navigator))]
public sealed partial class MapsJsonContext : JsonSerializerContext;
