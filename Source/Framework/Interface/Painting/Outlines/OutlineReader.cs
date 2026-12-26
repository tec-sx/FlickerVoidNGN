using System;
using System.Globalization;
using System.IO;
using System.Numerics;

namespace Straylight.Framework.Painting.Outlines;

/// <summary>
/// Reads an outline from the text SVG files describe paths in: a letter for what the pen does (M, L, H, V, C, S, Q, T, A, Z), a small
/// one counting from where the pen is, and the numbers it takes. F0 at the front fills it even-odd, F1 as contours turn; SVG's own
/// rule, and the one with neither, is F1.
/// </summary>
public ref struct OutlineReader
{
    private readonly ReadOnlySpan<char> _text;
    private readonly float _tolerance;
    private int _at;

    private OutlineReader(ReadOnlySpan<char> text, float tolerance)
    {
        _text = text;
        _tolerance = tolerance;
        _at = 0;
    }

    /// <summary>
    /// Adds the path's contours to the outline, cubic curves cut into quadratic ones within the tolerance. A text that is not a path
    /// throws an <see cref="InvalidDataException"/> that says where.
    /// </summary>
    public static void Read(ReadOnlySpan<char> text, Outline outline, float tolerance)
    {
        OutlineReader reader = new OutlineReader(text, tolerance);
        reader.ReadPath(outline);
    }

    private void ReadPath(Outline outline)
    {
        SkipSpace();
        if (_at + 1 < _text.Length && (_text[_at] == 'F' || _text[_at] == 'f'))
        {
            outline.IsEvenOdd = _text[_at + 1] == '0';
            _at += 2;
        }

        char command = '\0';

        // Where the last curve's far control was, which S and T mirror.
        Vector2 cubicControl = Vector2.Zero;
        Vector2 curveControl = Vector2.Zero;
        Vector2 start = outline.Pen;
        while (true)
        {
            SkipSpace();
            if (_at == _text.Length)
            {
                return;
            }

            char next = _text[_at];
            if (char.IsAsciiLetter(next))
            {
                command = next;
                _at++;
            }
            else if (command == '\0' || command == 'Z' || command == 'z')
            {
                throw Wrong("a letter");
            }

            Vector2 pen = outline.Pen;
            Vector2 origin = Vector2.Zero;
            if (char.IsAsciiLetterLower(command))
            {
                origin = pen;
            }

            char kind = char.ToUpperInvariant(command);
            Vector2 control1;
            Vector2 control2;
            Vector2 point;
            switch (kind)
            {
                case 'M':
                    point = origin + ReadPoint();
                    outline.MoveTo(point);
                    start = point;

                    // Further points after a move are lines.
                    command = (char)(command - 1);
                    break;
                case 'L':
                    point = origin + ReadPoint();
                    outline.LineTo(point);
                    break;
                case 'H':
                    point = new Vector2(origin.X + ReadNumber(), pen.Y);
                    outline.LineTo(point);
                    break;
                case 'V':
                    point = new Vector2(pen.X, origin.Y + ReadNumber());
                    outline.LineTo(point);
                    break;
                case 'C':
                    control1 = origin + ReadPoint();
                    control2 = origin + ReadPoint();
                    point = origin + ReadPoint();
                    outline.CubicTo(control1, control2, point, _tolerance);
                    cubicControl = control2;
                    break;
                case 'S':
                    control1 = pen + (pen - cubicControl);
                    control2 = origin + ReadPoint();
                    point = origin + ReadPoint();
                    outline.CubicTo(control1, control2, point, _tolerance);
                    cubicControl = control2;
                    break;
                case 'Q':
                    control1 = origin + ReadPoint();
                    point = origin + ReadPoint();
                    outline.CurveTo(control1, point);
                    curveControl = control1;
                    break;
                case 'T':
                    control1 = pen + (pen - curveControl);
                    point = origin + ReadPoint();
                    outline.CurveTo(control1, point);
                    curveControl = control1;
                    break;
                case 'A':
                    Vector2 radii = ReadPoint();
                    float turn = ReadNumber();
                    bool isLong = ReadFlag();
                    bool isClockwise = ReadFlag();
                    point = origin + ReadPoint();
                    outline.ArcTo(radii, turn, isLong, isClockwise, point);
                    break;
                case 'Z':
                    outline.Close();
                    outline.MoveTo(start);
                    break;
                default:
                    _at--;
                    throw Wrong("one of M, L, H, V, C, S, Q, T, A and Z");
            }

            if (kind != 'C' && kind != 'S')
            {
                cubicControl = outline.Pen;
            }

            if (kind != 'Q' && kind != 'T')
            {
                curveControl = outline.Pen;
            }
        }
    }

    private Vector2 ReadPoint()
    {
        float x = ReadNumber();
        float y = ReadNumber();
        return new Vector2(x, y);
    }

    /// <summary>An arc's yes or no, one digit that the next number may touch.</summary>
    private bool ReadFlag()
    {
        SkipSpace();
        if (_at < _text.Length && (_text[_at] == '0' || _text[_at] == '1'))
        {
            _at++;
            return _text[_at - 1] == '1';
        }

        throw Wrong("0 or 1");
    }

    private float ReadNumber()
    {
        SkipSpace();
        int start = _at;
        int at = _at;
        if (at < _text.Length && (_text[at] == '-' || _text[at] == '+'))
        {
            at++;
        }

        bool dotted = false;
        while (at < _text.Length)
        {
            char letter = _text[at];
            if (letter == '.' && !dotted)
            {
                dotted = true;
            }
            else if ((letter == 'e' || letter == 'E') && at + 1 < _text.Length && (char.IsAsciiDigit(_text[at + 1]) || _text[at + 1] == '-' || _text[at + 1] == '+'))
            {
                at += 2;
                while (at < _text.Length && char.IsAsciiDigit(_text[at]))
                {
                    at++;
                }

                break;
            }
            else if (!char.IsAsciiDigit(letter))
            {
                break;
            }

            at++;
        }

        float number;
        ReadOnlySpan<char> written = _text.Slice(start, at - start);
        if (!float.TryParse(written, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || !float.IsFinite(number))
        {
            throw Wrong("a number");
        }

        _at = at;
        return number;
    }

    private void SkipSpace()
    {
        while (_at < _text.Length && (_text[_at] == ',' || char.IsWhiteSpace(_text[_at])))
        {
            _at++;
        }
    }

    private readonly InvalidDataException Wrong(string wanted)
    {
        string found = "its end";
        if (_at < _text.Length)
        {
            found = "'" + _text[_at] + "'";
        }

        return new InvalidDataException("A path needs " + wanted + " at character " + (_at + 1) + ", not " + found + ".");
    }
}
