using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Tools.Language;

/// <summary>The messages of the Language Server Protocol on two streams: each a header with its length and then its JSON.</summary>
internal sealed class MessageStream
{
    private const string LengthHeader = "Content-Length:";

    private readonly Stream _input;
    private readonly Stream _output;

    public MessageStream(Stream input, Stream output)
    {
        _input = input;
        _output = output;
    }

    /// <summary>The next message; null once the IDE is gone.</summary>
    public JsonNode? Read()
    {
        int length = 0;
        string? line = ReadLine();
        while (line is not null && line.Length > 0)
        {
            if (line.StartsWith(LengthHeader, StringComparison.OrdinalIgnoreCase))
            {
                length = int.Parse(line.AsSpan(LengthHeader.Length), NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture);
            }

            line = ReadLine();
        }

        if (line is null)
        {
            return null;
        }

        byte[] body = new byte[length];
        _input.ReadExactly(body);
        return JsonNode.Parse(body);
    }

    public void Write(JsonObject message)
    {
        message["jsonrpc"] = "2.0";
        string json = message.ToJsonString();
        byte[] body = Encoding.UTF8.GetBytes(json);
        string header = LengthHeader + " " + body.Length.ToString(CultureInfo.InvariantCulture) + "\r\n\r\n";
        _output.Write(Encoding.ASCII.GetBytes(header));
        _output.Write(body);
        _output.Flush();
    }

    private string? ReadLine()
    {
        StringBuilder line = new StringBuilder();
        while (true)
        {
            int letter = _input.ReadByte();
            if (letter < 0)
            {
                return null;
            }

            if (letter == '\n')
            {
                return line.ToString();
            }

            if (letter != '\r')
            {
                line.Append((char)letter);
            }
        }
    }
}
