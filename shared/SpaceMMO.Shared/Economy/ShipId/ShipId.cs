using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Which of a pilot's ships: a pilot may own several of the same model. The first ship of a model carries the model's own
/// number (so hangars saved when there was only one of each still read), further ones get numbers from
/// <see cref="HangarState.NextShipId"/>. Kept as a plain number.
/// </summary>
[JsonConverter(typeof(ShipIdConverter))]
public readonly record struct ShipId(int Value)
{
    /// <summary>The first ship of a model.</summary>
    public static implicit operator ShipId(ShipType type) => new((int)type);

    public override string ToString() => Value.ToString();
}

/// <summary>Reads and writes a <see cref="ShipId"/> as its number.</summary>
public sealed class ShipIdConverter : JsonConverter<ShipId>
{
    public override ShipId Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => new(reader.GetInt32());
    public override void Write(Utf8JsonWriter writer, ShipId id, JsonSerializerOptions options) => writer.WriteNumberValue(id.Value);
}
