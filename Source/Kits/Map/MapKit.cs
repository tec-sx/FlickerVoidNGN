using System.Text.Json;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Map;

/// <summary>
/// The map kit, a module a game lists: the data <c>map</c> and <c>marker</c>; the scene kinds <c>mapMarker</c> and
/// <c>mapNavigator</c>; the condition <c>discovered</c>; the effects <c>discoverMarker</c>, <c>trackMarker</c> and
/// <c>clearWaypoint</c>; the event list of <see cref="MapEvent"/>; its share of a save; and the system that runs them.
/// </summary>
public sealed class MapKit : GameModule
{
    private Maps? _maps;
    private MapSystem? _system;

    public override string Name
    {
        get
        {
            return "Map";
        }
    }

    public Maps Maps
    {
        get
        {
            return _maps!;
        }
    }

    public override void Load(Game game)
    {
        MapJson json = new MapJson(game.Rules.CreateJsonOptions());
        game.Definitions.RegisterKind("map", json.MapDefinition);
        game.Definitions.RegisterKind("marker", json.MarkerDefinition);
        MapMarkerKind markers = new MapMarkerKind(game.Definitions, game.Tags);
        EventList<MapEvent> events = game.Events.Declare<MapEvent>(this);
        _maps = new Maps(game, markers, events);
        game.Components.Register(markers);
        game.Components.Register(new MapNavigatorKind(_maps));
        game.Tags.Declare("Map");
        game.Tags.Declare("Marker");
        Reader reader = new Reader(_maps, game.Names);
        game.Rules.RegisterCondition("discovered", reader.ReadDiscovered);
        game.Rules.RegisterEffect("discoverMarker", reader.ReadDiscover);
        game.Rules.RegisterEffect("trackMarker", reader.ReadTrack);
        game.Rules.RegisterEffect("clearWaypoint", reader.ReadClear);
        game.Saves.Register(new MapSection(_maps));
        _system = new MapSystem(_maps);
        game.Frame.Add(FramePhaseType.Simulated, _system);
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }

    /// <summary>Reads the kit's condition and effects with the maps they ask.</summary>
    private sealed class Reader
    {
        private readonly Maps _maps;
        private readonly EntityNames _names;

        public Reader(Maps maps, EntityNames names)
        {
            _maps = maps;
            _names = names;
        }

        public DiscoveredCondition ReadDiscovered(JsonElement data)
        {
            DiscoveredCondition condition = new DiscoveredCondition(_maps, _names);
            condition.Marker = ReadMarker(data);
            return condition;
        }

        public MapEffect ReadDiscover(JsonElement data)
        {
            return Read(data, MapRuleType.Discover);
        }

        public MapEffect ReadTrack(JsonElement data)
        {
            return Read(data, MapRuleType.Track);
        }

        public MapEffect ReadClear(JsonElement data)
        {
            return Read(data, MapRuleType.ClearWaypoint);
        }

        private MapEffect Read(JsonElement data, MapRuleType type)
        {
            MapEffect effect = new MapEffect(_maps, _names);
            effect.Type = type;
            effect.Marker = ReadMarker(data);
            return effect;
        }

        private static EntityId ReadMarker(JsonElement data)
        {
            FieldReader fields = FieldReader.Silent(data);
            string? text = fields.Text("marker"u8);
            EntityId id = default;
            if (text is not null && !EntityId.TryParse(text, out id))
            {
                throw new JsonException("The marker '" + text + "' is not an id of sixteen hex digits.");
            }

            return id;
        }
    }
}
