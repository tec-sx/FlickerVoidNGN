using FlickerVoid.Engine.Animation.Clips;

namespace FlickerVoid.Engine.Animation.Animators;

/// <summary>A take bound to the body that plays it, and whether its skins need scales.</summary>
internal sealed record PlayedTake(ClipBinding Binding, bool Scaled);
