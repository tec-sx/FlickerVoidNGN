using System;
using System.Numerics;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Tree;

/// <summary>
/// Lays out what lies in a grid's columns and rows. A column of a length has it, one that fits is as wide as the widest that stands in
/// it alone, and those that fill share what is left; rows are the same.
/// </summary>
internal sealed class GridLayout
{
    // One column that takes all the room, for a grid that names none.
    private static readonly StyleTrack[] s_one = new StyleTrack[1] { new StyleTrack(StyleSizeType.Fill, 1) };

    private readonly ElementTree _tree;
    private readonly ElementLayout _layout;

    // The lengths of the columns and then the rows of every grid being laid out now, one in another after it.
    private float[] _lengths = new float[64];
    private int _top;

    public GridLayout(ElementTree tree, ElementLayout layout)
    {
        _tree = tree;
        _layout = layout;
    }

    public Vector2 Measure(int node, in LayoutStyle style, Vector2 room)
    {
        StyleTrack[] columns = style.Columns ?? s_one;
        int rowCount = AssignCells(node, columns.Length, style.Rows);
        int widths = _top;
        int heights = widths + columns.Length;
        Open(columns.Length + rowCount);
        SetLengths(widths, columns, columns.Length, room.X);
        SetLengths(heights, style.Rows, rowCount, room.Y);

        // Those that stand in no filling column first, as they say what is left for the ones that do.
        MeasureCells(node, style, room, widths, heights, rowCount, false);
        float shares = Share(widths, columns, columns.Length, style.Gap.X, room.X);
        float wantedWidth = Sum(widths, 0, columns.Length, style.Gap.X);
        if (shares > 0)
        {
            MeasureCells(node, style, room, widths, heights, rowCount, true);
            float filled = FindShare(node, 0, widths, columns, columns.Length, style.Gap.X);
            wantedWidth = SumOf(widths, columns, columns.Length, style.Gap.X, filled);
        }

        FitTracks(node, 1, heights, style.Rows, rowCount, style.Gap.Y);
        float share = FindShare(node, 1, heights, style.Rows, rowCount, style.Gap.Y);
        float wantedHeight = SumOf(heights, style.Rows, rowCount, style.Gap.Y, share);
        _top = widths;
        return new Vector2(wantedWidth, wantedHeight);
    }

    public void Place(int node, in LayoutStyle style, Vector2 start, Vector2 room)
    {
        StyleTrack[] columns = style.Columns ?? s_one;
        int rowCount = AssignCells(node, columns.Length, style.Rows);
        int widths = _top;
        int heights = widths + columns.Length;
        Open(columns.Length + rowCount);
        SetLengths(widths, columns, columns.Length, room.X);
        SetLengths(heights, style.Rows, rowCount, room.Y);
        FitTracks(node, 0, widths, columns, columns.Length, style.Gap.X);
        FitTracks(node, 1, heights, style.Rows, rowCount, style.Gap.Y);
        Share(widths, columns, columns.Length, style.Gap.X, room.X);
        Share(heights, style.Rows, rowCount, style.Gap.Y, room.Y);
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle its = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            if (!its.IsVisible)
            {
                continue;
            }

            int column = _tree.Cells[child] & 0xFFFF;
            int row = _tree.Cells[child] >> 16;
            int columnSpan = Math.Min(its.ColumnSpan, columns.Length - column);
            Vector2 slot = start;
            slot.X += Sum(widths, 0, column, style.Gap.X);
            slot.Y += Sum(heights, 0, row, style.Gap.Y);
            if (column > 0)
            {
                slot.X += style.Gap.X;
            }

            if (row > 0)
            {
                slot.Y += style.Gap.Y;
            }

            Vector2 size;
            size.X = Sum(widths, column, columnSpan, style.Gap.X);
            size.Y = Sum(heights, row, its.RowSpan, style.Gap.Y);
            _layout.PlaceInside(child, slot, size, style.ItemsAcross, style.ItemsDown);
        }

