using System.Numerics;

using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Rendering.Outlines;

namespace FlickerVoid.Engine.Rendering.Extraction;

/// <summary>
/// A mesh to draw with its parts' materials; <paramref name="Id"/> stays the same across frames, so a skinned mesh's pose is found
/// in the frame's <see cref="SkinPalette"/> by it and its posed buffers are reused. A <paramref name="Level"/> of 0 or more draws
/// that level of detail whatever its size, and a <paramref name="Method"/> skins it so in place of its parts' own (a <see cref="MeshPreview"/>).
/// </summary>
public readonly record struct RenderMesh(int Id, Matrix4x4 World, string Mesh, string[]? Materials = null, Outline? Outline = null, MeshFlags Flags = MeshFlags.None, int Level = -1, SkinMethod? Method = null);
