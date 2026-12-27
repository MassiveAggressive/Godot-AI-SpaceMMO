using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// One ship a pilot owns: where it is, what its hold carries, and the drones and the pet put with it (each with one ship
/// at most); a new ship has none.
/// How many it takes is its model's (<see cref="ShipStats.DroneBays"/>, <see cref="ShipStats.PetBay"/>).
/// </summary>
[JsonConverter(typeof(OwnedShipConverter))]
public sealed class OwnedShip
{
    public ShipId Id { get; set; }
    public ShipType Type { get; set; }
    /// <summary>The station (its map) it is parked at; 0: it is the one flown.</summary>
    public int Station { get; set; }
    /// <summary>The goods in its hold; items, drones and pets there say so themselves (<see cref="Place.InShip"/>).</summary>
    public Store Hold { get; set; } = new();
    /// <summary>
    /// The ammunition its hold is filled up to at a station out of what is kept there (<see cref="AmmoRules.Refill"/>): how much of each;
    /// null: what the pilot has selected (<see cref="AmmoRules.TargetsOf"/>); empty: none.
    /// </summary>
    public Dictionary<AmmoType, int>? Refill { get; set; }
    /// <summary>
    /// The drones put with it, by id. Null only just after loading a hangar saved when drones went with every ship
    /// (<see cref="HangarState.Normalize"/> then puts them all, and the pet, with it).
    /// </summary>
    public List<int> Drones { get; set; } = [];
    /// <summary>The pet put with it, by id (0: none).</summary>
    public int Pet { get; set; }
    /// <summary>For <see cref="Pet"/> just after loading a hangar saved when a pilot had one pet without an id: that one.</summary>
    internal const int TheOnlyPet = -1;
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
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Station { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Store? Hold { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<AmmoType, int>? Refill { get; set; }
    }

    public override OwnedShip Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            var model = (ShipType)reader.GetInt32();
            return new OwnedShip { Id = model, Type = model, Drones = null! };
        }
        var body = JsonSerializer.Deserialize<Body>(ref reader, options) ?? throw new JsonException();
        return new OwnedShip
        {
            Id = body.Id, Type = body.Type, Drones = body.Drones ?? [], Pet = body.Pet ? OwnedShip.TheOnlyPet : body.PetId,
            Station = body.Station, Hold = body.Hold ?? new Store(), Refill = body.Refill,
        };
    }

    public override void Write(Utf8JsonWriter writer, OwnedShip ship, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new Body
        {
            Id = ship.Id, Type = ship.Type, Drones = ship.Drones, PetId = ship.Pet,
            Station = ship.Station, Hold = ship.Hold.IsEmpty ? null : ship.Hold, Refill = ship.Refill,
        }, options);
}
