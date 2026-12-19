using System;
using System.Collections.Generic;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>How a working copy's points, edges and faces meet, as the mesh tools ask it: the Framework's <see cref="SolidTopology"/>, each answer a new list.</summary>
public sealed class MeshTopology
{
    private readonly SolidTopology _topology;
    private readonly SolidEdge[] _edges;

    public MeshTopology(SolidMesh solid)
    {
        _topology = new SolidTopology(solid.Solid);
        _edges = _topology.Edges.ToArray();
    }

    public IReadOnlyList<SolidEdge> Edges
    {
        get { return _edges; }
    }

    public bool Has(SolidEdge edge)
    {
        return _topology.Has(edge);
    }

    /// <summary>The face that runs along the edge from its smaller point to its larger.</summary>
    public int GetAlong(SolidEdge edge)
    {
        return _topology.GetAlong(edge);
    }

    /// <summary>The face that runs back along the edge.</summary>
    public int GetBack(SolidEdge edge)
    {
        return _topology.GetBack(edge);
    }

    public List<SolidEdge> GetFaceEdges(int face)
    {
        List<SolidEdge> edges = new List<SolidEdge>();
        _topology.GetFaceEdges(face, edges);
        return edges;
    }

    public List<SolidEdge> GetPointEdges(int point)
    {
        List<SolidEdge> edges = new List<SolidEdge>();
        _topology.GetPointEdges(point, edges);
        return edges;
    }

    public List<SolidEdge> GetEdgeLoop(SolidEdge edge)
    {
        List<SolidEdge> edges = new List<SolidEdge>();
        _topology.GetEdgeLoop(edge, edges);
        return edges;
    }

    public List<SolidEdge> GetEdgeRing(SolidEdge edge)
    {
        List<SolidEdge> edges = new List<SolidEdge>();
        _topology.GetEdgeRing(edge, edges);
        return edges;
    }

    public List<int> GetFaceLoop(SolidEdge edge)
    {
        List<int> faces = new List<int>();
        _topology.GetFaceLoop(edge, faces);
        return faces;
    }
}
