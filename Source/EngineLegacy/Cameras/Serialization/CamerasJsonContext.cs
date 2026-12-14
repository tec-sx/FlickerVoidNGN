using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Cameras.Directing;
using FlickerVoid.EngineLegacy.Cameras.Layers;
using FlickerVoid.EngineLegacy.Cameras.Scripting;
using FlickerVoid.EngineLegacy.Cameras.Shots;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Cameras.Serialization;

/// <summary>Source-generated JSON for the camera components scenes hold and the camera rigs data assets hold.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UseStringEnumConverter = true,
    Converters = [typeof(Vector3JsonConverter), typeof(QuaternionJsonConverter), typeof(TagJsonConverter)])]
[JsonSerializable(typeof(Shot))]
[JsonSerializable(typeof(CameraTarget))]
[JsonSerializable(typeof(CameraRig))]
[JsonSerializable(typeof(FollowLayer))]
[JsonSerializable(typeof(LookLayer))]
[JsonSerializable(typeof(ShakeLayer))]
[JsonSerializable(typeof(ZoomPunchLayer))]
[JsonSerializable(typeof(TriggerArea))]
[JsonSerializable(typeof(TriggerActivator))]
[JsonSerializable(typeof(CameraCue))]
[JsonSerializable(typeof(SavedCue))]
[JsonSerializable(typeof(SavedCameras))]
[JsonSerializable(typeof(CutToShotEffect))]
[JsonSerializable(typeof(PlayShotEffect))]
[JsonSerializable(typeof(ShakeCameraEffect))]
[JsonSerializable(typeof(SwitchShotNode))]
[JsonSerializable(typeof(PlayShotNode))]
[JsonSerializable(typeof(WaitForShotMarkerNode))]
[JsonSerializable(typeof(FadeNode))]
[JsonSerializable(typeof(ShakeCameraNode))]
public sealed partial class CamerasJsonContext : JsonSerializerContext;