        _top = widths;
    }

    private void Open(int count)
    {
        _top += count;
        if (_top > _lengths.Length)
        {
            Array.Resize(ref _lengths, Math.Max(_top, _lengths.Length * 2));
        }
    }

    // One after another, row by row; what names its cell stands there and holds up none. Returns how many rows that makes.
    private int AssignCells(int node, int columnCount, StyleTrack[]? rows)
    {
        int column = 0;
        int row = 0;
        int count = 1;
        if (rows != null)
        {
            count = rows.Length;
        }

        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle style = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            if (!style.IsVisible)
            {
                continue;
            }

            int itsColumn = Math.Min(Math.Max(style.Column - 1, 0), columnCount - 1);
            int itsRow = Math.Max(style.Row - 1, 0);
            if (style.Column == 0 && style.Row == 0)
            {
                int span = Math.Min((int)style.ColumnSpan, columnCount);
                if (column + span > columnCount)
                {
                    column = 0;
                    row++;
                }

                itsColumn = column;
                itsRow = row;
                column += span;
            }

            _tree.Cells[child] = itsColumn | (itsRow << 16);
            count = Math.Max(count, itsRow + style.RowSpan);
        }

        return count;
    }

    // A grid that names no rows has them as high as what stands in them; its only one is as high as the grid.
    private static StyleTrack GetTrack(StyleTrack[]? tracks, int count, int track)
    {
        if (tracks != null && track < tracks.Length)
        {
            return tracks[track];
        }

        if (tracks == null && count == 1)
        {
            return s_one[0];
        }

        return new StyleTrack(StyleSizeType.Fit, 0);
    }

    // What is known before anything is asked: lengths, and parts of the room.
    private void SetLengths(int first, StyleTrack[]? tracks, int count, float room)
    {
        for (int i = 0; i < count; i++)
        {
            StyleTrack track = GetTrack(tracks, count, i);
            float length = 0;
            if (track.Type == StyleSizeType.Number)
            {
                length = track.Amount;
            }
            else if (track.Type == StyleSizeType.Percent && float.IsFinite(room))
            {
                length = track.Amount * room;
            }

            _lengths[first + i] = length;
        }
    }

    private void MeasureCells(int node, in LayoutStyle style, Vector2 room, int widths, int heights, int rowCount, bool isFilling)
    {
        StyleTrack[] columns = style.Columns ?? s_one;
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle its = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            if (!its.IsVisible)
            {
                continue;
            }

            int column = _tree.Cells[child] & 0xFFFF;
            int row = _tree.Cells[child] >> 16;
            int columnSpan = Math.Min(its.ColumnSpan, columns.Length - column);
            if (Holds(columns, columns.Length, column, columnSpan, StyleSizeType.Fill) != isFilling)
            {
                continue;
            }

            Vector2 offered;
            offered.X = Sum(widths, column, columnSpan, style.Gap.X);
            if (Holds(columns, columns.Length, column, columnSpan, StyleSizeType.Fit) && !isFilling)
            {
                offered.X = GetRest(widths, columns, columns.Length, column, columnSpan, style.Gap.X, room.X);
            }

            offered.Y = Sum(heights, row, its.RowSpan, style.Gap.Y);
            bool isOpen = Holds(style.Rows, rowCount, row, its.RowSpan, StyleSizeType.Fit) || Holds(style.Rows, rowCount, row, its.RowSpan, StyleSizeType.Fill);
            if (isOpen)
            {
                offered.Y = GetRest(heights, style.Rows, rowCount, row, its.RowSpan, style.Gap.Y, room.Y);
            }

            Vector2 wanted = _layout.Measure(child, offered);
            if (!isFilling)
            {
                Fit(widths, columns, columns.Length, column, columnSpan, style.Gap.X, wanted.X);
            }
        }
    }

    // The room there is but for the tracks of a length outside those asked for.
    private float GetRest(int first, StyleTrack[]? tracks, int count, int start, int span, float gap, float room)
    {
        float rest = room - (gap * (count - span));
        for (int i = 0; i < count; i++)
        {
            StyleTrack track = GetTrack(tracks, count, i);
            bool isOutside = i < start || i >= start + span;
            if (isOutside && track.Type != StyleSizeType.Fill && track.Type != StyleSizeType.Fit)
            {
                rest -= _lengths[first + i];
            }
        }

        return MathF.Max(rest, 0);
    }

    // Widens a fitting track to what one that stands in it alone wants, or the last of several by what they lack together.
    private void Fit(int first, StyleTrack[]? tracks, int count, int start, int span, float gap, float wanted)
    {
        int last = -1;
        for (int i = start; i < start + span; i++)
        {
            if (GetTrack(tracks, count, i).Type == StyleSizeType.Fit)
            {
                last = i;
            }
        }

        if (last < 0)
        {
            return;
        }

        float lacks = wanted - Sum(first, start, span, gap);
        if (lacks > 0)
        {
            _lengths[first + last] += lacks;
        }
    }

    // The fitting tracks along an axis from what all in them want: those that stand in one first, as they say it best.
    private void FitTracks(int node, int axis, int first, StyleTrack[]? tracks, int count, float gap)
    {
        bool hasSpans = false;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
            {
                int start;
                int span;
                if (!FindSpan(child, axis, count, out start, out span))
                {
                    continue;
                }

                if (span > 1 && pass == 0)
                {
                    hasSpans = true;
                    continue;
                }

                if (span == 1 && pass == 1)
                {
                    continue;
                }

                if (!Holds(tracks, count, start, span, StyleSizeType.Fill))
                {
                    Fit(first, tracks, count, start, span, gap, _tree.Wanted[child][axis]);
                }
            }

            if (!hasSpans)
            {
                return;
            }
        }
    }

    private bool FindSpan(int child, int axis, int count, out int start, out int span)
    {
        ref LayoutStyle style = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
        start = _tree.Cells[child] & 0xFFFF;
        span = style.ColumnSpan;
        if (axis == 1)
        {
            start = _tree.Cells[child] >> 16;
            span = style.RowSpan;
        }

        span = Math.Min(span, count - start);
        return style.IsVisible;
    }

    // Gives the filling tracks what the others leave, and returns how many shares there are.
    private float Share(int first, StyleTrack[]? tracks, int count, float gap, float room)
    {
        float shares = 0;
        for (int i = 0; i < count; i++)
        {
            StyleTrack track = GetTrack(tracks, count, i);
            if (track.Type == StyleSizeType.Fill)
            {
                shares += track.Amount;
                _lengths[first + i] = 0;
            }
        }

        if (shares == 0)
        {
            return 0;
        }

        float rest = MathF.Max(room - Sum(first, 0, count, gap), 0);
        for (int i = 0; i < count; i++)
        {
            StyleTrack track = GetTrack(tracks, count, i);
            if (track.Type == StyleSizeType.Fill)
            {
                _lengths[first + i] = rest * track.Amount / shares;
            }
        }

        return shares;
    }

    // How long one share has to be for all that stands in filling tracks to have what it wants.
    private float FindShare(int node, int axis, int first, StyleTrack[]? tracks, int count, float gap)
    {
        float longest = 0;
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            int start;
            int span;
            if (!FindSpan(child, axis, count, out start, out span))
            {
                continue;
            }

            float shares = 0;
            float others = gap * (span - 1);
            for (int i = start; i < start + span; i++)
            {
                StyleTrack track = GetTrack(tracks, count, i);
                if (track.Type == StyleSizeType.Fill)
                {
                    shares += track.Amount;
                }
                else
                {
                    others += _lengths[first + i];
                }
            }

            if (shares > 0)
            {
                longest = MathF.Max(longest, (_tree.Wanted[child][axis] - others) / shares);
            }
        }

        return longest;
    }

    // All tracks together, a filling one as long as its shares.
    private float SumOf(int first, StyleTrack[]? tracks, int count, float gap, float share)
    {
        float sum = gap * (count - 1);
        for (int i = 0; i < count; i++)
        {
            StyleTrack track = GetTrack(tracks, count, i);
            if (track.Type == StyleSizeType.Fill)
            {
                sum += track.Amount * share;
            }
            else
            {
                sum += _lengths[first + i];
            }
        }

        return sum;
    }

    private float Sum(int first, int start, int span, float gap)
    {
        if (span <= 0)
        {
            return 0;
        }

        float sum = gap * (span - 1);
        for (int i = start; i < start + span; i++)
        {
            sum += _lengths[first + i];
        }

        return sum;
    }

    private static bool Holds(StyleTrack[]? tracks, int count, int start, int span, StyleSizeType type)
    {
        for (int i = start; i < start + span; i++)
        {
            if (GetTrack(tracks, count, i).Type == type)
            {
                return true;
            }
        }

        return false;
    }
}
