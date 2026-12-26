using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace Straylight.Framework.Elements.Markup;

/// <summary>Reads a view's file, tags as XML writes them, into elements that remember where they stood.</summary>
public static class MarkupReader
{
    /// <summary>The one element of a file; what is wrong in it is thrown as a <see cref="MarkupException"/>.</summary>
    public static MarkupElement Read(string text, string path)
    {
        XmlReaderSettings settings = new XmlReaderSettings();
        settings.DtdProcessing = DtdProcessing.Prohibit;
        settings.IgnoreComments = true;
        settings.IgnoreProcessingInstructions = true;
        settings.IgnoreWhitespace = true;
        using (StringReader source = new StringReader(text))
        using (XmlReader reader = XmlReader.Create(source, settings))
        {
            try
            {
                return ReadElements(reader, path);
            }
            catch (XmlException exception)
            {
                int line = Math.Max(exception.LineNumber, 1);
                int column = Math.Max(exception.LinePosition, 1);
                string problem = WithoutPlace(exception);
                throw new MarkupException(path, line, column, problem);
            }
        }
    }

    private static MarkupElement ReadElements(XmlReader reader, string path)
    {
        IXmlLineInfo place = (IXmlLineInfo)reader;
        Stack<MarkupElement> open = new Stack<MarkupElement>();
        MarkupElement? root = null;
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    MarkupElement element = new MarkupElement(path, reader.Name, place.LineNumber, place.LinePosition);
                    bool isClosed = reader.IsEmptyElement;
                    ReadAttributes(reader, place, element);
                    if (open.Count > 0)
                    {
                        MarkupElement parent = open.Peek();
                        parent.Children.Add(element);
                    }
                    else
                    {
                        root = element;
                    }

                    if (!isClosed)
                    {
                        open.Push(element);
                    }

                    break;
                case XmlNodeType.EndElement:
                    open.Pop();
                    break;
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                    int line = place.LineNumber + CountLines(reader.Value);
                    throw new MarkupException(path, line, 1, "words stand in a Text's text, not between tags.");
            }
        }

        if (root == null)
        {
            throw new MarkupException(path, 1, 1, "the file holds no element.");
        }

        return root;
    }

    private static void ReadAttributes(XmlReader reader, IXmlLineInfo place, MarkupElement element)
    {
        while (reader.MoveToNextAttribute())
        {
            MarkupAttribute attribute = new MarkupAttribute(element.Path, reader.Name, reader.Value, place.LineNumber, place.LinePosition);
            element.Attributes.Add(attribute);
        }
    }

    // The lines a text begins with before its first word.
    private static int CountLines(string text)
    {
        int lines = 0;
        for (int i = 0; i < text.Length && char.IsWhiteSpace(text[i]); i++)
        {
            if (text[i] == '\n')
            {
                lines++;
            }
        }

        return lines;
    }

    // The reader's own words end with "Line 3, position 5.", which the exception already says.
    private static string WithoutPlace(XmlException exception)
    {
        string message = exception.Message;
        int place = message.LastIndexOf(" Line ", StringComparison.Ordinal);
        if (place > 0)
        {
            return message.Substring(0, place);
        }

        return message;
    }
}
