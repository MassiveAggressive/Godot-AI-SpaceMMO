using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// One ship a pilot owns, and which of the pilot's drones fly with it and whether the pet does. Like items, drones and
/// the pet are a shared pool: each may be put with several ships, as only one flies at a time; a new ship has none.
/// </summary>
[JsonConverter(typeof(OwnedShipConverter))]
public sealed class OwnedShip
{
    public ShipId Id { get; set; }
    public ShipType Type { get; set; }
    /// <summary>
    /// The drones put with it, by id. Null only just after loading a hangar saved when drones went with every ship
    /// (<see cref="HangarState.Normalize"/> then puts them all, and the pet, with it).
    /// </summary>
    public List<int> Drones { get; set; } = [];
    public bool Pet { get; set; }

    public OwnedShip Copy() => new() { Id = Id, Type = Type, Drones = [.. Drones], Pet = Pet };
}

/// <summary>Reads a ship also from the bare model number older hangars listed.</summary>
public sealed class OwnedShipConverter : JsonConverter<OwnedShip>
{
    private sealed class Body
    {
        public ShipId Id { get; set; }
        public ShipType Type { get; set; }
        public List<int> Drones { get; set; } = [];
        public bool Pet { get; set; }
    }

    public override OwnedShip Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            var model = (ShipType)reader.GetInt32();
            return new OwnedShip { Id = model, Type = model, Drones = null! };
        }
        var body = JsonSerializer.Deserialize<Body>(ref reader, options) ?? throw new JsonException();
        return new OwnedShip { Id = body.Id, Type = body.Type, Drones = body.Drones ?? [], Pet = body.Pet };
    }

    public override void Write(Utf8JsonWriter writer, OwnedShip ship, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new Body { Id = ship.Id, Type = ship.Type, Drones = ship.Drones, Pet = ship.Pet }, options);
}
