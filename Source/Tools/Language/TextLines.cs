namespace Straylight.Tools.Language;

/// <summary>Where the lines of a text start, to go between a place in the text and the line and letter an IDE names.</summary>
internal sealed class TextLines
{
    private readonly List<int> _starts = new List<int>();
    private readonly int _length;

    public TextLines(string text)
    {
        _length = text.Length;
        _starts.Add(0);
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                _starts.Add(i + 1);
            }
        }
    }

    public int FindLine(int place)
    {
        int index = _starts.BinarySearch(place);
        if (index >= 0)
        {
            return index;
        }

        return ~index - 1;
    }

    public int GetStart(int line)
    {
        if (line >= _starts.Count)
        {
            return _length;
        }

        return _starts[line];
    }

    public int GetPlace(int line, int letter)
    {
        return Math.Min(GetStart(line) + letter, _length);
    }
}
