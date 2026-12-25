using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// One ship a pilot owns, and which of the pilot's drones and which pet fly with it. Like items, drones and
/// pets are a shared pool: each may be put with several ships, as only one flies at a time; a new ship has none.
/// How many it takes is its model's (<see cref="ShipStats.DroneBays"/>, <see cref="ShipStats.PetBay"/>).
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
    /// <summary>The pet put with it, by id (0: none).</summary>
    public int Pet { get; set; }
    /// <summary>For <see cref="Pet"/> just after loading a hangar saved when a pilot had one pet without an id: that one.</summary>
    internal const int TheOnlyPet = -1;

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
        /// <summary>Whether the pilot's only pet went with it, in hangars saved before there were several.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Pet { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int PetId { get; set; }
    }

    public override OwnedShip Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            var model = (ShipType)reader.GetInt32();
            return new OwnedShip { Id = model, Type = model, Drones = null! };
        }
        var body = JsonSerializer.Deserialize<Body>(ref reader, options) ?? throw new JsonException();
        return new OwnedShip { Id = body.Id, Type = body.Type, Drones = body.Drones ?? [], Pet = body.Pet ? OwnedShip.TheOnlyPet : body.PetId };
    }

    public override void Write(Utf8JsonWriter writer, OwnedShip ship, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new Body { Id = ship.Id, Type = ship.Type, Drones = ship.Drones, PetId = ship.Pet }, options);
}
