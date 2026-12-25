using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect;

/// <content>
/// A building changed is made again a piece at a time, a storey or a roof: one all of whose parts would be made from the same as before
/// keeps them, its doors and its ways for sound. What a piece is made from is written down as bytes and held against the last.
/// </content>
public sealed partial class BuildingTable
{
    private readonly ArrayBufferWriter<byte> _source = new ArrayBufferWriter<byte>();
    private readonly Utf8JsonWriter _sourceWriter;

    /// <summary>Grows by one for each storey and each roof made, so who measures knows what a change took.</summary>
    public long PiecesMade { get; private set; }

    // The piece whose parts are being made; null while the rooms and the lifts are, which are always looked through.
    private MadePiece? _making;

    // All a storey's parts are made from: its plan, what is cut out of its slabs, how far its stairs climb and the fittings in its openings.
    private void WriteStoreySource(Building record, int s, int fitting)
    {
        BuildingPlan plan = record.Plan;
        PlanStorey storey = plan.Storeys[s];
        float climb = 0;
        if (s + 1 < plan.Storeys.Count)
        {
            climb = plan.Storeys[s + 1].Level - storey.Level;
        }

        BeginSource(plan);
        PlanJson.WriteStorey(_sourceWriter, storey, -1);
        _sourceWriter.WriteNumberValue(climb);
        _sourceWriter.WriteBooleanValue(s == 0);
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            Entity stands = Entity.None;
            if (fitting + i < record.Fittings.Count)
            {
                stands = record.Fittings[fitting + i];
            }

            FittingDescription? fits = FindFits(stands);
            if (fits is null)
            {
                continue;
            }

            _sourceWriter.WriteStartObject();
            _sourceWriter.WriteNumber("entity", stands.Value);
            _sourceWriter.WriteBoolean("resize", fits.Resize);
            PlanJson.WriteLook(_sourceWriter, fits.Opening);
            _sourceWriter.WriteEndObject();
        }

        EndSource();
        StoreyWork work = _work[s];
        WriteOutlines(work.FloorCuts);
        WriteOutlines(work.CeilingCuts);
        WriteOutlines(work.RailedCuts);
        ReadOnlySpan<Vector2> gaps = CollectionsMarshal.AsSpan(work.Gaps);
        ReadOnlySpan<Vector2> holes = CollectionsMarshal.AsSpan(work.Holes);
        WritePoints(gaps);
        WritePoints(holes);
    }

    // All a roof is made from: itself, the storey it stands on, what it covers and what stands on that storey.
    private void WriteRoofSource(BuildingPlan plan, PlanStorey storey, PlanRoof roof, List<Vector2[]> above)
    {
        BeginSource(plan);
        PlanJson.WriteStorey(_sourceWriter, storey, -1);
        PlanPieceJson.WriteRoof(_sourceWriter, roof);
        EndSource();
        WriteOutlines(_covered);
        WriteOutlines(above);
    }

    private void BeginSource(BuildingPlan plan)
    {
        _source.ResetWrittenCount();
        _sourceWriter.Reset();
        _sourceWriter.WriteStartArray();
        _sourceWriter.WriteNumberValue(plan.Wall);
        _sourceWriter.WriteNumberValue(plan.Floor);
        _sourceWriter.WriteStringValue(plan.Material);
        _sourceWriter.WriteStringValue(plan.InsideMaterial);
        _sourceWriter.WriteStringValue(plan.FloorMaterial);
        _sourceWriter.WriteStringValue(plan.TrimMaterial);
    }

    private void EndSource()
    {
        _sourceWriter.WriteEndArray();
        _sourceWriter.Flush();
    }

    private void WriteOutlines(List<Vector2[]> outlines)
    {
        WriteCount(outlines.Count);
        for (int i = 0; i < outlines.Count; i++)
        {
            WritePoints(outlines[i]);
        }
    }

    private void WritePoints(ReadOnlySpan<Vector2> points)
    {
        WriteCount(points.Length);
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(points);
        _source.Write(bytes);
    }

    private void WriteCount(int count)
    {
        ReadOnlySpan<int> counts = new ReadOnlySpan<int>(in count);
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(counts);
        _source.Write(bytes);
    }

    private static MadePiece TakePiece(List<MadePiece> pieces, int id)
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i].Id == id)
            {
                return pieces[i];
            }
        }

        MadePiece made = new MadePiece();
        made.Id = id;
        pieces.Add(made);
        return made;
    }

    // Keeps the piece with its parts when it was made from the source written last, and tells again what was told of it then; else forgets
    // its doors and ways for sound, and it is to be made.
    private bool TryKeep(Building record, MadePiece piece, List<string> problems)
    {
        piece.Kept = true;
        ReadOnlySpan<byte> source = _source.WrittenSpan;
        if (!source.SequenceEqual(piece.Source))
        {
            piece.Source = source.ToArray();
            piece.Problems.Clear();
            Forget(record, piece);
            PiecesMade++;
            return false;
        }

        for (int i = 0; i < record.Made.Count; i++)
        {
            if (record.Made[i].Piece == piece)
            {
                record.Made[i].Kept = true;
            }
        }

        problems.AddRange(piece.Problems);
        return true;
    }

    private static void Forget(Building record, MadePiece piece)
    {
        for (int i = record.Doors.Count - 1; i >= 0; i--)
        {
            if (record.Doors[i].Piece == piece)
            {
                record.Doors.RemoveAt(i);
            }
        }

        for (int i = record.Portals.Count - 1; i >= 0; i--)
        {
            if (record.Portals[i].Piece == piece)
            {
                record.Portals.RemoveAt(i);
            }
        }
    }

    // Pieces the plan no longer has go; their parts are kept by none.
    private static void ForgetGone(Building record, List<MadePiece> pieces)
    {
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            if (!pieces[i].Kept)
            {
                Forget(record, pieces[i]);
                pieces.RemoveAt(i);
                continue;
            }

            pieces[i].Kept = false;
        }
    }

    /// <summary>A storey or a roof as it was made last: what from, what was told of it and how high it reached.</summary>
    private sealed class MadePiece
    {
        public int Id;
        public byte[] Source = Array.Empty<byte>();
        public readonly List<string> Problems = new List<string>();
        public float Highest;
        public bool Kept;
    }
}
