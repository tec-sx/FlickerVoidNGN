using System;
using System.Collections.Generic;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>How a working copy's points, edges and faces meet, as the mesh tools ask it: the Framework's <see cref="SolidTopology"/>, each answer a new list.</summary>
public sealed class MeshTopology
{
    private readonly SolidTopology _topology;
    private readonly SolidEdge[] _edges;
    private readonly bool[] _rimOrLoose;

    public MeshTopology(SolidMesh solid)
    {
        _topology = new SolidTopology(solid.Solid);
        _edges = _topology.Edges.ToArray();
        _rimOrLoose = new bool[solid.Points.Count];
        for (int point = 0; point < _rimOrLoose.Length; point++)
        {
            _rimOrLoose[point] = true;
        }

        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                _rimOrLoose[corners[corner]] = false;
            }
        }

        for (int index = 0; index < _edges.Length; index++)
        {
            SolidEdge edge = _edges[index];
            if (_topology.IsBoundary(edge))
            {
                _rimOrLoose[edge.A] = true;
                _rimOrLoose[edge.B] = true;
            }
        }
    }

    public IReadOnlyList<SolidEdge> Edges
    {
        get { return _edges; }
    }

    public bool Has(SolidEdge edge)
    {
        return _topology.Has(edge);
    }

    /// <summary>Whether the edge has a face on one side only, at the rim of a hole.</summary>
    public bool IsBoundary(SolidEdge edge)
    {
        return _topology.IsBoundary(edge);
    }

    /// <summary>Whether the point is on the rim of a hole or on no face at all, so it is shown from every side.</summary>
    public bool IsRimOrLoose(int point)
    {
        return _rimOrLoose[point];
    }

    /// <summary>Whether the edge is shown: one of its faces is in <paramref name="facing"/>, or it is the rim of a hole, which is shown from every side.</summary>
    public bool IsSeen(SolidEdge edge, bool[] facing)
    {
        int along = _topology.GetAlong(edge);
        int back = _topology.GetBack(edge);
        if (along < 0 || back < 0)
        {
            return true;
        }

        return facing[along] || facing[back];
    }

    /// <summary>The face that runs along the edge from its smaller point to its larger, or -1 at a hole.</summary>
    public int GetAlong(SolidEdge edge)
    {
        return _topology.GetAlong(edge);
    }

    /// <summary>The face that runs back along the edge, or -1 at a hole.</summary>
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
