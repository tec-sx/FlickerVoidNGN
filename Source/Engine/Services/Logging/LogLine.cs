using System;
using System.Globalization;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>How a message reads as a line of text: "17:30:05.120 Warning Graphics: No ray queries."</summary>
internal static class LogLine
{
    private static readonly string[] LevelNames = { "Trace", "Debug", "Information", "Warning", "Error", "Critical", "None" };

    /// <summary>Everything before the message, ending in ": "; it fits in 64 characters plus the category's name.</summary>
    public static int WritePrefix(in LogEntry entry, Span<char> destination)
    {
        int length = 0;
        int written;
        entry.Time.TryFormat(destination, out written, "HH:mm:ss.fff", CultureInfo.InvariantCulture);
        length += written;
        destination[length] = ' ';
        length++;
        string level = GetLevelName(entry.Level);
        level.CopyTo(destination.Slice(length));
        length += level.Length;
        destination[length] = ' ';
        length++;
        entry.Category.CopyTo(destination.Slice(length));
        length += entry.Category.Length;
        destination[length] = ':';
        destination[length + 1] = ' ';
        return length + 2;
    }

    /// <summary>The prefix's longest length for a category name.</summary>
    public static int GetPrefixLength(string category)
    {
        return 32 + category.Length;
    }

    public static string GetLevelName(LogLevel level)
    {
        int index = (int)level;
        if ((uint)index < (uint)LevelNames.Length)
        {
            return LevelNames[index];
        }

        return "Unknown";
    }
}
