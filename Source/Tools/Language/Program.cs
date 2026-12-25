namespace Straylight.Tools.Language;

/// <summary>The language server of the project's files, which an IDE starts and speaks with over the program's input and output.</summary>
internal static class Program
{
    private static void Main()
    {
        using Stream input = Console.OpenStandardInput();
        using Stream output = Console.OpenStandardOutput();
        MessageStream messages = new MessageStream(input, output);
        LanguageServer server = new LanguageServer(messages);
        server.Run();
    }
}
