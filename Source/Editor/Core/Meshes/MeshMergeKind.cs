namespace Straylight.Editor.Core.Meshes;

/// <summary>The merges of Blender's Merge menu (M) that act at once; By Distance waits with its distance as a pending tool.</summary>
public enum MeshMergeKind
{
    AtCenter,
    Collapse,
    AtFirst,
    AtLast,
}
