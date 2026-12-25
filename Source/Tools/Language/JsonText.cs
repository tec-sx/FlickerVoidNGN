using System.Globalization;
using System.Text;

namespace Straylight.Tools.Language;

/// <summary>
/// Reads a JSON text with the place of each part, as far as it goes: while somebody writes, it is broken most of the time. As in the
/// game, comments and a comma after the last value are let be.
/// </summary>
internal sealed class JsonText
{
    private readonly string _text;
    private int _at;

    public JsonText(string text)
    {
        _text = text;
        SkipBlank();
        Root = ReadValue();
        SkipBlank();
        if (_at < _text.Length && Root.Type != JsonPieceType.Missing)
        {
            Problems.Add(new TextProblem(_at, _text.Length, "The file ends before this."));
        }
    }

    public JsonPiece Root { get; }

    public List<TextProblem> Problems { get; } = new List<TextProblem>();

    /// <summary>Whether the letter can stand in a name without quotes, as tags and CVars are written.</summary>
    public static bool IsOfWord(char letter)
    {
        return char.IsLetterOrDigit(letter) || letter == '.' || letter == '_' || letter == '-' || letter == '$';
    }

    private JsonPiece ReadValue()
    {
        if (_at >= _text.Length)
        {
            return ReadMissing();
        }

        char first = _text[_at];
        if (first == '{')
        {
            return ReadObject();
        }

        if (first == '[')
        {
            return ReadArray();
        }

        if (first == '"')
        {
            JsonPiece text = new JsonPiece(JsonPieceType.Text, _at);
            text.Text = ReadText();
            text.End = _at;
            return text;
        }

        if (IsOfWord(first))
        {
            return ReadWord();
        }

        return ReadMissing();
    }

    private JsonPiece ReadMissing()
    {
        int start = Math.Max(0, Math.Min(_at, _text.Length) - 1);
        Problems.Add(new TextProblem(start, _at, "A value is missing here."));
        return new JsonPiece(JsonPieceType.Missing, _at);
    }

    private JsonPiece ReadObject()
    {
        JsonPiece piece = new JsonPiece(JsonPieceType.Object, _at);
        _at++;
        while (!IsAtEnd(piece, '}'))
        {
            if (_text[_at] != '"')
            {
                SkipUnread("A field's name in quotes goes here.");
                continue;
            }

            int start = _at;
            string name = ReadText();
            int end = _at;
            int colon = -1;
            SkipBlank();
            if (_at < _text.Length && _text[_at] == ':')
            {
                colon = _at;
                _at++;
                SkipBlank();
            }

            JsonPiece value;
            if (colon < 0)
            {
                Problems.Add(new TextProblem(start, end, "A colon and a value are missing after this name."));
                value = new JsonPiece(JsonPieceType.Missing, end);
            }
            else if (IsAtName())
            {
                value = ReadMissing();
            }
            else
            {
                value = ReadValue();
            }

            if (piece.Find(name) is not null)
            {
                Problems.Add(new TextProblem(start, end, "'" + name + "' is written twice."));
            }

            piece.Fields.Add(new JsonField(name, start, end, colon, value));
            ReadComma('}');
        }

        return piece;
    }

    /// <summary>Whether the next field already starts here, so the value before it was not written yet.</summary>
    private bool IsAtName()
    {
        if (_at >= _text.Length || _text[_at] != '"')
        {
            return false;
        }

        int start = _at;
        int problems = Problems.Count;
        ReadText();
        SkipBlank();
        bool named = _at < _text.Length && _text[_at] == ':';
        _at = start;
        Problems.RemoveRange(problems, Problems.Count - problems);
        return named;
    }

    private JsonPiece ReadArray()
    {
        JsonPiece piece = new JsonPiece(JsonPieceType.Array, _at);
        _at++;
        while (!IsAtEnd(piece, ']'))
        {
            int start = _at;
            JsonPiece value = ReadValue();
            if (_at == start)
            {
                _at++;
                continue;
            }

            piece.Items.Add(value);
            ReadComma(']');
        }

        return piece;
    }

    /// <summary>Whether the object or array ends here, with its closing sign or without, at the end of the text.</summary>
    private bool IsAtEnd(JsonPiece piece, char sign)
    {
        SkipBlank();
        if (_at < _text.Length && _text[_at] != sign)
        {
            return false;
        }

        if (_at < _text.Length)
        {
            _at++;
            piece.IsClosed = true;
        }
        else
        {
            Problems.Add(new TextProblem(piece.Start, piece.Start + 1, "This is never closed: '" + sign + "' is missing."));
        }

        piece.End = _at;
        return true;
    }

