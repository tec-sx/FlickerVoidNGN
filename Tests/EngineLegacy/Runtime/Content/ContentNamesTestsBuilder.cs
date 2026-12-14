using System.Text;

using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Content;

/// <summary>A game that registers a <c>gate</c> component, a <c>chore</c> data asset with <c>visit</c> steps, a <c>price</c> row and the <c>.fvroute</c> file kind, and reads what files name.</summary>
internal sealed class ContentNamesTestsBuilder : IDisposable
{
    private readonly Game _game = new(NullLoggerFactory.Instance);

    public ContentNamesTestsBuilder()
    {
        _game.Spawner.Register("gate", ContentNamesTestsJsonContext.Default.Gate);
        _game.Data.AddResolver(ContentNamesTestsJsonContext.Default);
        _game.Data.Register<Chore>("chore");
        _game.Data.RegisterDerived<ChoreStep, VisitStep>("visit");
        _game.Data.RegisterRow<PriceRow>("price");
        _game.Schemas.AddFile("route", ".fvroute", static () => ContentNamesTestsJsonContext.Default.Route);
    }

    public NamedContent Read(string path, string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        return ContentNames.Read(_game, path, bytes);
    }

    public void Dispose() => _game.Dispose();
}
