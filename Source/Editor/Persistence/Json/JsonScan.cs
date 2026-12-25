using System;
using System.Collections.Generic;

namespace Straylight.Editor.Persistence.Json;

/// <summary>Finds the places of values, comments and lines in the text of a JSON file that is known to be well formed.</summary>
internal static class JsonScan
{
    /// <summary>The place after the spaces, line ends and comments at <paramref name="at"/>.</summary>
    public static int SkipGap(ReadOnlySpan<byte> text, int at)
    {
        while (at < text.Length)
        {
            if (text[at] == '/')
            {
                at = SkipComment(text, at);
            }
            else if (text[at] == ' ' || text[at] == '\t' || text[at] == '\r' || text[at] == '\n')
            {
                at++;
            }
            else
            {
                break;
            }
        }

        return at;
    }

    /// <summary>The place after the comment; the line end after a line's is no part of it.</summary>
    public static int SkipComment(ReadOnlySpan<byte> text, int at)
    {
        ReadOnlySpan<byte> rest = text.Slice(at);
        int length;
        if (rest[1] == '*')
        {
            length = rest.Slice(2).IndexOf("*/"u8) + 4;
        }
        else
        {
            length = rest.IndexOfAny((byte)'\r', (byte)'\n');
            if (length < 0)
            {
                length = rest.Length;
            }
        }

        return at + length;
    }

    /// <summary>The place after the value, or the name, that starts at <paramref name="at"/>.</summary>
    public static int SkipValue(ReadOnlySpan<byte> text, int at)
    {
        int depth = 0;
        do
        {
            byte first = text[at];
            if (first == '"')
            {
                at = SkipString(text, at);
            }
            else if (first == '{' || first == '[')
            {
                depth++;
                at++;
            }
            else if (first == '}' || first == ']')
            {
                depth--;
                at++;
            }
            else if (first == '/')
            {
                at = SkipComment(text, at);
            }
            else if (depth > 0)
            {
                at++;
            }
            else
            {
                int length = text.Slice(at).IndexOfAny(" \t\r\n,]}/"u8);
                if (length < 0)
                {
                    return text.Length;
                }

                return at + length;
            }
        }
        while (depth > 0);

        return at;
    }

    /// <summary>Whether the text between the places, which holds no value, ends in a comment that runs to the end of its line.</summary>
    public static bool EndsInComment(ReadOnlySpan<byte> text, int at, int end)
    {
        while (at < end)
        {
            if (text[at] != '/')
            {
                at++;
                continue;
            }

            int comment = at;
            at = SkipComment(text, at);
            if (at >= end && text[comment + 1] == '/')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The first line end between the places that is in no comment; -1 for none.</summary>
    public static int FindLineEnd(ReadOnlySpan<byte> text, int at, int end)
    {
        while (at < end)
        {
            if (text[at] == '/')
            {
                at = SkipComment(text, at);
            }
            else if (text[at] == '\r' || text[at] == '\n')
            {
                return at;
            }
            else
            {
                at++;
            }
        }

        return -1;
    }

    /// <summary>
    /// The members or elements of the object or list that starts at <paramref name="start"/>. Gives the place where what stands on
    /// the line of its opening bracket ends, and through <paramref name="tail"/> where what follows its last item starts.
    /// </summary>
    public static int FindItems(ReadOnlySpan<byte> text, int start, List<JsonItem> items, out int tail)
    {
        bool named = text[start] == '{';
        int at = SkipGap(text, start + 1);
        bool empty = text[at] == '}' || text[at] == ']';
        int head = FindLineEnd(text, start + 1, at);
        if (head < 0)
        {
            head = empty ? at : start + 1;
        }

        tail = head;
        while (text[at] != '}' && text[at] != ']')
        {
            JsonItem item = default;
            item.Lead = tail;
            item.Start = at;
            item.Value = at;
            if (named)
            {
                int colon = SkipValue(text, at);
                colon = SkipGap(text, colon);
                item.Value = SkipGap(text, colon + 1);
            }

            item.End = SkipValue(text, item.Value);
            item.Comma = SkipGap(text, item.End);
            int after = item.End;
            if (text[item.Comma] == ',')
            {
                after = item.Comma + 1;
            }
            else
            {
                item.Comma = -1;
            }

            at = SkipGap(text, after);
            tail = FindLineEnd(text, after, at);
            if (tail < 0)
            {
                tail = after;
            }

            item.Trail = tail;
            items.Add(item);
        }

        return head;
    }

    /// <summary>
    /// Where the comments end that stand by themselves above an item, with an empty line between them and what is the item's own;
    /// <paramref name="lead"/> without any.
    /// </summary>
    public static int FindStandalone(ReadOnlySpan<byte> text, int lead, int start)
    {
        int end = lead;
        int lines = 0;
        bool commented = false;
        int at = lead;
        while (at < start)
        {
            if (text[at] == '/')
            {
                at = SkipComment(text, at);
                commented = true;
                lines = 0;
                continue;
            }

            if (text[at] == '\n')
            {
                lines++;
                if (commented && lines > 1)
                {
                    end = text[at - 1] == '\r' ? at - 1 : at;
                }
            }

            at++;
        }

        return end;
    }

    private static int SkipString(ReadOnlySpan<byte> text, int at)
    {
        at++;
        while (text[at] != '"')
        {
            if (text[at] == '\\')
            {
                at++;
            }

            at++;
        }

        return at + 1;
    }
}