    private void ReadComma(char sign)
    {
        int end = _at;
        SkipBlank();
        if (_at >= _text.Length || _text[_at] == sign)
        {
            return;
        }

        if (_text[_at] == ',')
        {
            _at++;
            return;
        }

        Problems.Add(new TextProblem(Math.Max(0, end - 1), end, "A comma is missing after this."));
    }

    /// <summary>Tells of what stands where it can't and goes on after it, at the next name, comma or sign.</summary>
    private void SkipUnread(string expected)
    {
        int start = _at;
        _at++;
        while (_at < _text.Length && _text[_at] != '"' && _text[_at] != '}' && _text[_at] != ',' && _text[_at] != '\n')
        {
            _at++;
        }

        Problems.Add(new TextProblem(start, _at, expected));
        if (_at < _text.Length && _text[_at] == ',')
        {
            _at++;
        }
    }

    private JsonPiece ReadWord()
    {
        int start = _at;
        while (_at < _text.Length && (IsOfWord(_text[_at]) || _text[_at] == '+'))
        {
            _at++;
        }

        string word = _text.Substring(start, _at - start);
        JsonPieceType type = JsonPieceType.Missing;
        double number;
        if (word == "true")
        {
            type = JsonPieceType.True;
        }
        else if (word == "false")
        {
            type = JsonPieceType.False;
        }
        else if (word == "null")
        {
            type = JsonPieceType.Null;
        }
        else if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number))
        {
            type = JsonPieceType.Number;
        }
        else
        {
            Problems.Add(new TextProblem(start, _at, "'" + word + "' is no value; a text goes in quotes."));
        }

        JsonPiece piece = new JsonPiece(type, start);
        piece.Text = word;
        piece.End = _at;
        return piece;
    }

    /// <summary>The words between two quotes; where the second is missing in the line, the word after the first, so what follows is still read.</summary>
    private string ReadText()
    {
        int start = _at;
        StringBuilder words = new StringBuilder();
        _at++;
        while (_at < _text.Length && _text[_at] != '\n' && _text[_at] != '\r')
        {
            char letter = _text[_at];
            _at++;
            if (letter == '"')
            {
                return words.ToString();
            }

            if (letter == '\\')
            {
                letter = ReadEscaped();
            }

            words.Append(letter);
        }

        _at = start + 1;
        while (_at < _text.Length && IsOfWord(_text[_at]))
        {
            _at++;
        }

        Problems.Add(new TextProblem(start, _at, "The closing quote is missing."));
        return _text.Substring(start + 1, _at - start - 1);
    }

    private char ReadEscaped()
    {
        if (_at >= _text.Length)
        {
            return '\\';
        }

        char letter = _text[_at];
        _at++;
        switch (letter)
        {
            case '"':
            case '\\':
            case '/':
                return letter;
            case 'n':
                return '\n';
            case 't':
                return '\t';
            case 'r':
                return '\r';
            case 'b':
                return '\b';
            case 'f':
                return '\f';
        }

        ushort code;
        if (letter == 'u' && _at + 4 <= _text.Length && ushort.TryParse(_text.AsSpan(_at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
        {
            _at += 4;
            return (char)code;
        }

        Problems.Add(new TextProblem(_at - 2, _at, "A text can't have this after a backslash; the backslash itself is written \\\\."));
        return letter;
    }

    /// <summary>Goes on past spaces, line ends and comments.</summary>
    private void SkipBlank()
    {
        while (_at < _text.Length)
        {
            if (char.IsWhiteSpace(_text[_at]) || _text[_at] == '\uFEFF')
            {
                _at++;
            }
            else if (string.CompareOrdinal(_text, _at, "//", 0, 2) == 0)
            {
                int end = _text.IndexOf('\n', _at);
                _at = end < 0 ? _text.Length : end;
            }
            else if (string.CompareOrdinal(_text, _at, "/*", 0, 2) == 0)
            {
                int end = _text.IndexOf("*/", _at + 2, StringComparison.Ordinal);
                _at = end < 0 ? _text.Length : end + 2;
            }
            else
            {
                return;
            }
        }
    }
}
