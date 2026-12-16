using System.Numerics;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Overlays;

/// <summary>An icon the viewport shows for an entity: where, which and in what colour.</summary>
public readonly record struct IconInstance(Entity Entity, Vector3 Position, EditorIcon Icon, Vector4 Color);
